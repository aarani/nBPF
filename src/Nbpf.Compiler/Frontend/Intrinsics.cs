using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

internal sealed partial class FunctionBuilder
{
    private void EmitCall(Frame f, Instruction ins, List<Entry> st)
    {
        var method = (MethodRef)ins.Operand!;
        var count = method.Signature.Parameters.Length + (method.Signature.HasThis ? 1 : 0);
        var args = new Entry[count];
        for (var i = count - 1; i >= 0; i--)
            args[i] = Pop(st);

        // The maps among them, the receiver included; which map each is can only be told once the function is built.
        for (var i = 0; i < count; i++)
        {
            var type = method.Signature.HasThis && i == 0 ? method.DeclaringType : method.Signature.Parameters[i - (method.Signature.HasThis ? 1 : 0)];
            if (args[i].Value is { } map && TypeClass.Classify(type).Kind == ClassKind.Map)
                _mapUses.Add((map, _loc));
        }

        if (KernelSurface.OwnerOf(method)?.FullName == KernelSurface.UsdtContext)
        {
            st.Add(EmitUsdtMember(f, method, args));
            return;
        }

        if (TryIntrinsic(method, args, out var result))
        {
            if (result is { } value)
                st.Add(value);
            return;
        }

        var callee = method.Definition is { } def && def.Handle.Kind == System.Reflection.Metadata.HandleKind.MethodDefinition
            ? def.Assembly.GetMethod((System.Reflection.Metadata.MethodDefinitionHandle)def.Handle)
            : null;
        if (callee?.Body is null || !method.GenericArguments.IsDefaultOrEmpty)
            throw Unsupported(DiagnosticCodes.DisallowedCall, $"calls to '{Display(method)}' are not supported in BPF programs.");

        var returnsValue = !callee.Signature.ReturnType.IsVoid();
        var values = args.Select(a => a.Value is { } v
            ? v
            : throw Unsupported(DiagnosticCodes.DisallowedCall, $"the address of a MapValue, Packet or XdpContext local cannot be passed to '{Display(method)}'.")).ToList();

        if (KernelSurface.IsKernelAssembly(callee.DeclaringType.Assembly.Name) || callee.Signature.HasThis)
        {
            // Kernel-surface members with a body (the header getters) and methods of structs (this is a
            // pointer to the struct) are part of the language: inline them.
            var inlined = InlineCall(f, callee, values);
            if (inlined is { } value)
                st.Add(value);
            return;
        }

        var function = _owner.Callee(callee)
            ?? throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{Display(method)}' could not be compiled; see the errors reported for it.");
        var call = Emit(Op.Call, function.ReturnShape, [.. values]);
        call.Aux = function;
        if (returnsValue)
            st.Add(Entry.Of(call));
    }

    private static string Display(MethodRef method) => $"{method.DeclaringType}.{method.Name}";

    /// <summary>
    /// Splices a method body into the caller. The callee's blocks are translated right here,
    /// between a jump out of the current block and a return block that continues the caller.
    /// </summary>
    private Entry? InlineCall(Frame caller, ClrMethod callee, List<IrInst> args)
    {
        if (_inlining.Contains(callee))
            throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{callee.Name}' calls itself; recursion is not supported in BPF programs.");
        if (_inlining.Count >= MaxInlineDepth)
            throw Unsupported(DiagnosticCodes.DisallowedCall, $"calls nest more than {MaxInlineDepth} deep at '{callee.Name}'.");

        var callSite = _loc;
        var returnBlock = NewBlock();
        var prologue = NewBlock();
        EmitJump(prologue);
        prologue.Sealed = true;

        var frame = NewFrame(callee, caller, returnBlock);
        _inlining.Add(callee);
        EmitFrame(frame, prologue, args);
        _inlining.RemoveAt(_inlining.Count - 1);

        Seal(returnBlock);
        _cur = returnBlock;
        _loc = callSite;
        return callee.Signature.ReturnType.IsVoid()
            ? null
            : Entry.Of(ReadVar(new Var(frame.Id, VarKind.Ret, 0), returnBlock));
    }

    // ------------------------------------------------------------------ USDT

    /// <summary>The most arguments a USDT probe has, and the bytes of the description of one (Nbpf.Kernel's UsdtArgSpec): libbpf 1.7's.</summary>
    private const int UsdtArguments = 12, UsdtArgSpecSize = 24;

    /// <summary>A method of Nbpf.Kernel's UsdtRuntime, inlined here.</summary>
    private Entry InlineUsdt(Frame frame, string name, params IrInst[] args)
    {
        var kernel = _fn.Method.DeclaringType.Assembly.Set.Find(KernelSurface.Assembly)!;
        var runtime = kernel.GetType(kernel.FindType(KernelSurface.UsdtRuntime)!.Value);
        return InlineCall(frame, runtime.Methods.First(m => m.Name == name), [.. args])!.Value;
    }

