using System.Reflection.Emit;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

internal sealed partial class FunctionBuilder
{
    private static readonly Dictionary<string, CmpOp> BranchCompares = new()
    {
        ["beq"] = CmpOp.Eq, ["bne.un"] = CmpOp.Ne,
        ["blt"] = CmpOp.Slt, ["ble"] = CmpOp.Sle, ["bgt"] = CmpOp.Sgt, ["bge"] = CmpOp.Sge,
        ["blt.un"] = CmpOp.Ult, ["ble.un"] = CmpOp.Ule, ["bgt.un"] = CmpOp.Ugt, ["bge.un"] = CmpOp.Uge,
    };

    private static readonly Dictionary<string, (string Code, string Message)> Rejected = new()
    {
        ["newobj"] = (DiagnosticCodes.Allocation, "allocating objects with 'new' is not supported in BPF programs"),
        ["newarr"] = (DiagnosticCodes.Allocation, "arrays are not supported in BPF programs"),
        ["ldc.r4"] = (DiagnosticCodes.FloatingPoint, "floating point is not supported in BPF programs"),
        ["ldc.r8"] = (DiagnosticCodes.FloatingPoint, "floating point is not supported in BPF programs"),
        ["throw"] = (DiagnosticCodes.ExceptionHandling, "throwing exceptions is not supported in BPF programs"),
        ["rethrow"] = (DiagnosticCodes.ExceptionHandling, "exceptions are not supported in BPF programs"),
        ["leave"] = (DiagnosticCodes.ExceptionHandling, "exception handling is not supported in BPF programs"),
        ["box"] = (DiagnosticCodes.Allocation, "boxing is not supported in BPF programs"),
        ["unbox"] = (DiagnosticCodes.Allocation, "boxing is not supported in BPF programs"),
        ["unbox.any"] = (DiagnosticCodes.Allocation, "boxing is not supported in BPF programs"),
        ["castclass"] = (DiagnosticCodes.UnsupportedInstruction, "type tests and casts of objects are not supported in BPF programs"),
        ["isinst"] = (DiagnosticCodes.UnsupportedInstruction, "type tests and casts of objects are not supported in BPF programs"),
        ["ldftn"] = (DiagnosticCodes.IndirectCall, "delegates and function pointers are not supported in BPF programs"),
        ["ldvirtftn"] = (DiagnosticCodes.IndirectCall, "delegates and function pointers are not supported in BPF programs"),
        ["calli"] = (DiagnosticCodes.IndirectCall, "indirect calls are not supported in BPF programs"),
        ["ldtoken"] = (DiagnosticCodes.UnsupportedInstruction, "reflection tokens are not supported in BPF programs"),
        ["localloc"] = (DiagnosticCodes.UnsupportedInstruction, "stackalloc is not supported in BPF programs"),
        ["ldlen"] = (DiagnosticCodes.UnsupportedType, "arrays are not supported in BPF programs"),
        ["jmp"] = (DiagnosticCodes.UnsupportedInstruction, "'jmp' is not supported in BPF programs"),
    };

    // ------------------------------------------------------------------ blocks

    private void TranslateBlock(Frame f, IlBlock il)
    {
        var ir = f.Ir[il.Index];
        _cur = ir;
        _loc = f.OuterLoc ?? Location(f.Body, il.StartOffset);

        // Stack positions are variables: whatever predecessors left there is what we start with.
        var stack = new List<Entry>();
        for (var k = 0; k < il.EntryDepth; k++)
            stack.Add(Entry.Of(ReadVar(new Var(f.Id, VarKind.Stack, k), ir)));

        if (ir.Preds.Count == 1 && ir.EntryFacts.Count > 0)
            ApplyFacts(f, ir);

        var terminated = false;
        for (var i = 0; i < il.Instructions.Count; i++)
        {
            var instruction = il.Instructions[i];
            _loc = f.OuterLoc ?? Location(f.Body, instruction.Offset);
            terminated = Translate(f, il, instruction, i + 1 < il.Instructions.Count ? il.Instructions[i + 1] : null, stack);
        }

        if (!terminated)
        {
            // Falls into the next block.
            Spill(f, stack);
            EmitJump(f.Ir[il.Successors[0].Index]);
        }

        foreach (var successor in il.Successors)
            Filled(f, successor.Index);
    }

