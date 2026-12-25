using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Tests.Fuzz;

/// <summary>A random program: the function that is run, everything it calls (itself included), and the map it looks things up in.</summary>
internal sealed record FuzzProgram(IrFunction Root, IReadOnlyList<IrFunction> Functions, MapInfo Map);

/// <summary>
/// Random well-formed IR from a seed, for the backend: arithmetic of both widths, memory of every size at any alignment, atomics, branches, switches and
/// loops with values swapped around them (phis), more live values than there are registers, calls of other functions and helpers, map lookups and
/// packet checks. The same seed gives the same program. The programs terminate, and nothing they compute depends on an address.
/// </summary>
internal sealed class IrGenerator(int seed)
{
    internal const int MapEntries = 4, MapValueBytes = 16;

    /// <summary>The slot pointer variables point into, and how far into it an access through one may reach.</summary>
    private const int ArrayBytes = 64, PointerReach = 32;

    /// <summary>Helpers that take numbers and return one, by the number of their parameters; what they return is made up, the same on both sides.</summary>
    internal static readonly (string Name, IrShape[] Parameters)[] ScalarHelpers =
    [
        ("bpf_ktime_get_ns", []),
        ("bpf_get_prandom_u32", [IrShape.I64]),
        ("bpf_get_smp_processor_id", [IrShape.I64, IrShape.I32]),
        ("bpf_get_current_pid_tgid", [IrShape.I64, IrShape.I32, IrShape.I64]),
        ("bpf_get_current_uid_gid", [IrShape.I32, IrShape.I32, IrShape.I64, IrShape.I64]),
        ("bpf_jiffies64", [IrShape.I64, IrShape.I64, IrShape.I32, IrShape.I32, IrShape.I64]),
    ];

    /// <summary>A helper that fills the buffer it is given: <c>(buffer, size)</c>.</summary>
    internal const string FillHelper = "bpf_get_current_comm";

    private static readonly long[] Edges =
        [0, 1, 2, 3, 7, 8, 31, 32, 63, 64, 127, 128, 255, 256, 32767, 32768, 65535, 65536, int.MaxValue, int.MinValue, -1, -2, -128, -32768];