    /// <summary>ctx.Arg, TryArg, ArgCount and Cookie of a UsdtContext.</summary>
    private Entry EmitUsdtMember(Frame frame, MethodRef method, Entry[] args)
    {
        var context = ValueOf(args[0]);
        if (method.Name is "get_ArgCount" or "get_Cookie")
            return InlineUsdt(frame, method.Name[4..], context);

        var index = PopLike(args[1]);
        if (index.Op != Op.Const || index.Imm is < 0 or >= UsdtArguments)
            throw Unsupported(DiagnosticCodes.DisallowedCall, $"'UsdtContext.{method.Name}' takes a constant index from 0 to {UsdtArguments - 1}.");
        return method.Name == "Arg"
            ? InlineUsdt(frame, "ArgValue", context, index)
            : InlineUsdt(frame, "TryArg", context, index, PopLike(args[2]));
    }

    // ------------------------------------------------------------------ the kernel surface

    /// <summary>Recognizes members of Nbpf.Kernel that mean something to the compiler beyond their body.</summary>
    private bool TryIntrinsic(MethodRef method, Entry[] args, out Entry? result)
    {
        result = null;
        if (KernelFields.FindExists(method) is { } exists)
        {
            // Whether a member exists in the kernel the program is loaded on: a constant the loader sets to 1 or 0 (FIELD_EXISTS), so that the verifier knows the answer and never explores the branch it rules out.
            var probe = Emit(Op.KernelFieldValue, IrShape.I32);
            probe.Imm = 1;
            probe.Sub = 2;
            probe.Aux = new KernelFieldRead(exists, 8, false);
            result = Entry.Of(probe);
            return true;
        }

        if (KernelFields.Find(method) is { } field)
        {
            result = Entry.Of(EmitKernelFieldRead(method, args, field));
            return true;
        }

        if (TracepointFields.Find(method) is { } traced)
        {
            result = EmitTracepointRead(method, args, traced);
            return true;
        }

        if (KernelSurface.IsSizeOf(method))
        {
            result = Entry.Of(Const(IrShape.I32, SizeOfGeneric(method)));
            return true;
        }

        if (KernelSurface.InlineArray(method) is var access && access is InlineArrayAccess.First or InlineArrayAccess.Element)
        {
            result = Entry.Of(EmitArrayElement(method, args, access));
            return true;
        }

        if (!KernelSurface.IsIntrinsic(method))
            return false;
        var owner = KernelSurface.OwnerOf(method)!;

        // A member of a socket is called on where the socket is. A local is a variable, read below; anywhere else (a field, a reference to one) it is memory
        // that holds the pointer, which is what the member is of.
        if (method.Signature.HasThis && TypeClass.IsSocket(method.DeclaringType) && args[0].Value is { } held)
            args[0] = Entry.Of(Load(held, MemType.U64, IrShape.Ptr, 0));

        if (ContextFields.Find(method) is { } contextField)
        {
            result = EmitContextField(method, args, contextField);
            return true;
        }

        if (ContextFields.FindPacket(method) is { } packetMember)
        {
            result = Entry.Of(EmitContextPacket(args, packetMember));
            return true;
        }

        if (owner.FullName == KernelSurface.UsdtRuntime)
        {
            // The context as a number, which register offsets are added to, and a pointer to one of the specs in the map value.
            if (method.Name == "RegistersAddress")
            {
                result = Entry.Of(ValueOf(args[0]));
                return true;
            }

            var index = PopLike(args[1]);
            if (index.Op != Op.Const)
                throw Unsupported(DiagnosticCodes.DisallowedCall, "the index of a USDT argument must be a constant.");
            result = Entry.Of(Offset(PopLike(args[0]), index.Imm * UsdtArgSpecSize));
            return true;
        }

        // The maps indexed by a key all do these three the same way, and the queue and the stack theirs.
        switch (KernelSurface.KeyedMaps.ContainsKey(owner.FullName) || MapSurface.IsKeyedMember(owner.FullName, method.Name) ? $"KeyedMap::{method.Name}"
            : KernelSurface.SequenceMaps.ContainsKey(owner.FullName) ? $"SequenceMap::{method.Name}"
            : owner.FullName == KernelSurface.TypedRingBuffer ? $"Nbpf.Kernel.RingBuffer::{method.Name}"
            : $"{owner.FullName}::{method.Name}")
        {
            case "SequenceMap::Push":
            {
                // bpf_map_push_elem(map, value, flags): 0 when the value was added.
                var map = PopLike(args[0]);
                var push = Emit(Op.CallHelper, IrShape.I64, map, PopLike(args[1]), PopLike(args[2]));
                push.Aux = "bpf_map_push_elem";
                push.Buffers = ValueBuffer(map, 1);
                result = Entry.Of(EmitCompare(CmpOp.Eq, push, Const(IrShape.I64, 0)));
                return true;
            }

            case "SequenceMap::Pop" or "SequenceMap::Peek":
            {
                // bpf_map_pop_elem(map, value) and bpf_map_peek_elem(map, value) copy the value to the out parameter, and answer 0 when there was one.
                var map = PopLike(args[0]);
                var value = PopLike(args[1]);
                var take = Emit(Op.CallHelper, IrShape.I64, map, value);
                take.Aux = method.Name == "Pop" ? "bpf_map_pop_elem" : "bpf_map_peek_elem";
                take.Buffers = ValueBuffer(map, 1);
                var taken = EmitCompare(CmpOp.Eq, take, Const(IrShape.I64, 0));
                // The kernel does not promise what a failed call leaves there: an empty queue or stack zeroes it, but from 6.6 a lock that cannot be had
                // (-EBUSY) leaves what was there. The out value of a false is default, as C# has it.
                ZeroUnless(taken, value, SizeOfSequenceValue(method));
                result = Entry.Of(taken);
                return true;
            }

            case "Nbpf.Kernel.FentryContext::Arg" or "Nbpf.Kernel.FexitContext::Arg" or "Nbpf.Kernel.RawTracepointContext::Arg"
                or "Nbpf.Kernel.FmodRetContext::Arg" or "Nbpf.Kernel.LsmContext::Arg":
            {
                var index = PopLike(args[1]);
                if (index.Op != Op.Const || index.Imm is < 0 or >= MaxArgumentSlots)
                    throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{owner.FullName["Nbpf.Kernel.".Length..]}.Arg' takes a constant index from 0 to {MaxArgumentSlots - 1}: the verifier checks each read of the context against the function's prototype.");
                result = Entry.Of(Load(ValueOf(args[0]), MemType.U64, IrShape.I64, index.Imm * 8));
                return true;
            }

            case "Nbpf.Kernel.FexitContext::get_ReturnValue" or "Nbpf.Kernel.FmodRetContext::get_ReturnValue":
                result = Entry.Of(Load(ValueOf(args[0]), MemType.U64, IrShape.I64, ReturnSlot() * 8));
                return true;

            case "Nbpf.Kernel.IteratorContext::get_Seq" or "Nbpf.Kernel.IteratorContext::get_SessionId" or "Nbpf.Kernel.IteratorContext::get_SequenceNumber":
                result = Entry.Of(ReadIteratorMeta(ValueOf(args[0]), method.Name["get_".Length..]));
                return true;

            case "Nbpf.Kernel.PerfEventContext::get_SamplePeriod" or "Nbpf.Kernel.PerfEventContext::get_Address" or "Nbpf.Kernel.PerfEventContext::get_InstructionPointer"
                or "Nbpf.Kernel.PerfEventContext::get_StackPointer" or "Nbpf.Kernel.PerfEventContext::get_FramePointer":
                result = Entry.Of(EmitPerfRead(ValueOf(args[0]), method.Name["get_".Length..], 0));
                return true;

            case "Nbpf.Kernel.PerfEventContext::Arg":
            {
                var index = PopLike(args[1]);
                if (index.Op != Op.Const || index.Imm is < 0 or >= ProgramParameters.ProbeRegisters)
                    throw Unsupported(DiagnosticCodes.DisallowedCall, $"'PerfEventContext.Arg' takes a constant index from 0 to {ProgramParameters.ProbeRegisters - 1}: the registers arguments are passed in.");
                result = Entry.Of(EmitPerfRead(ValueOf(args[0]), "Arg", (int)index.Imm));
                return true;
            }

            case "Nbpf.Kernel.Bpf::KptrRead":
            {
                // The per-CPU object the field keeps: one load, and the verifier knows the field by its tag.
                var kept = Load(PopLike(args[0]), MemType.U64, IrShape.Ptr, 0);
                kept.Aux = KptrLoad.Instance;
                result = Entry.Of(kept);
                return true;
            }

            case "Nbpf.Kernel.Vmlinux::Regs":
                // The context is the pt_regs pointer; as a KPtr it is the same register.
                result = Entry.Of(ValueOf(args[0]));
                return true;

            case "Nbpf.Kernel.Packet::TryRead":
            {
                var size = SizeOfGeneric(method);
                var withOffset = args.Length == 3;
                var offset = withOffset ? PopLike(args[1]) : Const(IrShape.I32, 0);
                var destination = PopLike(args[^1]);
                var read = Emit(Op.PacketTryRead, IrShape.I32, ValueOf(args[0]), offset, destination);
                read.Imm = size;
                read.Aux = method.GenericArguments[0].ToString();
                result = Entry.Of(read);
                return true;
            }

            case "Nbpf.Kernel.Packet::Has":
            {
                var has = Emit(Op.PacketHas, IrShape.I32, ValueOf(args[0]), PopLike(args[1]));
                has.Imm = SizeOfGeneric(method);
                result = Entry.Of(has);
                return true;
            }

            case "Nbpf.Kernel.Packet::RefAt":
            {
                var at = Emit(Op.PacketRefAt, IrShape.Ptr, ValueOf(args[0]), PopLike(args[1]));
                at.Imm = SizeOfGeneric(method);
                result = Entry.Of(at);
                return true;
            }

            case "Nbpf.Kernel.Vmlinux::CurrentTask":
            {
                // bpf_get_current_task, typed: the address of the running thread's task_struct.
                var task = Emit(Op.CallHelper, IrShape.Ptr);
                task.Aux = "bpf_get_current_task";
                result = Entry.Of(task);
                return true;
            }

            case "Nbpf.Kernel.KPtr`1::get_IsNull" when args[0].Value is { } address:
                // The receiver is where the pointer is kept (a field, a global, a ref): the pointer there is tested. A local's receiver is its variable, below.
                result = Entry.Of(EmitCompare(CmpOp.Eq, Load(address, MemType.U64, IrShape.Ptr, 0), Const(IrShape.Ptr, 0)));
                return true;

            case "Nbpf.Kernel.MapValue`1::get_IsNull" or "Nbpf.Kernel.KPtr`1::get_IsNull" or "Nbpf.Kernel.BpfSocket::get_IsNull" or "Nbpf.Kernel.BpfTcpSocket::get_IsNull" or "Nbpf.Kernel.PercpuPtr`1::get_IsNull"
                or "Nbpf.Kernel.InnerMap`1::get_IsNull":
                result = Entry.Of(EmitCompare(CmpOp.Eq, ValueOf(args[0]), Const(IrShape.Ptr, 0)));
                return true;

            case "Nbpf.Kernel.InnerMap`1::get_Map":
            {
                // The pointer the lookup gave, which operations on the map take, with what they need to know of the inner maps.
                var type = ((GenericInstSig)method.DeclaringType).Arguments[0];
                var inner = Emit(Op.InnerMap, IrShape.Ptr, ValueOf(args[0]));
                inner.Aux = MapSurface.Template(type, out var refusal) ?? throw (refusal is null
                    ? Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}' is not a map type of Nbpf.Kernel, which the inner maps of a map of maps are.")
                    : Unsupported(refusal.Code, refusal.Message));
                result = Entry.Of(inner);
                return true;
            }

            case "Nbpf.Kernel.Arena::Ref":
            {
                var arena = PopLike(args[0]);
                var cast = Emit(Op.ArenaCast, IrShape.Ptr, arena, PopLike(args[1]));
                result = Entry.Of(cast);
                return true;
            }

            case "Nbpf.Kernel.BloomFilter`1::Add" or "Nbpf.Kernel.BloomFilter`1::MayContain":
            {
                // bpf_map_push_elem(map, value, flags) adds, and bpf_map_peek_elem(map, value) asks: both answer 0 for yes.
                var map = PopLike(args[0]);
                var add = method.Name == "Add";
                var call = add
                    ? Emit(Op.CallHelper, IrShape.I64, map, PopLike(args[1]), Const(IrShape.I64, 0))
                    : Emit(Op.CallHelper, IrShape.I64, map, PopLike(args[1]));
                call.Aux = add ? "bpf_map_push_elem" : "bpf_map_peek_elem";
                call.Buffers = ValueBuffer(map, 1);
                result = Entry.Of(EmitCompare(CmpOp.Eq, call, Const(IrShape.I64, 0)));
                return true;
            }

            case "Nbpf.Kernel.MapValue`1::get_Value":
                result = Entry.Of(Emit(Op.MapValueRef, IrShape.Ptr, ValueOf(args[0])));
                return true;

            case "KeyedMap::Lookup":
            {
                var map = PopLike(args[0]);
                var lookup = Emit(Op.MapLookup, IrShape.Ptr, map, PopLike(args[1]));
                lookup.Aux = map.Aux;
                result = Entry.Of(lookup);
                return true;
            }

            case "KeyedMap::Update":
            {
                var map = PopLike(args[0]);
                // 0 or a negative errno, which is an int: kernels before 6.4 do not sign extend it, so only the low half is compared.
                var update = Emit(Op.MapUpdate, IrShape.I32, map, PopLike(args[1]), PopLike(args[2]), PopLike(args[3]));
                update.Aux = map.Aux;
                result = Entry.Of(EmitCompare(CmpOp.Eq, update, Const(IrShape.I32, 0)));
                return true;
            }

            case "KeyedMap::Delete":
            {
                var map = PopLike(args[0]);
                var delete = Emit(Op.MapDelete, IrShape.I32, map, PopLike(args[1]));
                delete.Aux = map.Aux;
                result = Entry.Of(EmitCompare(CmpOp.Eq, delete, Const(IrShape.I32, 0)));
                return true;
            }

            case "Nbpf.Kernel.RingBuffer::Output":
            {
                // bpf_ringbuf_output(ringbuf, data, size, flags): the value is copied from the stack; 0, or an error when there is no room.
                var map = PopLike(args[0]);
                var call = Emit(Op.CallHelper, IrShape.I64, map, PopLike(args[1]), Const(IrShape.I32, SizeOfEvent(method)), PopLike(args[2]));
                call.Aux = "bpf_ringbuf_output";
                call.Buffers = [(1, SizeOfEvent(method))];
                result = Entry.Of(EmitCompare(CmpOp.Eq, call, Const(IrShape.I64, 0)));
                return true;
            }

            case "Nbpf.Kernel.RingBuffer::Reserve":
            {
                var map = PopLike(args[0]);
                var reserve = Emit(Op.RingbufReserve, IrShape.Ptr, map);
                reserve.Aux = map.Aux;
                reserve.Imm = SizeOfEvent(method);
                result = Entry.Of(reserve);
                return true;
            }

            case "Nbpf.Kernel.RingBuffer::Submit" or "Nbpf.Kernel.RingBuffer::Discard":
            {
                // The record is the pointer Reserve returned (checked for null): bpf_ringbuf_submit(data, flags).
                var call = Emit(Op.CallHelper, IrShape.Void, PopLike(args[1]), PopLike(args[2]));
                call.Aux = method.Name == "Submit" ? "bpf_ringbuf_submit" : "bpf_ringbuf_discard";
                return true;
            }

            case "Nbpf.Kernel.ProgramArray::TailCall":
            {
                // bpf_tail_call(ctx, map, index): only returns when it fails, so the code after it is the fallback.
                var map = PopLike(args[0]);
                var call = Emit(Op.CallHelper, IrShape.Void, PopLike(args[1]), map, PopLike(args[2]));
                call.Aux = "bpf_tail_call";
                return true;
            }

            case "Nbpf.Kernel.Atomic::Add" or "Nbpf.Kernel.Atomic::FetchAdd":
            {
                var pointee = method.Signature.Parameters[0] is ByRefSig { Element: var element } ? element : method.Signature.Parameters[0];
                var mem = MemOf(pointee, out var shape);
                if (mem is not (MemType.U32 or MemType.S32 or MemType.U64))
                    throw Unsupported(DiagnosticCodes.UnsupportedType, $"atomic operations work on 32-bit and 64-bit integers, not '{pointee}'.");
                var fetch = method.Name == "FetchAdd";
                var atomic = Emit(Op.AtomicAdd, fetch ? shape : IrShape.Void, PopLike(args[0]), PopLike(args[1]));
                atomic.Sub = (int)mem.Value;
                atomic.Imm = fetch ? 1 : 0;
                result = fetch ? Entry.Of(atomic) : null;
                return true;
            }

            case "Nbpf.Kernel.NetworkOrder::ToHost" or "Nbpf.Kernel.NetworkOrder::ToNetwork":
            {
                var width = method.Signature.Parameters[0] is PrimitiveSig parameter
                    ? parameter.Code switch { System.Reflection.Metadata.PrimitiveTypeCode.UInt16 => 16, System.Reflection.Metadata.PrimitiveTypeCode.UInt64 => 64, _ => 32 }
                    : 32;
                var swap = Emit(Op.Bswap, width == 64 ? IrShape.I64 : IrShape.I32, PopLike(args[0]));
                swap.Imm = width;
                result = Entry.Of(swap);
                return true;
            }
        }