    /// <summary>Leaves the evaluation stack in its variables for the blocks that follow.</summary>
    private void Spill(Frame f, List<Entry> stack)
    {
        for (var k = 0; k < stack.Count; k++)
        {
            if (stack[k].Value is not { } value)
                throw Unsupported(DiagnosticCodes.UnsupportedInstruction, "the address of a MapValue, Packet or XdpContext local cannot be carried across a branch.");
            WriteVar(f, new Var(f.Id, VarKind.Stack, k), _cur, Canon(value));
        }
    }

    /// <summary>
    /// On entry to a block reached along one branch edge: a pointer the branch proved
    /// non-null is replaced, in every variable that held it, by a <see cref="Op.Refine"/>
    /// copy that carries that knowledge. Anything dominated by this block sees the copy; a join
    /// with a path that did not check merges back to "maybe null".
    /// </summary>
    private void ApplyFacts(Frame f, IrBlock ir)
    {
        foreach (var fact in ir.EntryFacts.ToList())
        {
            if (fact.Fact != Fact.NonNull)
                continue;

            IrInst? refined = null;
            foreach (var variable in f.Written.Where(v => IsRefinable(f, v)).ToList())
            {
                if (LookupDefined(variable, ir) is not { } current || Canon(current) != Canon(fact.Value))
                    continue;

                refined ??= Emit(Op.Refine, IrShape.Ptr, Canon(fact.Value));
                _def[(variable, ir)] = refined;
            }
        }
    }

    private static bool IsRefinable(Frame f, Var v) => v.Kind switch
    {
        VarKind.Local => f.LocalClass[v.Index].IsMapValue,
        VarKind.Arg => f.ArgClass[v.Index].IsMapValue,
        _ => false,
    };

    /// <summary>The value a variable has on entry to <paramref name="block"/>, found without creating anything (no phis, no reads).</summary>
    private IrInst? LookupDefined(Var variable, IrBlock block)
    {
        for (var steps = 0; steps < 64; steps++)
        {
            if (_def.TryGetValue((variable, block), out var value))
                return Canon(value);
            if (!block.Sealed || block.Preds.Count != 1)
                return null;
            block = block.Preds[0];
        }

        return null;
    }

    // ------------------------------------------------------------------ instructions

    private Entry Pop(List<Entry> stack)
    {
        if (stack.Count == 0)
            throw new InvalidOperationException("evaluation stack underflow after the depth analysis accepted the method");
        var entry = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        return entry.Value is { } value ? Entry.Of(Canon(value)) : entry;
    }

    private IrInst PopValue(List<Entry> stack)
    {
        var entry = Pop(stack);
        return entry.Value ?? throw Unsupported(DiagnosticCodes.UnsupportedInstruction,
            "the address of a MapValue, Packet or XdpContext local can only be used to call its own methods.");
    }

    /// <summary>The value an entry stands for; for the address of a wrapper variable, that variable's current value.</summary>
    private IrInst ValueOf(Entry entry) =>
        entry.Value is { } value ? Canon(value) : ReadVar(entry.Addr!.Value, _cur);

