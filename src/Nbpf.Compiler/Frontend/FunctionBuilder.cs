using System.Reflection.Emit;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

internal enum VarKind
{
    Local,
    Arg,
    Stack,
    Ret,
}

/// <summary>A variable of the SSA construction: a local, an argument, an evaluation-stack position, or an inlined call's result.</summary>
internal readonly record struct Var(int Frame, VarKind Kind, int Index);

/// <summary>An evaluation-stack entry: a value, or the address of a variable (see <see cref="ClassKind.Wrapper"/>).</summary>
internal readonly record struct Entry(IrInst? Value, Var? Addr)
{
    internal static Entry Of(IrInst value) => new(value, null);

    internal static Entry AddressOf(Var variable) => new(null, variable);
}

/// <summary>Aborts compiling one function; the message becomes a diagnostic at the current C# line.</summary>
internal sealed class UnsupportedException(string code, string message) : Exception(message)
{
    internal string Code { get; } = code;
}

/// <summary>One method's IL being translated: either the function itself or a call inlined into it.</summary>
internal sealed class Frame
{
    internal required int Id { get; init; }
    internal required ClrMethod Method { get; init; }
    internal required MethodBodyIL Body { get; init; }
    internal required IlCfg Cfg { get; init; }
    internal required TypeClass[] ArgClass { get; init; }
    internal required TypeClass[] LocalClass { get; init; }
    internal required HashSet<int> AddressTakenArgs { get; init; }
    internal required HashSet<int> AddressTakenLocals { get; init; }
    internal SourceLocation? OuterLoc { get; init; }
    internal IrBlock? ReturnBlock { get; init; }
    internal IrBlock[] Ir { get; set; } = [];
    internal int[] Unfilled { get; set; } = [];
    internal IrSlot?[] ArgSlots { get; set; } = [];
    internal IrSlot?[] LocalSlots { get; set; } = [];

    /// <summary>Locals and arguments written so far; the candidates for null-check refinement.</summary>
    internal HashSet<Var> Written { get; } = [];

    internal bool IsRoot => ReturnBlock is null;
}

/// <summary>
/// Builds one <see cref="IrFunction"/>. SSA construction follows Braun et al., "Simple and
/// Efficient Construction of SSA Form" (2013): values are looked up on demand, with phis
/// placed only where paths actually disagree. Locals, arguments and the evaluation stack
/// are all variables, so a value left on the stack across a branch needs no special case.
/// </summary>
internal sealed partial class FunctionBuilder
{
    private const int MaxInlineDepth = 16;

    private readonly IlToIr _owner;
    private readonly IrFunction _fn;
    private readonly List<IrBlock> _blocks = [];
    private readonly Dictionary<(Var, IrBlock), IrInst> _def = [];
    private readonly Dictionary<IrBlock, List<(Var Var, IrInst Phi)>> _incomplete = [];
    private readonly Dictionary<IrInst, IrInst> _forward = [];
    private readonly Dictionary<Var, IrShape> _declared = [];
    private readonly List<ClrMethod> _inlining = [];
    private readonly List<(IrInst Map, SourceLocation? Location)> _mapUses = [];
    private int _nextBlock;
    private int _nextInst;
    private int _nextFrame;
    private IrBlock _cur = null!;
    private SourceLocation? _loc;

    internal FunctionBuilder(IlToIr owner, IrFunction fn)
    {
        _owner = owner;
        _fn = fn;
    }

    private BpfObjectModel? Object => _owner.Object;