        if (HelperStubs.Find(method) is { } stub)
        {
            result = EmitHelperStub(method, args, stub);
            return true;
        }

        if (owner.FullName == "Nbpf.Kernel.Bpf" && method.Name is "GetCurrentComm" or "CsumDiff" or "SkbLoadBytes")
        {
            // Helpers that take a buffer on the stack and its size: the size is the buffer type's, so no call can say a size that is not the buffer's.
            var info = HelperTable.FindByMethodName(method.Name)!;
            IrInst call;
            if (method.Name == "SkbLoadBytes")
            {
                // bpf_skb_load_bytes(skb, offset, to, len)
                call = Emit(Op.CallHelper, IrShape.I64, PopLike(args[0]), PopLike(args[1]), PopLike(args[2]), Const(IrShape.I32, SizeOfGeneric(method)));
            }
            else if (method.Name == "GetCurrentComm")
            {
                // bpf_get_current_comm(buf, size_of_buf)
                call = Emit(Op.CallHelper, IrShape.I64, PopLike(args[0]), Const(IrShape.I32, SizeOfGeneric(method)));
            }
            else
            {
                // bpf_csum_diff(from, from_size, to, to_size, seed): one buffer is the checksum of that buffer, two are the difference "to" makes over "from".
                // The helper takes sizes in whole 32-bit words.
                var two = method.GenericArguments.Length == 2;
                var toSize = SizeOfGeneric(method, two ? 1 : 0);
                var fromSize = two ? SizeOfGeneric(method, 0) : 0;
                foreach (var size in two ? new[] { fromSize, toSize } : new[] { toSize })
                    if (size % 4 != 0)
                        throw Unsupported(DiagnosticCodes.UnsupportedType, $"Bpf.CsumDiff takes buffers whose size is a multiple of 4 bytes (it sums 32-bit words), not {size}.");
                var from = two ? PopLike(args[0]) : Const(IrShape.I64, 0);
                var to = PopLike(args[two ? 1 : 0]);
                var seed = PopLike(args[two ? 2 : 1]);
                call = Emit(Op.CallHelper, IrShape.I64, from, Const(IrShape.I32, fromSize), to, Const(IrShape.I32, toSize), seed);
            }

            call.Aux = info.KernelName;
            // The buffers among them, for the packet bounds analysis: each is followed by its size.
            call.Buffers = Enumerable.Range(0, call.Operands.Count - 1)
                .Where(i => call.Operands[i].Shape == IrShape.Ptr && call.Operands[i + 1] is { Op: Op.Const })
                .Select(i => (i, (int)call.Operands[i + 1].Imm))
                .ToList();
            result = Entry.Of(call);
            return true;
        }