    /// <returns>True when the instruction ended the block.</returns>
    private bool Translate(Frame f, IlBlock il, Instruction ins, Instruction? next, List<Entry> st)
    {
        var stem = IlNames.Stem(ins.OpCode, out var implicitValue);
        int Index() => implicitValue ?? (int)ins.Operand!;

        switch (stem)
        {
            case "nop" or "break" or "volatile." or "unaligned." or "readonly." or "constrained." or "tail." or "no.":
                return false;

            // ---- arguments and locals
            case "ldarg":
                st.Add(Entry.Of(ReadArg(f, Index())));
                return false;
            case "ldarga":
                st.Add(AddressOfArg(f, Index()));
                return false;
            case "starg":
                WriteArg(f, Index(), PopValue(st));
                return false;
            case "ldloc":
                // C# reads a field of a struct local as `ldloc; ldfld`. Nothing is copied: that is the
                // field read in place, so the struct's address stands in for its value.
                st.Add(Entry.Of(f.LocalClass[Index()].Kind == ClassKind.Aggregate && next?.OpCode.Name == "ldfld"
                    ? StackAddr(f.LocalSlots[Index()]!, 0)
                    : ReadLocal(f, Index())));
                return false;
            case "ldloca":
                st.Add(AddressOfLocal(f, Index()));
                return false;
            case "stloc":
                WriteLocal(f, Index(), PopValue(st));
                return false;

            // ---- constants and stack shuffling
            case "ldc.i4":
                st.Add(Entry.Of(Const(IrShape.I32, implicitValue ?? (int)ins.Operand!)));
                return false;
            case "ldc.i8":
                st.Add(Entry.Of(Const(IrShape.I64, (long)ins.Operand!)));
                return false;
            case "ldnull":
                st.Add(Entry.Of(Const(IrShape.Ptr, 0)));
                return false;
            case "ldftn" when Callbacks.Of(next) is { } wanted:
            {
                // A callback, named: the function is compiled on its own, and the helper is given its address.
                var named = (MethodRef)ins.Operand!;
                var callback = named.Definition is { } def && def.Handle.Kind == System.Reflection.Metadata.HandleKind.MethodDefinition
                    ? def.Assembly.GetMethod((System.Reflection.Metadata.MethodDefinitionHandle)def.Handle)
                    : null;
                if (callback?.Body is null || callback.Signature.HasThis || !named.GenericArguments.IsDefaultOrEmpty)
                    throw Unsupported(DiagnosticCodes.IndirectCall, $"'{named.Name}' cannot be a callback: give a static method of your own, by name (a lambda is not one).");
                var address = Emit(Op.FuncAddr, IrShape.Ptr);
                var offset = wanted.Node is { } node ? NodeOffset(named, wanted.Object!, node) : 0;
                address.Aux = _owner.Callback(callback, wanted.FirstRegister, offset)
                    ?? throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{named.Name}' could not be compiled; see the errors reported for it.");
                st.Add(Entry.Of(address));
                return false;
            }
            case "newobj" when Callbacks.Of(ins) is not null:
            {
                // The delegate is the function: drop the null target it was given.
                var function = Pop(st);
                Pop(st);
                st.Add(function);
                return false;
            }
            case "ldstr":
            {
                // A literal is read-only data of the object; a helper that takes a string is given its address.
                var literal = Emit(Op.GlobalAddr, IrShape.Ptr);
                literal.Aux = (Object ?? throw Unsupported(DiagnosticCodes.UnsupportedType, "strings are not supported: BPF programs have no string type.")).Literal((string)ins.Operand!);
                st.Add(Entry.Of(literal));
                return false;
            }
            case "dup":
                st.Add(st[^1]);
                return false;
            case "pop":
                Pop(st);
                return false;

            // ---- arithmetic
            case "add": return Arith(st, BinOp.Add);
            case "sub": return Arith(st, BinOp.Sub);
            case "mul": return Arith(st, BinOp.Mul);
            case "div": return Arith(st, BinOp.SDiv);
            case "div.un": return Arith(st, BinOp.UDiv);
            case "rem": return Arith(st, BinOp.SRem);
            case "rem.un": return Arith(st, BinOp.URem);
            case "and": return Arith(st, BinOp.And);
            case "or": return Arith(st, BinOp.Or);
            case "xor": return Arith(st, BinOp.Xor);
            case "shl": return Arith(st, BinOp.Shl);
            case "shr": return Arith(st, BinOp.SShr);
            case "shr.un": return Arith(st, BinOp.UShr);
            case "neg" or "not":
                var operand = PopValue(st);
                var unary = Emit(Op.Unary, operand.Shape, operand);
                unary.Sub = (int)(stem == "neg" ? UnOp.Neg : UnOp.Not);
                st.Add(Entry.Of(unary));
                return false;

            // ---- conversions
            case "conv.i1": return Narrow(st, ConvKind.SExt8);
            case "conv.i2": return Narrow(st, ConvKind.SExt16);
            case "conv.u1": return Narrow(st, ConvKind.ZExt8);
            case "conv.u2": return Narrow(st, ConvKind.ZExt16);
            case "conv.i4" or "conv.u4":
                var toInt = PopValue(st);
                st.Add(Entry.Of(toInt.Shape == IrShape.I32 ? toInt : Convert(ConvKind.ToI32, IrShape.I32, toInt)));
                return false;
            case "conv.i8" or "conv.i":
                var signed = PopValue(st);
                st.Add(Entry.Of(signed.Shape == IrShape.I32 ? Convert(ConvKind.SExt64, IrShape.I64, signed) : signed));
                return false;
            case "conv.u8" or "conv.u":
                var unsigned = PopValue(st);
                st.Add(Entry.Of(unsigned.Shape == IrShape.I32 ? Convert(ConvKind.ZExt64, IrShape.I64, unsigned) : unsigned));
                return false;

            // ---- comparisons
            case "ceq": return Compare(st, CmpOp.Eq);
            case "cgt": return Compare(st, CmpOp.Sgt);
            case "cgt.un": return Compare(st, CmpOp.Ugt);
            case "clt": return Compare(st, CmpOp.Slt);
            case "clt.un": return Compare(st, CmpOp.Ult);

            // ---- control flow
            case "br":
                Spill(f, st);
                EmitJump(f.Ir[il.Successors[0].Index]);
                return true;
            case "brtrue" or "brfalse":
                EmitBranch(f, il, st, PopValue(st), jumpIfTrue: stem == "brtrue");
                return true;
            case var name when BranchCompares.TryGetValue(name, out var cmp):
                var right = PopValue(st);
                var left = PopValue(st);
                EmitBranch(f, il, st, EmitCompare(cmp, left, right), jumpIfTrue: true);
                return true;
            case "switch":
                var selector = PopValue(st);
                Spill(f, st);
                var sw = Emit(Op.Switch, IrShape.Void, selector);
                foreach (var successor in il.Successors)
                {
                    sw.Targets.Add(f.Ir[successor.Index]);
                    AddEdge(_cur, f.Ir[successor.Index]);
                }

                return true;
            case "ret":
                EmitReturn(f, st);
                return true;

            // ---- calls
            case "call" or "callvirt":
                EmitCall(f, ins, st);
                return false;

            // ---- fields and memory
            case "ldfld" or "ldflda" or "stfld":
                FieldAccess(stem, (FieldRef)ins.Operand!, next, st);
                return false;
            case "ldsfld" or "ldsflda" or "stsfld":
                StaticFieldAccess(stem, (FieldRef)ins.Operand!, st);
                return false;
            case "ldind.i1": return LoadIndirect(st, MemType.S8, IrShape.I32);
            case "ldind.u1": return LoadIndirect(st, MemType.U8, IrShape.I32);
            case "ldind.i2": return LoadIndirect(st, MemType.S16, IrShape.I32);
            case "ldind.u2": return LoadIndirect(st, MemType.U16, IrShape.I32);
            case "ldind.i4": return LoadIndirect(st, MemType.S32, IrShape.I32);
            case "ldind.u4": return LoadIndirect(st, MemType.U32, IrShape.I32);
            case "ldind.i8" or "ldind.i": return LoadIndirect(st, MemType.U64, IrShape.I64);
            case "stind.i1": return StoreIndirect(st, MemType.U8);
            case "stind.i2": return StoreIndirect(st, MemType.U16);
            case "stind.i4": return StoreIndirect(st, MemType.U32);
            case "stind.i8" or "stind.i": return StoreIndirect(st, MemType.U64);
            case "initobj":
                var target = Pop(st);
                var zeroed = (TypeSig)ins.Operand!;
                if (target.Addr is { } wrapperVar)
                {
                    WriteVar(f, wrapperVar, _cur, Zero(_declared.GetValueOrDefault(wrapperVar), _cur));
                    return false;
                }

                var layout = TypeLayouts.Of(zeroed, out var why)
                    ?? throw Unsupported(DiagnosticCodes.UnsupportedType, why!);
                var clear = Emit(Op.MemZero, IrShape.Void, target.Value!);
                clear.Imm = layout.Size;
                return false;
            case "sizeof":
                var sized = TypeLayouts.Of((TypeSig)ins.Operand!, out var sizeWhy)
                    ?? throw Unsupported(DiagnosticCodes.UnsupportedType, sizeWhy!);
                st.Add(Entry.Of(Const(IrShape.I32, sized.Size)));
                return false;

            default:
                var (code, reason) = Rejected.TryGetValue(stem, out var rejected)
                    ? rejected
                    : (DiagnosticCodes.UnsupportedInstruction, $"the IL instruction '{ins.OpCode.Name}' is not supported");
                throw Unsupported(code, reason + ".");
        }
    }