    /// <summary>Translates the method. False when it was rejected; the reasons are in the diagnostics.</summary>
    internal bool Build()
    {
        try
        {
            var frame = NewFrame(_fn.Method, null, null);
            _inlining.Add(_fn.Method);

            var returnClass = TypeClass.Classify(_fn.Method.Signature.ReturnType);
            // An interface member may give back a pointer (a queueing discipline's dequeue, its packet).
            var givesPointer = _fn.Program is { Kind: ProgramKind.StructOps } && _fn.Method.Signature.ReturnType is GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1" };
            if (returnClass.Kind is ClassKind.Aggregate or ClassKind.Unsupported or ClassKind.Map || (returnClass.Kind == ClassKind.Wrapper && !givesPointer))
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{_fn.Method.Name}' returns {Describe(returnClass, _fn.Method.Signature.ReturnType)}, which a BPF program cannot return.");
            _fn.ReturnShape = returnClass.Shape;

            var prologue = NewBlock();
            prologue.Sealed = true;
            _cur = prologue;
            _loc = Location(frame.Body, 0);
            var args = new List<IrInst>();
            var onPrototype = _fn.Program is { } program && ProgramParameters.HasPrototype(program.Kind);
            var onNetfilter = _fn.Program is { Kind: ProgramKind.Netfilter };
            for (var i = 0; !onPrototype && !onNetfilter && i < frame.ArgClass.Length; i++)
            {
                var cls = frame.ArgClass[i];
                if (cls.Kind is not (ClassKind.Scalar or ClassKind.Wrapper))
                    throw Unsupported(DiagnosticCodes.UnsupportedType, $"parameter {i} of '{_fn.Method.Name}' is {Describe(cls, ArgType(frame, i))}, which a BPF program cannot take.");

                var param = Emit(Op.Param, cls.Shape);
                param.Imm = i + _fn.FirstParameterRegister;
                _fn.ParamShapes.Add(cls.Shape);
                // What calls the function an freplace program replaces need not leave the high bits of a narrow argument clear.
                args.Add(_fn.Program is { Kind: ProgramKind.Freplace } ? NarrowArgument(param, ArgType(frame, i))
                    : _fn.NodeOffset != 0 && cls.Shape == IrShape.Ptr ? Offset(param, _fn.NodeOffset, BinOp.Sub) : param);
            }

            if (onPrototype)
                args = EmitKernelFunctionParameters(frame);
            if (onNetfilter)
                args = EmitNetfilterParameters(frame);

            // Reading the parameters may have left the builder in a later block than the one it began in.
            EmitFrame(frame, _cur, args);
            Finish();
            CheckMapsAreStatic();
            return true;
        }
        catch (UnsupportedException e)
        {
            _owner.Diagnostics.Error(e.Code, e.Message, _loc);
            return false;
        }
    }

    /// <summary>
    /// A map is one map's address, put in the instruction by the loader: every call has to name one, or take the map a map of maps holds
    /// (a pointer the program looked up, which the verifier types as that map). A phi of maps that is left over (one that is only compared,
    /// say) has no register to be in either.
    /// </summary>
    private void CheckMapsAreStatic()
    {
        var bad = _mapUses.Where(u => Canon(u.Map).Op is not (Op.MapRef or Op.InnerMap)).Select(u => u.Location)
            .Concat(_fn.Instructions.Where(i => i is { Op: Op.Phi, Shape: IrShape.Map }).Select(i => i.Loc))
            .ToList();
        if (bad.Count == 0)
            return;

        _loc = bad[0];
        throw Unsupported(DiagnosticCodes.UnsupportedType,
            "which map this is is not known at compile time (it is chosen by a condition, or is null); name the map's static field at the call: branch on the condition and call each map in its own branch.");
    }

    // ------------------------------------------------------------------ frames

    private Frame NewFrame(ClrMethod method, Frame? caller, IrBlock? returnBlock)
    {
        var body = method.Body!;
        if (body.Regions.Length > 0)
        {
            _loc = Location(body, body.Regions[0].TryOffset) ?? Location(body, 0);
            throw Unsupported(DiagnosticCodes.ExceptionHandling, $"'{method.Name}' uses exception handling (try/catch/finally, using, lock, foreach over a disposable), which BPF has no equivalent for.");
        }

        var signature = method.Signature;
        var argCount = signature.Parameters.Length + (signature.HasThis ? 1 : 0);
        var argClass = new TypeClass[argCount];
        for (var i = 0; i < argCount; i++)
        {
            argClass[i] = signature.HasThis && i == 0
                ? TypeClass.Scalar(IrShape.Ptr)
                : TypeClass.Classify(signature.Parameters[i - (signature.HasThis ? 1 : 0)]);
        }

        var addressArgs = new HashSet<int>();
        var addressLocals = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            var name = instruction.OpCode.Name!;
            if (name.StartsWith("ldloca", StringComparison.Ordinal))
                addressLocals.Add((int)instruction.Operand!);
            else if (name.StartsWith("ldarga", StringComparison.Ordinal))
                addressArgs.Add((int)instruction.Operand!);
        }