        if (owner.FullName == "Nbpf.Kernel.Bpf")
        {
            var info = HelperTable.FindByMethodName(method.Name)
                ?? throw Unsupported(DiagnosticCodes.DisallowedCall, $"'Bpf.{method.Name}' is not a kernel helper: the helper table has no bpf_ function of that name.");
            var cls = TypeClass.Classify(method.Signature.ReturnType);
            var helper = Emit(Op.CallHelper, cls.Kind == ClassKind.Void ? IrShape.Void : cls.Shape, args.Select(PopLike).ToArray());
            helper.Aux = info.KernelName;
            result = cls.Kind == ClassKind.Void ? null : Entry.Of(helper);
            return true;
        }

        return false;
    }

    /// <summary>The value a queue or a stack takes or gives, as a buffer of the helper's operand at <paramref name="operand"/>.</summary>
    private static List<(int Operand, int Size)>? ValueBuffer(IrInst map, int operand) =>
        map.Aux is MapInfo info && TypeLayouts.Of(info.Value, out _) is { } value ? [(operand, value.Size)] : null;

    /// <summary>
    /// The reference to one element of an inline array (<c>eth.HDest[1]</c>): the array's address plus the index times the element's size. C# only asks for
    /// a reference this way with a constant index, which it has checked against the array's length.
    /// </summary>
    private IrInst EmitArrayElement(MethodRef method, Entry[] args, InlineArrayAccess access)
    {
        var array = PopLike(args[0]);
        if (method.GenericArguments.Length != 2 || TypeLayouts.Of(method.GenericArguments[1], out var why) is not { } element)
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"the elements of an array of '{method.GenericArguments.LastOrDefault()}' cannot be read.");
        if (access == InlineArrayAccess.First)
            return array;

        var index = PopLike(args[1]);
        if (index.Op != Op.Const)
            throw Unsupported(DiagnosticCodes.UnsupportedType, "an array in a structure is indexed by a constant (`h.HDest[1]`).");
        return index.Imm == 0 ? array : Offset(array, index.Imm * element.Size);
    }

    /// <summary>
    /// A read of one field of a kernel structure through a <c>KPtr</c>, as a probe read: the field's address is
    /// the pointer plus an offset that a CO-RE relocation corrects at load time, read with
    /// <c>bpf_probe_read_kernel</c> into a stack slot (which fails to zero, never to a fault), and loaded from
    /// there. The relocation is on the instruction that adds the offset.
    /// </summary>
    private IrInst EmitKernelFieldRead(MethodRef method, Entry[] args, KernelFieldInfo field)
    {
        var pointer = PopLike(args[0]);
        if (field.Kind == KernelFieldKind.Bits)
            return EmitBitfieldRead(method, pointer, field);

        var type = method.Signature.ReturnType;
        var kind = field.Kind == KernelFieldKind.Array ? field.ElementKind : field.Kind;
        IrInst? index = null;
        if (field.Kind == KernelFieldKind.Array)
        {
            if (args.Length != 2)
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"the kernel array {field.Struct}.{field.Member} is read one element at a time: {field.Member}(index).");
            index = PopLike(args[1]);
        }

        if (kind == KernelFieldKind.Address)
        {
            // An embedded structure, or an element of an array of structures: the address, no read. The same relocated add.
            var embedded = Emit(Op.KernelFieldAddr, IrShape.Ptr, pointer);
            embedded.Imm = field.Offset;
            embedded.Aux = new KernelFieldRead(field, field.ElementSize, false);
            return index is null ? embedded : ElementAddress(embedded, index, field.ElementSize, field.Length);
        }

        MemType mem;
        IrShape shape;
        if (kind == KernelFieldKind.Pointer)
        {
            // The pointer itself is read: eight bytes, kept as a pointer.
            (mem, shape) = (MemType.U64, IrShape.Ptr);
        }
        else
        {
            if (type is ByRefSig or PointerSig)
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"the kernel field {field.Struct}.{field.Member} is a pointer, which is read as a KPtr, not as '{type}'.");
            mem = MemOf(type, out shape)
                ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"the kernel field {field.Struct}.{field.Member} has type '{type}', which cannot be read yet.");
        }

        var size = SizeOf(mem);
        var info = new KernelFieldRead(field, size, mem is MemType.S8 or MemType.S16 or MemType.S32);
        var address = Emit(Op.KernelFieldAddr, IrShape.Ptr, pointer);
        address.Imm = field.Offset;
        address.Aux = info;
        var source = index is null ? address : ElementAddress(address, index, size, field.Length);

        var read = Emit(Op.KernelLoad, shape, source);
        read.Sub = (int)mem;
        read.Aux = info;
        return read;
    }

    private static int SizeOf(MemType mem) => mem switch { MemType.U8 or MemType.S8 => 1, MemType.U16 or MemType.S16 => 2, MemType.U32 or MemType.S32 => 4, _ => 8 };

    /// <summary>The element of an array: its relocated start plus index times the element size. A constant index inside the array is a constant offset, which a direct load can have.</summary>
    private IrInst ElementAddress(IrInst start, IrInst index, int elementSize, int length)
    {
        if (index.Op == Op.Const && index.Imm >= 0 && index.Imm < length)
        {
            var at = Emit(Op.Binary, IrShape.Ptr, start, Const(IrShape.I64, index.Imm * elementSize));
            at.Sub = (int)BinOp.Add;
            return at;
        }

        var wide = Convert(ConvKind.SExt64, IrShape.I64, index);
        var scaled = elementSize == 1 ? wide : Emit(Op.Binary, IrShape.I64, wide, Const(IrShape.I64, elementSize));
        if (elementSize != 1)
            scaled.Sub = (int)BinOp.Mul;
        var element = Emit(Op.Binary, IrShape.Ptr, start, scaled);
        element.Sub = (int)BinOp.Add;
        return element;
    }

    /// <summary>
    /// A bit-field, the way libbpf's BPF_CORE_READ_BITFIELD_PROBED reads one: read the smallest naturally aligned unit that holds it, whose
    /// byte offset and size are CO-RE relocations, into a zeroed 64-bit slot; shift it left, then right (arithmetic when the field is signed),
    /// by amounts that are relocations too. The immediates are what the same algorithm gives for the pinned kernel; the loader replaces them.
    /// </summary>
    private IrInst EmitBitfieldRead(MethodRef method, IrInst pointer, KernelFieldInfo field)
    {
        var type = method.Signature.ReturnType;
        var mem = MemOf(type, out var shape)
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"the kernel bit-field {field.Struct}.{field.Member} has type '{type}', which cannot be read yet.");
        var typeSize = SizeOf(mem);
        var signed = mem is MemType.S8 or MemType.S16 or MemType.S32;
        var (bitOffset, bitSize) = ((long)field.Offset, (long)field.Length);

        // The unit: the member type's size, doubled until it covers the field, aligned to itself.
        var unit = (long)typeSize;
        var unitOffset = bitOffset / 8 / unit * unit;
        while (bitOffset + bitSize - unitOffset * 8 > unit * 8)
        {
            if (unit >= 8)
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"the kernel bit-field {field.Struct}.{field.Member} cannot be covered by one 64-bit read.");
            unit *= 2;
            unitOffset = bitOffset / 8 / unit * unit;
        }

        var info = new KernelFieldRead(field, typeSize, signed);
        IrInst Relocated(int coreKind, long value, IrShape valueShape)
        {
            var inst = Emit(Op.KernelFieldValue, valueShape);
            inst.Imm = value;
            inst.Sub = coreKind;
            inst.Aux = info;
            return inst;
        }

        var slot = NewSlot($"{field.Struct}.{field.Member}", 8, 8, null);
        var address = Emit(Op.KernelFieldAddr, IrShape.Ptr, pointer);
        address.Imm = unitOffset;
        address.Aux = info;
        var read = Emit(Op.CallHelper, IrShape.Void, StackAddr(slot, 0), Relocated(1, unit, IrShape.I32), address); // 1: BYTE_SIZE
        read.Aux = "bpf_probe_read_kernel";

        var word = Load(StackAddr(slot, 0), MemType.U64, IrShape.I64, 0);
        var shifted = Emit(Op.Binary, IrShape.I64, word, Relocated(4, 64 - (bitOffset + bitSize - unitOffset * 8), IrShape.I64)); // 4: LSHIFT_U64
        shifted.Sub = (int)BinOp.Shl;
        var field64 = Emit(Op.Binary, IrShape.I64, shifted, Relocated(5, 64 - bitSize, IrShape.I64)); // 5: RSHIFT_U64
        field64.Sub = (int)(signed ? BinOp.SShr : BinOp.UShr);
        return shape == IrShape.I64 ? field64 : Convert(ConvKind.ToI32, IrShape.I32, field64);
    }

    /// <summary>More arguments than any kernel function takes; what bounds a constant index.</summary>
    private const int MaxArgumentSlots = 32;

    /// <summary>The context slot of the traced function's return value, which follows its arguments.</summary>
    private int ReturnSlot()
    {
        if (_fn.Program is not { Kind: ProgramKind.Fexit or ProgramKind.FmodRet } program)
            throw Unsupported(DiagnosticCodes.DisallowedCall, "'ReturnValue' is read in the [Fexit] or [FmodRet] program itself: where the value is depends on which function it is on. Pass it on as an argument.");

        _fn.ReadsReturnSlot = true;
        return ProgramParameters.Bind(_fn.Method, program, _owner.Options.TargetKernel, out _)?.ReturnSlot
            ?? throw Unsupported(DiagnosticCodes.DisallowedCall,
                $"'ReturnValue' needs the compiler to know '{ProgramParameters.Function(program)}' and that it returns something; declare the arguments and then the return value as parameters instead.");
    }

    /// <summary>The value of an argument, which for an intrinsic is never the address of a variable.</summary>
    private IrInst PopLike(Entry entry) =>
        entry.Value is { } value ? Canon(value) : throw Unsupported(DiagnosticCodes.DisallowedCall, "the address of a MapValue, Packet or XdpContext local cannot be used as an argument.");

    /// <summary>Zeroes <paramref name="size"/> bytes at <paramref name="destination"/> on the path where <paramref name="succeeded"/> is false.</summary>
    private void ZeroUnless(IrInst succeeded, IrInst destination, int size)
    {
        var failed = NewBlock();
        var done = NewBlock();
        var branch = Emit(Op.Branch, IrShape.Void, succeeded);
        branch.Targets.Add(done);
        AddEdge(_cur, done);
        branch.Targets.Add(failed);
        AddEdge(_cur, failed);
        Seal(failed);

        _cur = failed;
        Emit(Op.MemZero, IrShape.Void, destination).Imm = size;
        EmitJump(done);
        Seal(done);
        _cur = done;
    }

    /// <summary>The size of a value of the queue or stack whose method is called.</summary>
    private int SizeOfSequenceValue(MethodRef method)
    {
        var type = ((GenericInstSig)method.DeclaringType).Arguments[0];
        return TypeLayouts.Of(type, out var why)?.Size
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}' cannot be taken from a queue or a stack: {why}.");
    }

    /// <summary>The size of the event a ring buffer call sends: the method's type argument for the untyped buffer, the buffer's own for <c>RingBuffer&lt;TEvent&gt;</c>.</summary>
    private int SizeOfEvent(MethodRef method)
    {
        if (method.DeclaringType is not GenericInstSig { Generic.FullName: KernelSurface.TypedRingBuffer } typed)
            return SizeOfGeneric(method);

        var type = typed.Arguments[0];
        return TypeLayouts.Of(type, out var why)?.Size
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}' cannot be sent through a ring buffer: {why}.");
    }

    private int SizeOfGeneric(MethodRef method, int argument = 0)
    {
        var type = method.GenericArguments[argument];
        return TypeLayouts.Of(type, out var why)?.Size
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{method.Name}' needs the size of '{type}', which cannot be told: {why}.");
    }
}