    // ------------------------------------------------------------------ arguments and locals

    private static MemType? MemOf(TypeSig type, out IrShape shape)
    {
        shape = IrShape.I32;
        switch (type)
        {
            case ModifiedSig m:
                return MemOf(m.Unmodified, out shape);
            case ByRefSig or PointerSig:
                shape = IrShape.Ptr;
                return MemType.U64;
            case PrimitiveSig p:
                switch (p.Code)
                {
                    case System.Reflection.Metadata.PrimitiveTypeCode.Boolean or System.Reflection.Metadata.PrimitiveTypeCode.Byte:
                        return MemType.U8;
                    case System.Reflection.Metadata.PrimitiveTypeCode.SByte:
                        return MemType.S8;
                    case System.Reflection.Metadata.PrimitiveTypeCode.Char or System.Reflection.Metadata.PrimitiveTypeCode.UInt16:
                        return MemType.U16;
                    case System.Reflection.Metadata.PrimitiveTypeCode.Int16:
                        return MemType.S16;
                    case System.Reflection.Metadata.PrimitiveTypeCode.Int32:
                        return MemType.S32;
                    case System.Reflection.Metadata.PrimitiveTypeCode.UInt32:
                        return MemType.U32;
                    case System.Reflection.Metadata.PrimitiveTypeCode.Int64 or System.Reflection.Metadata.PrimitiveTypeCode.UInt64
                        or System.Reflection.Metadata.PrimitiveTypeCode.IntPtr or System.Reflection.Metadata.PrimitiveTypeCode.UIntPtr:
                        shape = IrShape.I64;
                        return MemType.U64;
                }

                return null;
            case NamedSig named when TypeLayouts.EnumUnderlying(named) is { } underlying:
                return MemOf(underlying, out shape);
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1" }:
                // A kernel pointer held in a structure: the address.
                shape = IrShape.Ptr;
                return MemType.U64;
            default:
                return null;
        }
    }