        return new Frame
        {
            Id = _nextFrame++,
            Method = method,
            Body = body,
            Cfg = IlCfg.Build(method),
            ArgClass = argClass,
            LocalClass = body.Locals.Select(TypeClass.Classify).ToArray(),
            AddressTakenArgs = addressArgs,
            AddressTakenLocals = addressLocals,
            OuterLoc = caller is null ? null : (caller.OuterLoc ?? _loc),
            ReturnBlock = returnBlock,
        };
    }

    private static TypeSig ArgType(Frame f, int index) =>
        f.Method.Signature.HasThis && index == 0
            ? new ByRefSig(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Void)) // this: a reference to the declaring struct
            : f.Method.Signature.Parameters[index - (f.Method.Signature.HasThis ? 1 : 0)];

    /// <summary>
    /// Translates all of a frame's blocks. <paramref name="prologue"/> is already wired to
    /// whatever precedes the frame; the frame's own blocks follow it.
    /// </summary>
    private void EmitFrame(Frame f, IrBlock prologue, IReadOnlyList<IrInst> args)
    {
        // Blocks and how many predecessors each is still waiting for, so it can be sealed.
        var irBlocks = new IrBlock[f.Cfg.Blocks.Count];
        f.Unfilled = new int[f.Cfg.Blocks.Count];
        foreach (var block in f.Cfg.ReversePostorder)
        {
            irBlocks[block.Index] = NewBlock();
            f.Unfilled[block.Index] = block.Predecessors.Count(f.Cfg.IsReachable) + (block.Index == 0 ? 1 : 0);
        }

        f.Ir = irBlocks;
        EmitFrameBody(f, prologue, args);
    }

    private void EmitFrameBody(Frame f, IrBlock prologue, IReadOnlyList<IrInst> args)
    {
        _cur = prologue;
        _loc = f.OuterLoc ?? Location(f.Body, 0);

        // Declared shapes, so a phi knows what it is before its operands are in.
        for (var i = 0; i < f.ArgClass.Length; i++)
            _declared[new Var(f.Id, VarKind.Arg, i)] = f.ArgClass[i].Shape;
        for (var i = 0; i < f.LocalClass.Length; i++)
            _declared[new Var(f.Id, VarKind.Local, i)] = f.LocalClass[i].Shape;
        var returnClass = TypeClass.Classify(f.Method.Signature.ReturnType);
        _declared[new Var(f.Id, VarKind.Ret, 0)] = returnClass.Shape;

        // Arguments: SSA variables, or stack slots when the address is taken.
        f.ArgSlots = new IrSlot?[f.ArgClass.Length];
        for (var i = 0; i < f.ArgClass.Length; i++)
        {
            var cls = f.ArgClass[i];
            if (cls.Kind is not (ClassKind.Scalar or ClassKind.Wrapper))
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{f.Method.Name}' takes {Describe(cls, ArgType(f, i))} by value, which is not supported.");

            if (cls.Kind == ClassKind.Scalar && f.AddressTakenArgs.Contains(i))
            {
                var slot = NewSlot($"{f.Method.Name}.{f.Method.ParameterNames[Math.Max(0, i - (f.Method.Signature.HasThis ? 1 : 0))]}", 8, 8, false, null);
                f.ArgSlots[i] = slot;
                var address = StackAddr(slot, 0);
                Store(address, args[i], MemType.U64, 0);
            }
            else
            {
                WriteVar(f, new Var(f.Id, VarKind.Arg, i), prologue, args[i]);
            }
        }

        // Locals that live in memory.
        f.LocalSlots = new IrSlot?[f.LocalClass.Length];
        for (var i = 0; i < f.LocalClass.Length; i++)
        {
            var cls = f.LocalClass[i];
            var name = $"{f.Method.Name}.V_{i}";
            if (cls.Kind == ClassKind.Aggregate)
            {
                f.LocalSlots[i] = NewSlot(name, cls.Layout!.Size, cls.Layout.Align, f.Body.InitLocals, f.Body.Locals[i]);
            }
            else if (cls.Kind == ClassKind.Scalar && f.AddressTakenLocals.Contains(i))
            {
                var layout = TypeLayouts.Of(f.Body.Locals[i], out _);
                f.LocalSlots[i] = NewSlot(name, layout?.Size ?? 8, layout?.Align ?? 8, f.Body.InitLocals, f.Body.Locals[i]);
            }
        }

        EmitJump(f.Ir[0]);
        Filled(f, 0);

        foreach (var block in f.Cfg.ReversePostorder)
            TranslateBlock(f, block);
    }

    private IrSlot NewSlot(string name, int size, int align, bool zeroInit, TypeSig? type)
    {
        var slot = new IrSlot(_fn.Slots.Count, name, size, align, zeroInit, type);
        _fn.Slots.Add(slot);
        return slot;
    }

    private void Filled(Frame f, int ilIndex)
    {
        // One fewer predecessor to wait for; the last one seals the block.
        if (--f.Unfilled[ilIndex] == 0 && !f.Ir[ilIndex].Sealed)
            Seal(f.Ir[ilIndex]);
    }

    // ------------------------------------------------------------------ blocks and edges

    private IrBlock NewBlock()
    {
        var block = new IrBlock(_nextBlock++);
        _blocks.Add(block);
        return block;
    }

    private void AddEdge(IrBlock from, IrBlock to) => to.Preds.Add(from);

    private IrInst Emit(Op op, IrShape shape, params IrInst[] operands)
    {
        var inst = new IrInst(op, shape);
        inst.Operands.AddRange(operands);
        return Append(_cur, inst);
    }

    private IrInst Append(IrBlock block, IrInst inst)
    {
        inst.Id = _nextInst++;
        inst.Block = block;
        inst.Loc = _loc;
        block.Insts.Add(inst);
        return inst;
    }

    private IrInst EmitJump(IrBlock target)
    {
        var jump = Emit(Op.Jump, IrShape.Void);
        jump.Targets.Add(target);
        AddEdge(_cur, target);
        return jump;
    }

    private IrInst Const(IrShape shape, long value)
    {
        var inst = Emit(Op.Const, shape);
        inst.Imm = value;
        return inst;
    }

    private IrInst StackAddr(IrSlot slot, long offset)
    {
        var inst = Emit(Op.StackAddr, IrShape.Ptr);
        inst.Aux = slot;
        inst.Imm = offset;
        return inst;
    }

    private IrInst Load(IrInst pointer, MemType type, IrShape shape, long offset)
    {
        var inst = Emit(Op.Load, shape, pointer);
        inst.Sub = (int)type;
        inst.Imm = offset;
        return inst;
    }

    private IrInst Store(IrInst pointer, IrInst value, MemType type, long offset)
    {
        var inst = Emit(Op.Store, IrShape.Void, pointer, value);
        inst.Sub = (int)type;
        inst.Imm = offset;
        return inst;
    }

    private SourceLocation? Location(MethodBodyIL body, int offset) =>
        body.SourceAt(offset) is { } point ? new SourceLocation(point.Document, point.StartLine, point.StartColumn) : null;

    private static UnsupportedException Unsupported(string code, string message) => new(code, message);

    private static string Describe(TypeClass cls, TypeSig type) => cls.Reason is { } reason ? reason : $"'{type}'";

    // ------------------------------------------------------------------ SSA construction (Braun et al.)

    private void WriteVar(Frame f, Var variable, IrBlock block, IrInst value)
    {
        _def[(variable, block)] = value;
        if (variable.Kind is VarKind.Local or VarKind.Arg)
            f.Written.Add(variable);
    }

    private IrInst ReadVar(Var variable, IrBlock block) =>
        _def.TryGetValue((variable, block), out var value) ? Canon(value) : ReadVarRecursive(variable, block);

    private IrInst ReadVarRecursive(Var variable, IrBlock block)
    {
        IrInst value;
        if (!block.Sealed)
        {
            var phi = NewPhi(variable, block);
            if (!_incomplete.TryGetValue(block, out var list))
                _incomplete[block] = list = [];
            list.Add((variable, phi));
            value = phi;
        }
        else if (block.Preds.Count == 1)
        {
            value = ReadVar(variable, block.Preds[0]);
        }
        else if (block.Preds.Count == 0)
        {
            value = Undefined(variable, block);
        }
        else
        {
            var phi = NewPhi(variable, block);
            _def[(variable, block)] = phi;
            value = AddPhiOperands(variable, phi);
        }

        _def[(variable, block)] = value;
        return value;
    }

    private IrInst NewPhi(Var variable, IrBlock block)
    {
        var phi = new IrInst(Op.Phi, _declared.TryGetValue(variable, out var shape) ? shape : IrShape.Void)
        {
            Id = _nextInst++,
            Block = block,
            Loc = _loc,
        };
        var at = 0;
        while (at < block.Insts.Count && block.Insts[at].Op == Op.Phi)
            at++;
        block.Insts.Insert(at, phi);
        return phi;
    }

    private IrInst AddPhiOperands(Var variable, IrInst phi)
    {
        foreach (var pred in phi.Block.Preds)
            phi.Operands.Add(ReadVar(variable, pred));
        if (phi.Shape == IrShape.Void)
            phi.Shape = phi.Operands.Select(o => o.Shape).FirstOrDefault(s => s != IrShape.Void);
        return TryRemoveTrivialPhi(phi);
    }

    /// <summary>A phi whose operands are all one other value (or itself) is that value.</summary>
    private IrInst TryRemoveTrivialPhi(IrInst phi)
    {
        IrInst? same = null;
        foreach (var operand in phi.Operands)
        {
            if (operand == same || operand == phi)
                continue;
            if (same is not null)
                return phi;
            same = operand;
        }

        same ??= Zero(phi.Shape, phi.Block);
        var users = ReplaceUses(phi, same);
        phi.Block.Insts.Remove(phi);
        foreach (var user in users)
        {
            if (user.Op == Op.Phi && user != phi && user.Block.Insts.Contains(user))
                TryRemoveTrivialPhi(user);
        }

        return Canon(same);
    }

    private List<IrInst> ReplaceUses(IrInst old, IrInst replacement)
    {
        _forward[old] = replacement;
        var users = new List<IrInst>();
        foreach (var block in _blocks)
        {
            foreach (var inst in block.Insts)
            {
                var used = false;
                for (var i = 0; i < inst.Operands.Count; i++)
                {
                    if (inst.Operands[i] == old)
                    {
                        inst.Operands[i] = replacement;
                        used = true;
                    }
                }

                if (used)
                    users.Add(inst);
            }

            for (var i = 0; i < block.EntryFacts.Count; i++)
            {
                if (block.EntryFacts[i].Value == old)
                    block.EntryFacts[i] = block.EntryFacts[i] with { Value = replacement };
            }
        }

        foreach (var key in _def.Where(p => p.Value == old).Select(p => p.Key).ToList())
            _def[key] = replacement;
        foreach (var list in _incomplete.Values)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Phi == old)
                    list.RemoveAt(i);
            }
        }

        return users;
    }

    private IrInst Canon(IrInst value)
    {
        while (_forward.TryGetValue(value, out var next))
            value = next;
        return value;
    }

    /// <summary>A variable read before any write: zero, as <c>.locals init</c> says, for values that can be zero.</summary>
    private IrInst Undefined(Var variable, IrBlock block) => Zero(_declared.GetValueOrDefault(variable), block);

    private IrInst Zero(IrShape shape, IrBlock block)
    {
        var inst = new IrInst(shape is IrShape.Packet or IrShape.Map or IrShape.Void ? Op.Undef : Op.Const, shape == IrShape.Void ? IrShape.I32 : shape);
        var at = block.Terminator is null ? block.Insts.Count : block.Insts.Count - 1;
        var saved = _loc;
        inst.Id = _nextInst++;
        inst.Block = block;
        inst.Loc = saved;
        block.Insts.Insert(at, inst);
        return inst;
    }

    private void Seal(IrBlock block)
    {
        if (_incomplete.Remove(block, out var pending))
        {
            foreach (var (variable, phi) in pending)
                AddPhiOperands(variable, phi);
        }

        block.Sealed = true;
    }

    // ------------------------------------------------------------------ finishing

    /// <summary>
    /// Drops blocks nothing reaches, joins blocks that only ever run one after the other
    /// (inlining leaves a chain of them), orders what is left in reverse postorder, and
    /// numbers everything densely. No value changes: this only tidies the graph.
    /// </summary>
    private void Finish()
    {
        var blocks = ReachableInOrder(_blocks[0]);

        // A block only an unreachable block led to would leave phis with operands from nowhere.
        var live = new HashSet<IrBlock>(blocks);
        foreach (var block in blocks)
        {
            for (var i = block.Preds.Count - 1; i >= 0; i--)
            {
                if (live.Contains(block.Preds[i]))
                    continue;
                block.Preds.RemoveAt(i);
                foreach (var phi in block.Insts.TakeWhile(x => x.Op == Op.Phi))
                    phi.Operands.RemoveAt(i);
            }
        }

        foreach (var phi in blocks.SelectMany(b => b.Insts.TakeWhile(x => x.Op == Op.Phi)).ToList())
        {
            if (phi.Block.Insts.Contains(phi))
                TryRemoveTrivialPhi(phi);
        }

        // "jmp C" where C has no other way in: C is the rest of this block.
        var merged = true;
        while (merged)
        {
            merged = false;
            foreach (var block in blocks)
            {
                if (!live.Contains(block) || block.Terminator is not { Op: Op.Jump } jump)
                    continue;

                var next = jump.Targets[0];
                if (next == block || next == blocks[0] || next.Preds.Count != 1 || next.Insts.Any(i => i.Op == Op.Phi))
                    continue;

                block.Insts.RemoveAt(block.Insts.Count - 1);
                foreach (var inst in next.Insts)
                {
                    inst.Block = block;
                    block.Insts.Add(inst);
                }

                foreach (var successor in next.Terminator!.Targets)
                {
                    for (var i = 0; i < successor.Preds.Count; i++)
                    {
                        if (successor.Preds[i] == next)
                            successor.Preds[i] = block;
                    }
                }

                live.Remove(next);
                merged = true;
            }
        }

        var ordered = ReachableInOrder(_blocks[0]);
        _blocks.Clear();
        _blocks.AddRange(ordered);
        _fn.Blocks = ordered;
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].Name = "b" + i;

        var id = 0;
        foreach (var inst in _fn.Instructions)
            inst.Id = id++;
    }

    /// <summary>The blocks reachable from <paramref name="entry"/>, in reverse postorder.</summary>
    private static List<IrBlock> ReachableInOrder(IrBlock entry)
    {
        var reachable = new HashSet<IrBlock> { entry };
        var postorder = new List<IrBlock>();
        var stack = new Stack<(IrBlock Block, int Next)>();
        stack.Push((entry, 0));
        while (stack.Count > 0)
        {
            var (block, next) = stack.Pop();
            var successors = block.Terminator?.Targets ?? [];
            if (next < successors.Count)
            {
                stack.Push((block, next + 1));
                if (reachable.Add(successors[next]))
                    stack.Push((successors[next], 0));
            }
            else
            {
                postorder.Add(block);
            }
        }

        postorder.Reverse();
        return postorder;
    }
}