    private readonly Random _random = new(seed);
    private readonly List<IrFunction> _callees = [];
    private readonly MapInfo _map = new("table", MapKind.Array, new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32),
        new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt64), MapEntries);

    // The function being built.
    private IrFunction _fn = null!;
    private IrBlock? _block;
    private IrShape[] _shapes = [];
    private IrInst[] _env = [];
    private IrSlot _array = null!;
    private List<IrSlot> _slots = [];
    private readonly List<IrInst> _counters = [];
    private readonly List<IrInst> _mapPointers = [];
    private readonly Stack<(List<Edge> Breaks, List<Edge> Continues)> _loops = new();
    private int _budget, _depth, _nextId, _nextBlock;

    /// <summary>A way into a block that does not exist yet: a jump to add to <paramref name="From"/>, or a target of its terminator to fill in.</summary>
    private sealed record Edge(IrBlock From, int Target, IrInst[] Env);

    internal FuzzProgram Generate()
    {
        var callees = _random.Next(3);
        for (var i = 0; i < callees; i++)
        {
            var parameters = new List<IrShape>();
            var registers = 0;
            var wanted = _random.Next(6);
            while (registers < wanted)
            {
                var shape = Pick(IrShape.I32, IrShape.I32, IrShape.I64, IrShape.I64, IrShape.Ptr, IrShape.Packet);
                var needs = shape == IrShape.Packet ? 2 : 1;
                if (registers + needs > 5)
                    break;
                parameters.Add(shape);
                registers += needs;
            }

            _callees.Add(Function($"fuzz.f{i}", parameters, Chance(50) ? IrShape.I32 : IrShape.I64, root: false, budget: 5 + _random.Next(25)));
        }

        // The root takes the context first, which its packet cursor is made of.
        var rootParameters = new List<IrShape> { IrShape.Ptr };
        for (var i = _random.Next(4); i > 0; i--)
            rootParameters.Add(Chance(50) ? IrShape.I32 : IrShape.I64);
        var root = Function("fuzz", rootParameters, IrShape.I64, root: true, budget: 20 + _random.Next(90));
        return new FuzzProgram(root, [root, .. _callees], _map);
    }

    private IrFunction Function(string name, List<IrShape> parameters, IrShape result, bool root, int budget)
    {
        // Any method will do: the backend asks it only for its name, in a diagnostic.
        var method = IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, nameof(ControlFlow.Ternary));
        // A callback's first parameter can arrive in R2.
        var first = root && parameters.Count <= 4 && Chance(20) ? 1 : 0;
        _fn = new IrFunction(name, method) { FirstParameterRegister = first };
        _fn.ParamShapes.AddRange(parameters);
        _fn.ReturnShape = result;
        _nextId = _nextBlock = _depth = 0;
        _budget = budget;
        _counters.Clear();
        _mapPointers.Clear();
        _block = NewBlock();
        var entry = _block;

        _array = NewSlot(ArrayBytes);
        _slots = [_array];
        for (var i = _random.Next(3); i > 0; i--)
            _slots.Add(NewSlot(1 + _random.Next(40)));

        var values = parameters.Select((shape, i) => Emit(Op.Param, shape, imm: i)).ToList();

        // Variables: what the statements read and assign. More of them than there are registers, more often than not.
        var shapes = new List<IrShape>();
        var env = new List<IrInst>();
        void Declare(IrShape shape, IrInst value)
        {
            shapes.Add(shape);
            env.Add(value);
        }

        for (var i = 0; i < values.Count; i++)
        {
            if (!(root && i == 0))
                Declare(parameters[i], values[i]);
        }

        for (var i = 1 + _random.Next(6); i > 0; i--)
            Declare(IrShape.I32, Constant(IrShape.I32));
        for (var i = 1 + _random.Next(6); i > 0; i--)
            Declare(IrShape.I64, Constant(IrShape.I64));
        for (var i = _random.Next(3); i > 0; i--)
            Declare(IrShape.Ptr, SlotPointer());
        if (root)
        {
            for (var i = 1 + _random.Next(2); i > 0; i--)
                Declare(IrShape.Packet, Emit(Op.PacketOf, IrShape.Packet, sub: 4, operands: values[0]));
        }

        _shapes = [.. shapes];
        _env = [.. env];

        Statements();
        if (_block is not null)
            Return(all: true);

        _fn.Blocks = ReversePostorder(entry);
        for (var i = 0; i < _fn.Blocks.Count; i++)
            _fn.Blocks[i].Name = $"b{i}";
        return _fn;
    }

    private static List<IrBlock> ReversePostorder(IrBlock entry)
    {
        var seen = new HashSet<IrBlock>();
        var order = new List<IrBlock>();

        void Visit(IrBlock block)
        {
            if (!seen.Add(block))
                return;
            foreach (var next in block.Successors.Reverse())
                Visit(next);
            order.Add(block);
        }

        Visit(entry);
        order.Reverse();
        return order;
    }

    // ------------------------------------------------------------------ building

    private IrBlock NewBlock() => new(_nextBlock++) { Sealed = true };

    private IrSlot NewSlot(int size)
    {
        var slot = new IrSlot(_fn.Slots.Count, $"s{_fn.Slots.Count}", size, 8, null);
        _fn.Slots.Add(slot);
        return slot;
    }

    private IrInst Emit(Op op, IrShape shape, long imm = 0, int sub = 0, object? aux = null, params IrInst[] operands) =>
        Add(_block!, op, shape, imm, sub, aux, operands);

    private IrInst Add(IrBlock block, Op op, IrShape shape, long imm = 0, int sub = 0, object? aux = null, params IrInst[] operands)
    {
        var inst = new IrInst(op, shape) { Id = _nextId++, Block = block, Imm = imm, Sub = sub, Aux = aux };
        inst.Operands.AddRange(operands);
        block.Insts.Add(inst);
        return inst;
    }

    private IrInst Const(IrShape shape, long value) => Emit(Op.Const, shape, shape == IrShape.I32 ? (int)value : value);

    private IrInst Constant(IrShape shape) => Const(shape, _random.Next(4) switch
    {
        0 => Edges[_random.Next(Edges.Length)],
        1 => _random.Next(-16, 64),
        2 => _random.NextInt64(long.MinValue, long.MaxValue),
        _ => _random.Next(int.MinValue, int.MaxValue),
    });

    private bool Chance(int percent) => _random.Next(100) < percent;

    private T Pick<T>(params T[] choices) => choices[_random.Next(choices.Length)];

    private IrInst? Variable(IrShape shape)
    {
        var of = Enumerable.Range(0, _shapes.Length).Where(i => _shapes[i] == shape).ToList();
        return of.Count == 0 ? null : _env[of[_random.Next(of.Count)]];
    }

    /// <summary>An existing value of the shape, or a constant.</summary>
    private IrInst Value(IrShape shape)
    {
        if (shape == IrShape.I32 && _counters.Count > 0 && Chance(15))
            return _counters[_random.Next(_counters.Count)];
        return Chance(80) && Variable(shape) is { } variable ? variable : Constant(shape);
    }

    private void Assign(IrShape shape, IrInst value)
    {
        var of = Enumerable.Range(0, _shapes.Length).Where(i => _shapes[i] == shape).ToList();
        if (of.Count > 0)
            _env[of[_random.Next(of.Count)]] = value;
    }

    private IrInst SlotPointer() => Emit(Op.StackAddr, IrShape.Ptr, imm: 8 * _random.Next((ArrayBytes - PointerReach) / 8 + 1), aux: _array);

    // ------------------------------------------------------------------ expressions

    private IrInst Expression(IrShape shape)
    {
        if (shape == IrShape.I32)
        {
            switch (_random.Next(9))
            {
                case 0:
                    return Emit(Op.Convert, IrShape.I32, sub: (int)Pick(ConvKind.SExt8, ConvKind.SExt16, ConvKind.ZExt8, ConvKind.ZExt16), operands: Value(IrShape.I32));
                case 1:
                    return Emit(Op.Convert, IrShape.I32, sub: (int)ConvKind.ToI32, operands: Value(IrShape.I64));
                case 2:
                    return Compare();
                case 3:
                    return Emit(Op.Unary, IrShape.I32, sub: (int)Pick(UnOp.Neg, UnOp.Not), operands: Value(IrShape.I32));
                case 4:
                    return Emit(Op.Bswap, IrShape.I32, imm: Pick(16, 32), operands: Value(IrShape.I32));
                case 5:
                    return Load(Pick(MemType.U8, MemType.S8, MemType.U16, MemType.S16, MemType.U32, MemType.S32));
                default:
                    return Binary(IrShape.I32);
            }
        }

        return _random.Next(7) switch
        {
            0 => Emit(Op.Convert, IrShape.I64, sub: (int)Pick(ConvKind.SExt64, ConvKind.ZExt64), operands: Value(IrShape.I32)),
            1 => Emit(Op.Unary, IrShape.I64, sub: (int)Pick(UnOp.Neg, UnOp.Not), operands: Value(IrShape.I64)),
            2 => Emit(Op.Bswap, IrShape.I64, imm: 64, operands: Value(IrShape.I64)),
            3 => Load(MemType.U64),
            _ => Binary(IrShape.I64),
        };
    }

    private IrInst Binary(IrShape shape)
    {
        // Signed division has a form only by a constant power of two.
        if (Chance(6))
        {
            var dividend = Value(shape);
            var divisor = Const(shape, 1L << _random.Next(shape == IrShape.I32 ? 31 : 63));
            return Emit(Op.Binary, shape, sub: (int)BinOp.SDiv, operands: [dividend, divisor]);
        }

        var op = Pick(BinOp.Add, BinOp.Sub, BinOp.Mul, BinOp.UDiv, BinOp.URem, BinOp.And, BinOp.Or, BinOp.Xor, BinOp.Shl, BinOp.SShr, BinOp.UShr);
        var left = Value(shape);
        // C# shifts a long by an int.
        var right = Value(op is BinOp.Shl or BinOp.SShr or BinOp.UShr && Chance(50) ? IrShape.I32 : shape);
        // A division by a constant zero is one the verifier refuses, which C# refuses to compile first.
        if (op is BinOp.UDiv or BinOp.URem && right is { Op: Op.Const, Imm: 0 })
            right = Const(right.Shape, 1 + _random.Next(100));
        return Emit(Op.Binary, shape, sub: (int)op, operands: [left, right]);
    }

    private IrInst Compare()
    {
        var shape = Chance(50) ? IrShape.I32 : IrShape.I64;
        var op = Pick(CmpOp.Eq, CmpOp.Ne, CmpOp.Slt, CmpOp.Sle, CmpOp.Sgt, CmpOp.Sge, CmpOp.Ult, CmpOp.Ule, CmpOp.Ugt, CmpOp.Uge);
        var left = Value(shape);
        var right = Value(shape);
        return Emit(Op.Compare, IrShape.I32, sub: (int)op, operands: [left, right]);
    }

    // ------------------------------------------------------------------ memory

    /// <summary>
    /// The address of <paramref name="size"/> bytes of the stack or of a map value: a pointer and the offset the instruction adds. Any alignment, which the
    /// backend has to split on the stack, unless <paramref name="aligned"/> (an atomic).
    /// </summary>
    private (IrInst Pointer, long Offset) Address(int size, bool aligned = false)
    {
        int Within(int bytes)
        {
            var at = _random.Next(bytes - size + 1);
            return aligned || Chance(60) ? at / size * size : at;
        }

        IrInst pointer;
        int offset;
        if (_mapPointers.Count > 0 && Chance(35))
        {
            pointer = _mapPointers[_random.Next(_mapPointers.Count)];
            offset = Within(MapValueBytes);
        }
        else if (Chance(30) && Variable(IrShape.Ptr) is { } variable)
        {
            pointer = variable;
            offset = Within(PointerReach);
        }
        else
        {
            var fits = _slots.Where(s => s.Size >= size).ToList();
            var slot = fits[_random.Next(fits.Count)];
            var at = Within(slot.Size);
            var inAddress = _random.Next(at + 1);
            // The offset in the address stays aligned where the whole access has to be.
            if (aligned)
                inAddress = inAddress / size * size;
            pointer = Emit(Op.StackAddr, IrShape.Ptr, imm: inAddress, aux: slot);
            return (pointer, at - inAddress);
        }

        // Part of the offset added to the pointer, which the backend folds back in.
        if (offset > 0 && Chance(25))
        {
            var step = aligned ? offset : _random.Next(1, offset + 1);
            pointer = Emit(Op.Binary, IrShape.Ptr, sub: (int)BinOp.Add, operands: [pointer, Const(IrShape.I64, step)]);
            offset -= step;
        }

        return (pointer, offset);
    }

    private static int SizeOf(MemType type) => type switch
    {
        MemType.U8 or MemType.S8 => 1,
        MemType.U16 or MemType.S16 => 2,
        MemType.U32 or MemType.S32 => 4,
        _ => 8,
    };

    private IrInst Load(MemType type)
    {
        var (pointer, offset) = Address(SizeOf(type));
        return Emit(Op.Load, type == MemType.U64 ? IrShape.I64 : IrShape.I32, imm: offset, sub: (int)type, operands: pointer);
    }

    private void Store(IrInst pointer, long offset, MemType type)
    {
        var value = Value(type == MemType.U64 ? IrShape.I64 : IrShape.I32);
        Emit(Op.Store, IrShape.Void, imm: offset, sub: (int)type, operands: [pointer, value]);
    }

    private void Atomic()
    {
        var type = Chance(50) ? MemType.U32 : MemType.U64;
        var shape = type == MemType.U64 ? IrShape.I64 : IrShape.I32;
        var (pointer, offset) = Address(SizeOf(type), aligned: true);
        // The operation takes no offset of its own.
        if (offset != 0)
            pointer = Emit(Op.Binary, IrShape.Ptr, sub: (int)BinOp.Add, operands: [pointer, Const(IrShape.I64, offset)]);
        var fetch = Chance(50);
        var atomic = Emit(Op.AtomicAdd, fetch ? shape : IrShape.Void, imm: fetch ? 1 : 0, sub: (int)type, operands: [pointer, Value(shape)]);
        if (fetch)
            Assign(shape, atomic);
    }

    private void Zero()
    {
        var slot = _slots[_random.Next(_slots.Count)];
        var at = _random.Next(slot.Size);
        var pointer = Emit(Op.StackAddr, IrShape.Ptr, imm: at, aux: slot);
        Emit(Op.MemZero, IrShape.Void, imm: 1 + _random.Next(slot.Size - at), operands: pointer);
    }

    // ------------------------------------------------------------------ statements

    private void Statements()
    {
        for (var count = 1 + _random.Next(8); count > 0 && _block is not null && _budget > 0; count--)
        {
            _budget--;
            Statement();
        }

        // At the top level, everything that is left of the budget.
        while (_depth == 0 && _block is not null && _budget > 0)
        {
            _budget--;
            Statement();
        }
    }

    private void Statement()
    {
        var shape = Chance(50) ? IrShape.I32 : IrShape.I64;
        switch (_random.Next(100))
        {
            case < 34:
                Assign(shape, Expression(shape));
                break;
            case < 38: // a variable takes another's value: with a loop, this is what makes phis swap
                Assign(shape, Value(shape));
                break;
            case < 41:
                if (Chance(50))
                    Assign(IrShape.Ptr, SlotPointer());
                else if (Variable(IrShape.Ptr) is { } pointer)
                    Assign(IrShape.Ptr, pointer);
                break;
            case < 49:
                var type = Pick(MemType.U8, MemType.U16, MemType.U32, MemType.U64);
                var (address, offset) = Address(SizeOf(type));
                Store(address, offset, type);
                break;
            case < 53:
                Atomic();
                break;
            case < 56:
                Zero();
                break;
            case < 65:
                If();
                break;
            case < 68:
                Switch();
                break;
            case < 73:
                Loop();
                break;
            case < 79:
                Call();
                break;
            case < 84:
                Helper();
                break;
            case < 89:
                MapLookup();
                break;
            case < 97:
                Packet();
                break;
            case < 98:
                if (_depth > 0)
                    Return(all: false);
                break;
            default:
                if (_loops.Count > 0)
                    BreakOrContinue();
                break;
        }
    }

    private void Return(bool all)
    {
        // Folded so that a value in the wrong place shows in the result.
        var result = Const(IrShape.I64, _random.Next());
        void Fold(IrInst value)
        {
            if (value.Shape == IrShape.I32)
                value = Emit(Op.Convert, IrShape.I64, sub: (int)ConvKind.ZExt64, operands: value);
            var mixed = Emit(Op.Binary, IrShape.I64, sub: (int)BinOp.Mul, operands: [result, Const(IrShape.I64, 1000003)]);
            result = Emit(Op.Binary, IrShape.I64, sub: (int)BinOp.Xor, operands: [mixed, value]);
        }

        for (var i = 0; i < _shapes.Length; i++)
        {
            if ((all || Chance(50)) && _shapes[i] is IrShape.I32 or IrShape.I64)
                Fold(_env[i]);
            if (all && _shapes[i] == IrShape.Ptr)
                Fold(Emit(Op.Load, IrShape.I64, sub: (int)MemType.U64, operands: _env[i]));
        }

        foreach (var slot in _slots.Where(_ => all))
        {
            var pointer = Emit(Op.StackAddr, IrShape.Ptr, aux: slot);
            for (var at = 0; at < slot.Size;)
            {
                var type = slot.Size - at >= 8 ? MemType.U64 : MemType.U8;
                Fold(Emit(Op.Load, type == MemType.U64 ? IrShape.I64 : IrShape.I32, imm: at, sub: (int)type, operands: pointer));
                at += SizeOf(type);
            }
        }

        if (_fn.ReturnShape == IrShape.I32)
            result = Emit(Op.Convert, IrShape.I32, sub: (int)ConvKind.ToI32, operands: result);
        Emit(Op.Return, IrShape.Void, operands: result);
        _block = null;
    }

    // ------------------------------------------------------------------ control flow

    private IrInst Branch(IrInst condition)
    {
        var branch = Emit(Op.Branch, IrShape.Void, operands: condition);
        branch.Targets.Add(null!);
        branch.Targets.Add(null!);
        return branch;
    }

    /// <summary>A new block entered from <paramref name="from"/> alone, as target <paramref name="target"/> of its terminator.</summary>
    private void Enter(IrBlock from, int target)
    {
        _block = NewBlock();
        from.Terminator!.Targets[target] = _block;
        _block.Preds.Add(from);
    }

    private Edge FallThrough() => new(_block!, -1, [.. _env]);

    /// <summary>The block the edges meet in, with a phi for every variable they disagree on. No edges, no block: the path has ended.</summary>
    private void Join(List<Edge> edges)
    {
        if (edges.Count == 0)
        {
            _block = null;
            return;
        }

        var join = NewBlock();
        foreach (var edge in edges)
        {
            if (edge.Target < 0)
                Add(edge.From, Op.Jump, IrShape.Void).Targets.Add(join);
            else
                edge.From.Terminator!.Targets[edge.Target] = join;
            join.Preds.Add(edge.From);
        }

        _block = join;
        _env = Enumerable.Range(0, _shapes.Length).Select(i => edges.All(e => e.Env[i] == edges[0].Env[i])
            ? edges[0].Env[i]
            : Emit(Op.Phi, _shapes[i], operands: edges.Select(e => e.Env[i]).ToArray())).ToArray();
    }

    /// <summary>A condition: a comparison only the branch reads (which the backend fuses into the jump), or a value.</summary>
    private IrInst Condition() => Chance(70) ? Compare() : Value(Chance(70) ? IrShape.I32 : IrShape.I64);

    /// <summary><c>if (condition) { body } else { ... }</c>, with <paramref name="then"/> at the start of the body.</summary>
    private void If(IrInst condition, Action? then = null)
    {
        Branch(condition);
        var from = _block!;
        var before = _env;
        var edges = new List<Edge>();
        _depth++;

        _env = [.. before];
        Enter(from, 0);
        // A pointer that `then` checked is good only under the check: in the body, not in the other branch or after the join.
        var mapPointers = _mapPointers.Count;
        then?.Invoke();
        if (_depth <= 3)
            Statements();
        if (_block is not null)
            edges.Add(FallThrough());
        _mapPointers.RemoveRange(mapPointers, _mapPointers.Count - mapPointers);

        _env = [.. before];
        if (Chance(50))
        {
            Enter(from, 1);
            if (_depth <= 3)
                Statements();
            if (_block is not null)
                edges.Add(FallThrough());
        }
        else
        {
            edges.Add(new Edge(from, 1, [.. before])); // straight to the join: an edge with phi copies of its own
        }

        _depth--;
        Join(edges);
    }

    private void If()
    {
        if (_depth < 3)
            If(Condition());
    }

    private void Switch()
    {
        if (_depth >= 3)
            return;
        var masked = Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.And, operands: [Value(IrShape.I32), Const(IrShape.I32, 7)]);
        var sw = Emit(Op.Switch, IrShape.Void, operands: masked);
        var targets = 3 + _random.Next(3);
        for (var i = 0; i < targets; i++)
            sw.Targets.Add(null!);

        var from = _block!;
        var before = _env;
        var edges = new List<Edge>();
        var shared = new List<IrBlock>();
        _depth++;
        for (var i = 0; i < targets; i++)
        {
            if (shared.Count > 0 && Chance(20)) // two cases with one body
            {
                var block = shared[_random.Next(shared.Count)];
                sw.Targets[i] = block;
                block.Preds.Add(from);
            }
            else if (Chance(25))
            {
                edges.Add(new Edge(from, i, [.. before]));
            }
            else
            {
                _env = [.. before];
                Enter(from, i);
                shared.Add(_block!);
                Statements();
                if (_block is not null)
                    edges.Add(FallThrough());
            }
        }

        _depth--;
        Join(edges);
    }

    private void Loop()
    {
        if (_depth >= 3 || _loops.Count >= 2)
            return;

        var times = 1 + _random.Next(4);
        var zero = Const(IrShape.I32, 0);
        var before = _block!;
        var header = NewBlock();
        Emit(Op.Jump, IrShape.Void).Targets.Add(header);
        header.Preds.Add(before);

        _block = header;
        var counter = Emit(Op.Phi, IrShape.I32, operands: zero);
        var phis = _env.Select((value, i) => Emit(Op.Phi, _shapes[i], operands: value)).ToArray();
        _env = [.. phis];

        // Continues come back through the latch; the loop is left by its condition and by breaks.
        var continues = new List<Edge>();
        var exits = new List<Edge>();
        _loops.Push((exits, continues));
        _counters.Add(counter);
        _depth++;

        var testFirst = Chance(50);
        if (testFirst)
        {
            var again = Emit(Op.Compare, IrShape.I32, sub: (int)CmpOp.Slt, operands: [counter, Const(IrShape.I32, times)]);
            Branch(again);
            exits.Add(new Edge(header, 1, [.. _env]));
            Enter(header, 0);
        }

        Statements();
        if (_block is not null)
            continues.Add(FallThrough());

        _depth--;
        _counters.Remove(counter);
        _loops.Pop();

        Join(continues);
        if (_block is not null)
        {
            var latch = _block;
            var next = Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.Add, operands: [counter, Const(IrShape.I32, 1)]);
            if (testFirst)
            {
                Emit(Op.Jump, IrShape.Void).Targets.Add(header);
            }
            else
            {
                // A conditional jump back: an edge with phi copies that has to be split.
                var again = Emit(Op.Compare, IrShape.I32, sub: (int)CmpOp.Slt, operands: [next, Const(IrShape.I32, times)]);
                Branch(again).Targets[0] = header;
                exits.Add(new Edge(latch, 1, [.. _env]));
            }

            header.Preds.Add(latch);
            counter.Operands.Add(next);
            for (var i = 0; i < phis.Length; i++)
                phis[i].Operands.Add(_env[i]);
        }

        Join(exits);
    }

    private void BreakOrContinue()
    {
        var (breaks, continues) = _loops.Peek();
        var leave = Chance(50);
        Branch(Compare());
        var from = _block!;
        (leave ? breaks : continues).Add(new Edge(from, 0, [.. _env]));
        Enter(from, 1);
    }

    // ------------------------------------------------------------------ calls, maps and the packet

    private void Call()
    {
        if (_callees.Count == 0) // a function calls the ones made before it, so nothing recurses
            return;

        var callee = _callees[_random.Next(_callees.Count)];
        var arguments = callee.ParamShapes.Select(shape => shape switch
        {
            IrShape.Ptr => Chance(50) && Variable(IrShape.Ptr) is { } pointer ? pointer : SlotPointer(),
            IrShape.Packet => Variable(IrShape.Packet),
            _ => Value(shape),
        }).ToList();
        if (arguments.Any(a => a is null))
            return;

        var call = Emit(Op.Call, callee.ReturnShape, aux: callee, operands: [.. arguments!]);
        Assign(callee.ReturnShape, call);
    }

    private void Helper()
    {
        if (Chance(30))
        {
            var fits = _slots.Where(s => s.Size >= 8).ToList();
            var slot = fits[_random.Next(fits.Count)];
            var size = 1 + _random.Next(slot.Size);
            var buffer = Emit(Op.StackAddr, IrShape.Ptr, imm: _random.Next(slot.Size - size + 1), aux: slot);
            var filled = Emit(Op.CallHelper, IrShape.I64, aux: FillHelper, operands: [buffer, Const(IrShape.I32, size)]);
            Assign(IrShape.I64, filled);
            return;
        }

        var (name, parameters) = ScalarHelpers[_random.Next(ScalarHelpers.Length)];
        var arguments = parameters.Select(Value).ToArray();
        var shape = Chance(50) ? IrShape.I32 : IrShape.I64;
        Assign(shape, Emit(Op.CallHelper, shape, aux: name, operands: arguments));
    }

    private void MapLookup()
    {
        if (_depth >= 3)
            return;
        IrInst key = Chance(40)
            ? Const(IrShape.I32, _random.Next(MapEntries + 2))
            : Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.And, operands: [Value(IrShape.I32), Const(IrShape.I32, 7)]);
        var map = Emit(Op.MapRef, IrShape.Map, aux: _map);
        var found = Emit(Op.MapLookup, IrShape.Ptr, aux: _map, operands: [map, key]);
        var present = Emit(Op.Compare, IrShape.I32, sub: (int)CmpOp.Ne, operands: [found, Const(IrShape.Ptr, 0)]);
        If(present, then: () =>
        {
            var value = Emit(Op.Refine, IrShape.Ptr, operands: found);
            _mapPointers.Add(value);
            Assign(IrShape.I64, Emit(Op.Load, IrShape.I64, sub: (int)MemType.U64, operands: value));
        });
    }

    private void Packet()
    {
        if (Variable(IrShape.Packet) is not { } cursor || _depth >= 3)
            return;

        var size = 1 + _random.Next(16);
        IrInst Offset() => _random.Next(6) switch
        {
            0 => Const(IrShape.I32, Pick(-1, -size, 65535, 65536 - size, 70000, int.MaxValue)),
            1 => Value(IrShape.I32), // anything at all
            2 or 3 => Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.And, operands: [Value(IrShape.I32), Const(IrShape.I32, 63)]),
            _ => Const(IrShape.I32, _random.Next(64)),
        };

        switch (_random.Next(4))
        {
            case 0: // Has, as a branch or as a value
                var has = Emit(Op.PacketHas, IrShape.I32, imm: size, operands: [cursor, Offset()]);
                if (Chance(60))
                    If(has);
                else
                    Assign(IrShape.I32, has);
                break;

            case 1: // TryRead into the stack, at any alignment
                var fits = _slots.Where(s => s.Size >= size).ToList();
                if (fits.Count == 0)
                    return;
                var slot = fits[_random.Next(fits.Count)];
                var at = Offset();
                var destination = Emit(Op.StackAddr, IrShape.Ptr, imm: _random.Next(slot.Size - size + 1), aux: slot);
                var read = Emit(Op.PacketTryRead, IrShape.I32, imm: size, operands: [cursor, at, destination]);
                if (Chance(60))
                    If(read);
                else
                    Assign(IrShape.I32, read);
                break;

            case 2: // a RefAt at a constant offset under the check of those bytes
                var constant = _random.Next(48);
                var check = Emit(Op.PacketHas, IrShape.I32, imm: size, operands: [cursor, Const(IrShape.I32, constant)]);
                If(check, then: () => Through(Emit(Op.PacketRefAt, IrShape.Ptr, operands: [cursor, Const(IrShape.I32, constant)]), size));
                break;

            default: // a RefAt at a variable offset, which uses the pointer its check compared
                var variable = Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.And, operands: [Value(IrShape.I32), Const(IrShape.I32, 63)]);
                var covered = Emit(Op.PacketHas, IrShape.I32, imm: size, operands: [cursor, variable]);
                var delta = _random.Next(size);
                If(covered, then: () =>
                {
                    var index = Emit(Op.Binary, IrShape.I32, sub: (int)BinOp.Add, operands: [variable, Const(IrShape.I32, delta)]);
                    Through(Emit(Op.PacketRefAt, IrShape.Ptr, aux: new PacketCover(covered, delta), operands: [cursor, index]), size - delta);
                });
                break;
        }
    }

    /// <summary>Reads and writes of the <paramref name="bytes"/> at a checked packet pointer.</summary>
    private void Through(IrInst pointer, int bytes)
    {
        for (var i = 1 + _random.Next(3); i > 0; i--)
        {
            var type = Pick(Enum.GetValues<MemType>().Where(t => SizeOf(t) <= bytes).ToArray());
            var offset = _random.Next(bytes - SizeOf(type) + 1);
            if (Chance(70))
            {
                var shape = type == MemType.U64 ? IrShape.I64 : IrShape.I32;
                Assign(shape, Emit(Op.Load, shape, imm: offset, sub: (int)type, operands: pointer));
            }
            else
            {
                Store(pointer, offset, type);
            }
        }
    }
}