    private IrInst LoadSlot(IrSlot slot, TypeSig type)
    {
        var mem = MemOf(type, out var shape) ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}' cannot be read from memory here.");
        return Load(StackAddr(slot, 0), mem, shape, 0);
    }

    private void StoreSlot(IrSlot slot, TypeSig type, IrInst value)
    {
        var mem = MemOf(type, out _) ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}' cannot be written to memory here.");
        Store(StackAddr(slot, 0), value, mem, 0);
    }

    private static void RequireUsable(TypeClass cls, TypeSig type, string what)
    {
        if (cls.Kind == ClassKind.Unsupported)
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"{what} has type {cls.Reason}.");
        if (cls.Kind == ClassKind.Aggregate)
            throw Unsupported(DiagnosticCodes.StructCopy, $"{what} is a struct ('{type}'); structs can only be read in place, through their fields or the Packet cursor, not copied by value.");
    }

    private IrInst ReadArg(Frame f, int index)
    {
        var cls = f.ArgClass[index];
        RequireUsable(cls, ArgType(f, index), $"argument {index} of '{f.Method.Name}'");
        return f.ArgSlots[index] is { } slot
            ? LoadSlot(slot, ArgType(f, index))
            : ReadVar(new Var(f.Id, VarKind.Arg, index), _cur);
    }

    private void WriteArg(Frame f, int index, IrInst value)
    {
        var cls = f.ArgClass[index];
        RequireUsable(cls, ArgType(f, index), $"argument {index} of '{f.Method.Name}'");
        if (f.ArgSlots[index] is { } slot)
            StoreSlot(slot, ArgType(f, index), value);
        else
            WriteVar(f, new Var(f.Id, VarKind.Arg, index), _cur, value);
    }

    private Entry AddressOfArg(Frame f, int index)
    {
        var cls = f.ArgClass[index];
        RequireUsable(cls, ArgType(f, index), $"argument {index} of '{f.Method.Name}'");
        return f.ArgSlots[index] is { } slot
            ? Entry.Of(StackAddr(slot, 0))
            : Entry.AddressOf(new Var(f.Id, VarKind.Arg, index));
    }

    private IrInst ReadLocal(Frame f, int index)
    {
        RequireUsable(f.LocalClass[index], f.Body.Locals[index], $"local {index} of '{f.Method.Name}'");
        return f.LocalSlots[index] is { } slot
            ? LoadSlot(slot, f.Body.Locals[index])
            : ReadVar(new Var(f.Id, VarKind.Local, index), _cur);
    }

    private void WriteLocal(Frame f, int index, IrInst value)
    {
        RequireUsable(f.LocalClass[index], f.Body.Locals[index], $"local {index} of '{f.Method.Name}'");
        if (f.LocalSlots[index] is { } slot)
            StoreSlot(slot, f.Body.Locals[index], value);
        else
            WriteVar(f, new Var(f.Id, VarKind.Local, index), _cur, value);
    }

    private Entry AddressOfLocal(Frame f, int index)
    {
        var cls = f.LocalClass[index];
        if (cls.Kind == ClassKind.Unsupported)
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"local {index} of '{f.Method.Name}' has type {cls.Reason}.");
        return f.LocalSlots[index] is { } slot
            ? Entry.Of(StackAddr(slot, 0))
            : Entry.AddressOf(new Var(f.Id, VarKind.Local, index));
    }

    // ------------------------------------------------------------------ arithmetic

    private IrInst Convert(ConvKind kind, IrShape shape, IrInst value)
    {
        var inst = Emit(Op.Convert, shape, value);
        inst.Sub = (int)kind;
        return inst;
    }

    private bool Narrow(List<Entry> st, ConvKind kind)
    {
        st.Add(Entry.Of(Convert(kind, IrShape.I32, PopValue(st))));
        return false;
    }

    private static bool Is64(IrInst v) => v.Shape is IrShape.I64 or IrShape.Ptr;

    /// <summary>IL lets a 32-bit integer meet a native one; widen the narrow side.</summary>
    private (IrInst, IrInst) Unify(IrInst a, IrInst b)
    {
        if (a.Shape == IrShape.I32 && Is64(b))
            a = Convert(ConvKind.SExt64, IrShape.I64, a);
        else if (b.Shape == IrShape.I32 && Is64(a))
            b = Convert(ConvKind.SExt64, IrShape.I64, b);
        return (a, b);
    }

    private bool Arith(List<Entry> st, BinOp op)
    {
        var right = PopValue(st);
        var left = PopValue(st);
        IrShape shape;
        if (op is BinOp.Shl or BinOp.SShr or BinOp.UShr)
        {
            if (right.Shape != IrShape.I32)
                right = Convert(ConvKind.ToI32, IrShape.I32, right);
            shape = left.Shape;
        }
        else
        {
            (left, right) = Unify(left, right);
            shape = (left.Shape, right.Shape, op) switch
            {
                (IrShape.Ptr, IrShape.Ptr, BinOp.Sub) => IrShape.I64,
                (IrShape.Ptr, _, BinOp.Add or BinOp.Sub) => IrShape.Ptr,
                (_, IrShape.Ptr, BinOp.Add) => IrShape.Ptr,
                (IrShape.Ptr, _, _) or (_, IrShape.Ptr, _) => IrShape.I64,
                _ => left.Shape,
            };
        }

        var inst = Emit(Op.Binary, shape, left, right);
        inst.Sub = (int)op;
        st.Add(Entry.Of(inst));
        return false;
    }

    /// <summary>A map is a name the object file relocates, not a value in a register: nothing can be asked of it but what its methods do.</summary>
    private static UnsupportedException MapAsValue(IrInst map, IrInst? other)
    {
        var name = map.Aux is MapInfo info ? $"map '{info.Name}'" : "a map";
        return Unsupported(DiagnosticCodes.UnsupportedType, other is null or { Op: Op.Const, Imm: 0 }
            ? $"{name} is tested for null, and a map is always there in a program: remove the test (and a '?.' on the map). A lookup's result is what may be missing, which IsNull tests."
            : $"{name} is compared, and a map is not a value a program has: each is a field named where it is used. Compare what tells which one is meant instead.");
    }

    private IrInst EmitCompare(CmpOp op, IrInst left, IrInst right)
    {
        if (left.Shape == IrShape.Map)
            throw MapAsValue(left, right);
        if (right.Shape == IrShape.Map)
            throw MapAsValue(right, left);
        (left, right) = Unify(left, right);
        var inst = Emit(Op.Compare, IrShape.I32, left, right);
        inst.Sub = (int)op;
        return inst;
    }

    private bool Compare(List<Entry> st, CmpOp op)
    {
        var right = PopValue(st);
        var left = PopValue(st);
        st.Add(Entry.Of(EmitCompare(op, left, right)));
        return false;
    }

    // ------------------------------------------------------------------ branches and returns

    private void EmitBranch(Frame f, IlBlock il, List<Entry> st, IrInst condition, bool jumpIfTrue)
    {
        if (condition.Shape == IrShape.Map) // `if (map == null)` and `map?.Member` are a branch on the map itself
            throw MapAsValue(condition, null);
        Spill(f, st);
        var whenTrue = il.Successors[jumpIfTrue ? 0 : 1];
        var whenFalse = il.Successors[jumpIfTrue ? 1 : 0];

        var branch = Emit(Op.Branch, IrShape.Void, condition);
        AddBranchEdge(f, branch, whenTrue, true, whenTrue != whenFalse);
        AddBranchEdge(f, branch, whenFalse, false, whenTrue != whenFalse);
    }

    private void AddBranchEdge(Frame f, IrInst branch, IlBlock successor, bool truthy, bool hasFacts)
    {
        var from = branch.Block;
        var target = f.Ir[successor.Index];
        var facts = new List<EdgeFact>();
        if (hasFacts)
            CollectFacts(branch.Operands[0], truthy, facts);

        // A loop header is translated before its back edges exist, and what one edge into a join proves does
        // not hold for the others: the facts go in a block of their own on this edge, and the join's phi keeps
        // them where every edge has them.
        if (facts.Count > 0 && (f.Cfg.IsLoopHeader(successor)
            || successor.Predecessors.Count > 1 && facts.Any(fact => fact.Fact == Fact.NonNull)))
        {
            var edge = NewBlock();
            edge.Sealed = true;
            branch.Targets.Add(edge);
            AddEdge(from, edge);
            edge.EntryFacts.AddRange(facts);
            _cur = edge;
            ApplyFacts(f, edge);
            EmitJump(target);
            _cur = from;
        }
        else
        {
            branch.Targets.Add(target);
            AddEdge(from, target);
            if (successor.Predecessors.Count == 1) // what this edge proves does not hold on entry to a block with others
                target.EntryFacts.AddRange(facts);
        }
    }

    /// <summary>
    /// What a condition being true (or false) says about pointers: <c>p == null</c> true means
    /// p is null, false means non-null, and negations and <c>!= 0</c> tests are looked through.
    /// </summary>
    internal static void CollectFacts(IrInst condition, bool truthy, List<EdgeFact> into)
    {
        if (condition is { Op: Op.Compare, CmpOp: CmpOp.Eq or CmpOp.Ne } && condition.Operands[1] is { Op: Op.Const, Imm: 0 })
        {
            var inner = condition.Operands[0];
            CollectFacts(inner, condition.CmpOp == CmpOp.Ne ? truthy : !truthy, into);
            return;
        }

        if (condition.Shape == IrShape.Ptr)
            into.Add(new EdgeFact(condition, truthy ? Fact.NonNull : Fact.Null));
    }

    private void EmitReturn(Frame f, List<Entry> st)
    {
        var returnsValue = !f.Method.Signature.ReturnType.IsVoid();
        var value = returnsValue ? PopValue(st) : null;
        if (f.IsRoot)
        {
            var ret = Emit(Op.Return, IrShape.Void);
            if (value is not null)
                ret.Operands.Add(value);
            return;
        }

        if (value is not null)
            WriteVar(f, new Var(f.Id, VarKind.Ret, 0), _cur, value);
        EmitJump(f.ReturnBlock!);
    }

    // ------------------------------------------------------------------ memory

    private bool LoadIndirect(List<Entry> st, MemType type, IrShape shape)
    {
        var pointer = PopValue(st);
        st.Add(Entry.Of(Load(pointer, type, shape, 0)));
        return false;
    }

    private bool StoreIndirect(List<Entry> st, MemType type)
    {
        var value = PopValue(st);
        var pointer = PopValue(st);
        Store(pointer, value, type, 0);
        return false;
    }

    private (long Offset, TypeSig Type) FieldOffset(FieldRef field)
    {
        var layout = TypeLayouts.Of(field.DeclaringType, out var why)
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"cannot access field '{field.Name}': {why}.");
        return layout.Fields.TryGetValue(field.Name, out var found)
            ? (found.Offset, found.Type)
            : throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{field.DeclaringType}' has no instance field '{field.Name}'.");
    }

    private void FieldAccess(string stem, FieldRef field, Instruction? next, List<Entry> st)
    {
        var value = stem == "stfld" ? PopValue(st) : null;
        var receiver = Pop(st);
        if (receiver.Value is not { } pointer || pointer.Shape != IrShape.Ptr)
            throw Unsupported(DiagnosticCodes.StructCopy, $"field '{field.Name}' is accessed on a value, not through a reference; copying a struct by value is not supported.");

        var (offset, type) = FieldOffset(field);

        // A wrapper (a map value, a context, a Packet) is a variable of the compiler's and not memory, so a field cannot hold one, and its address is not where
        // one is: `holder.value.IsNull` would test the field's address. A kernel pointer and a socket are pointers, which memory holds.
        if (TypeClass.Classify(type).Kind == ClassKind.Wrapper && !TypeClass.IsSocket(type) && type is not GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1" })
            throw Unsupported(DiagnosticCodes.UnsupportedType,
                $"field '{field.Name}' is a {type}, which cannot be kept in a struct: keep it in a local variable, and give it to the functions that need it as a parameter.");

        // `outer.inner.x` loads the inner struct only to read a field of it: keep the address.
        if (stem == "ldfld" && next?.OpCode.Name == "ldfld" && TypeClass.Classify(type).Kind == ClassKind.Aggregate)
            stem = "ldflda";

        if (stem == "ldflda")
        {
            st.Add(Entry.Of(offset == 0 ? pointer : Offset(pointer, offset)));
            return;
        }

        var (mem, shape) = TypeClass.IsSocket(type) ? (MemType.U64, IrShape.Ptr)
            : MemOf(type, out var scalar) is { } plain ? (plain, scalar)
            : throw Unsupported(DiagnosticCodes.UnsupportedType, $"field '{field.Name}' has type '{type}', which cannot be read or written in place.");
        if (stem == "ldfld")
            st.Add(Entry.Of(Load(pointer, mem, shape, offset)));
        else
            Store(pointer, value!, mem, offset);
    }

    private IrInst Offset(IrInst pointer, long bytes)
    {
        var add = Emit(Op.Binary, IrShape.Ptr, pointer, Const(IrShape.I64, bytes));
        add.Sub = (int)BinOp.Add;
        return add;
    }


    private void StaticFieldAccess(string stem, FieldRef field, List<Entry> st)
    {
        if (Object is not { } obj || (!obj.Declares(field) && field.DeclaringType is not NamedSig { FullName: KernelSurface.UsdtRuntime }))
            throw Unsupported(DiagnosticCodes.StaticState, $"static field '{field.DeclaringType}.{field.Name}' is not part of this BPF object; only the object's own maps and globals can be used.");

        if (obj.FindMap(field) is { } map)
        {
            if (stem != "ldsfld")
                throw Unsupported(DiagnosticCodes.StaticState, $"map '{field.Name}' cannot be assigned or have its address taken.");
            var mapRef = Emit(Op.MapRef, IrShape.Map);
            mapRef.Aux = map;
            st.Add(Entry.Of(mapRef));
            return;
        }

        if (obj.FindKernelVariable(field) is { } variable)
        {
            if (stem != "ldsfld")
                throw Unsupported(DiagnosticCodes.StaticState, $"kernel variable '{field.Name}' cannot be assigned or have its address taken.");
            var symbol = Emit(Op.KsymAddr, IrShape.Ptr);
            symbol.Aux = variable;
            st.Add(Entry.Of(symbol));
            return;
        }

        var global = obj.FindGlobal(field)
            ?? throw Unsupported(DiagnosticCodes.StaticState, $"'{field.Name}' is not a map or global of '{obj.Name}'.");
        var mem = MemOf(global.Type!, out var shape)
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"global '{global.Name}' has type '{global.Type}', which BPF global data cannot hold.");
        var value = stem == "stsfld" ? PopValue(st) : null;
        var address = Emit(Op.GlobalAddr, IrShape.Ptr);
        address.Aux = global;
        if (global.InArena)
        {
            // An arena's variable is at an address in the arena's space, which a program casts to use.
            var arena = Emit(Op.MapRef, IrShape.Map);
            arena.Aux = obj.Maps.First(m => m.Kind == MapKind.Arena);
            address = Emit(Op.ArenaCast, IrShape.Ptr, arena, address);
        }

        switch (stem)
        {
            case "ldsflda":
                st.Add(Entry.Of(address));
                break;
            case "ldsfld":
                st.Add(Entry.Of(Load(address, mem, shape, 0)));
                break;
            default:
                Store(address, value!, mem, 0);
                break;
        }
    }
}
