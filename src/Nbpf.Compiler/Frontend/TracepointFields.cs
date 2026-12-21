using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>How a member of a generated tracepoint context reads the record.</summary>
internal enum TracepointMemberKind
{
    /// <summary>A number or a pointer.</summary>
    Field,

    /// <summary>An array: one element by its index, or a copy of it into a buffer.</summary>
    Array,

    /// <summary>A copy of data of variable length (<c>__data_loc</c>) into a buffer.</summary>
    Data,

    /// <summary>The length of such data.</summary>
    DataLength,
}

/// <summary>What the attributes of a member of a generated tracepoint context say: where in the record it is, and what it is in the kernel's structure.</summary>
internal sealed record TracepointMember(
    TracepointMemberKind Kind, string Event, string? Struct, string? Member, int Offset, int Size = 4, int Length = 0, string? Enum = null, string? Pointee = null,
    bool Text = false, bool Relative = false);

/// <summary>Reads the attributes of the context types <c>eng/gen-tracepoints.cs</c> generates.</summary>
internal static class TracepointFields
{
    private const string EventAttribute = "Nbpf.Kernel.TracepointEventAttribute", FieldAttribute = "Nbpf.Kernel.TracepointFieldAttribute",
        ArrayAttribute = "Nbpf.Kernel.TracepointArrayAttribute", DataAttribute = "Nbpf.Kernel.TracepointDataAttribute";

    /// <summary>The tracepoint a type is the context of, or null for any other type.</summary>
    internal static (string Group, string Name)? EventOf(TypeSig type)
    {
        if (type is not NamedSig { Definition: { } definition })
            return null;
        var attribute = definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == EventAttribute);
        return attribute is null ? null : ((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!);
    }

    internal static TracepointMember? Find(MethodRef method)
    {
        if (method.Definition is not { } definition || definition.Handle.Kind != HandleKind.MethodDefinition
            || definition.Assembly.GetMethod((MethodDefinitionHandle)definition.Handle) is not { } callee)
            return null;

        var attribute = callee.CustomAttributes.FirstOrDefault(a => a.TypeName is FieldAttribute or ArrayAttribute or DataAttribute);
        if (attribute is null || callee.DeclaringType.CustomAttributes.FirstOrDefault(a => a.TypeName == EventAttribute) is not { } owner)
            return null;

        var name = $"{owner.FixedArguments[0].Value}/{owner.FixedArguments[1].Value}";
        var structure = owner.NamedArguments.FirstOrDefault(n => n.Name == "Struct").Value as string;
        object? Named(string key) => attribute.NamedArguments.FirstOrDefault(n => n.Name == key).Value;
        int Fixed(int i) => (int)attribute.FixedArguments[i].Value!;
        var member = structure is null ? null : Named("Member") as string;

        return attribute.TypeName switch
        {
            FieldAttribute => new TracepointMember(TracepointMemberKind.Field, name, structure, member, Fixed(0), Fixed(1), Enum: Named("Enum") as string, Pointee: Named("Pointee") as string),
            ArrayAttribute => new TracepointMember(TracepointMemberKind.Array, name, structure, member, Fixed(0), Fixed(2), Fixed(1)),
            _ => new TracepointMember(
                callee.Name.StartsWith("get_", StringComparison.Ordinal) ? TracepointMemberKind.DataLength : TracepointMemberKind.Data,
                name, structure, member, Fixed(0), Text: Named("Text") is true, Relative: Named("Relative") is true),
        };
    }
}

internal sealed partial class FunctionBuilder
{
    /// <summary>
    /// A read of a tracepoint's record. An aligned number or pointer is a load from the context, which is what the verifier allows; an element of an array, an
    /// unaligned field and data of variable length are probe reads. Where the record's kernel structure has the member, the offset is a CO-RE relocation.
    /// </summary>
    private Entry EmitTracepointRead(MethodRef method, Entry[] args, TracepointMember field)
    {
        var context = ValueOf(args[0]);
        switch (field.Kind)
        {
            case TracepointMemberKind.Field:
                return Entry.Of(TracepointField(method.Signature.ReturnType, context, field));

            case TracepointMemberKind.Array when args.Length == 2 && method.GenericArguments.Length == 0:
                return Entry.Of(TracepointElement(method.Signature.ReturnType, context, PopLike(args[1]), field));

            case TracepointMemberKind.Array:
            {
                var buffer = PopLike(args[1]);
                var size = Math.Min(SizeOfGeneric(method), field.Length * field.Size);
                var source = TracepointAddress(context, field, ArrayRead(field, field.Size, false));
                var copy = Emit(Op.CallHelper, IrShape.I64, buffer, Const(IrShape.I32, size), source);
                copy.Aux = "bpf_probe_read_kernel";
                return Entry.Of(copy);
            }

            case TracepointMemberKind.DataLength:
                return Entry.Of(Shift(DataWord(context, field), 16));

            default:
                return Entry.Of(TracepointData(method, context, PopLike(args[1]), field));
        }
    }

    private IrInst TracepointField(TypeSig type, IrInst context, TracepointMember field)
    {
        MemType mem;
        IrShape shape;
        KernelFieldKind kind;
        // A pointer to a structure is a KPtr<T>, which is read as a pointer; any other pointer is a ulong, and in the kernel's structure still a pointer.
        if (MemOf(type, out shape) is { } number)
        {
            mem = number;
            kind = field.Pointee is not null ? KernelFieldKind.Pointer : field.Enum is not null ? KernelFieldKind.Enum : KernelFieldKind.Scalar;
        }
        else if (field.Pointee is not null)
        {
            (mem, shape, kind) = (MemType.U64, IrShape.Ptr, KernelFieldKind.Pointer);
        }
        else
        {
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"the tracepoint field {field.Event}.{field.Member} has type '{type}', which cannot be read yet.");
        }

        var size = SizeOf(mem);
        var read = new KernelFieldRead(
            new KernelFieldInfo(field.Struct ?? field.Event, field.Member ?? "field", field.Offset, kind, field.Pointee ?? field.Enum), size, mem is MemType.S8 or MemType.S16 or MemType.S32);
        if (field.Offset % size == 0)
        {
            var load = Load(context, mem, shape, field.Offset);
            load.Aux = field.Member is null ? null : read;
            return load;
        }

        // The verifier takes aligned loads of the context only.
        var probe = Emit(Op.KernelLoad, shape, TracepointAddress(context, field, read));
        probe.Sub = (int)mem;
        probe.Aux = read;
        return probe;
    }

    private IrInst TracepointElement(TypeSig type, IrInst context, IrInst index, TracepointMember field)
    {
        var mem = MemOf(type, out var shape)
            ?? throw Unsupported(DiagnosticCodes.UnsupportedType, $"the tracepoint array {field.Event}.{field.Member} has elements of type '{type}', which cannot be read.");
        var read = ArrayRead(field, SizeOf(mem), mem is MemType.S8 or MemType.S16 or MemType.S32);
        var element = Emit(Op.KernelLoad, shape, ElementAddress(TracepointAddress(context, field, read), index, field.Size, field.Length));
        element.Sub = (int)mem;
        element.Aux = read;
        return element;
    }

    private static KernelFieldRead ArrayRead(TracepointMember field, int size, bool signed) => new(
        new KernelFieldInfo(field.Struct ?? field.Event, field.Member ?? "field", field.Offset, KernelFieldKind.Array, null, field.Length, field.Size, KernelFieldKind.Scalar), size, signed);

    /// <summary>The address of a field in the record: relocated where the field is a member of the kernel's structure.</summary>
    private IrInst TracepointAddress(IrInst context, TracepointMember field, KernelFieldRead read)
    {
        if (field.Member is null)
        {
            var fixedAt = Emit(Op.Binary, IrShape.Ptr, context, Const(IrShape.I64, field.Offset));
            fixedAt.Sub = (int)BinOp.Add;
            return fixedAt;
        }

        var address = Emit(Op.KernelFieldAddr, IrShape.Ptr, context);
        address.Imm = field.Offset;
        address.Aux = read;
        return address;
    }

    /// <summary>The 32-bit word that says where data of variable length is (its low half) and how long it is (its high half).</summary>
    private IrInst DataWord(IrInst context, TracepointMember field)
    {
        var load = Load(context, MemType.U32, IrShape.I32, field.Offset);
        load.Aux = field.Member is null ? null : new KernelFieldRead(new KernelFieldInfo(field.Struct!, field.Member, field.Offset), 4, false);
        return load;
    }

    private IrInst Shift(IrInst value, int by)
    {
        var shifted = Emit(Op.Binary, IrShape.I32, value, Const(IrShape.I32, by));
        shifted.Sub = (int)BinOp.UShr;
        return shifted;
    }

    /// <summary>
    /// A copy of data of variable length into a buffer: a string up to its NUL (what <c>bpf_probe_read_kernel_str</c> answers, the bytes copied or a negative error),
    /// anything else up to its length or the buffer's size, whichever is less (0 or a negative error).
    /// </summary>
    private IrInst TracepointData(MethodRef method, IrInst context, IrInst buffer, TracepointMember field)
    {
        var word = DataWord(context, field);
        var mask = Emit(Op.Binary, IrShape.I32, word, Const(IrShape.I32, 0xFFFF));
        mask.Sub = (int)BinOp.And;
        var from = Emit(Op.Binary, IrShape.Ptr, context, Convert(ConvKind.ZExt64, IrShape.I64, mask));
        from.Sub = (int)BinOp.Add;
        if (field.Relative)
        {
            from = Emit(Op.Binary, IrShape.Ptr, from, Const(IrShape.I64, field.Offset + 4));
            from.Sub = (int)BinOp.Add;
        }

        var room = SizeOfGeneric(method);
        IrInst size;
        if (field.Text)
        {
            size = Const(IrShape.I32, room);
        }
        else
        {
            var length = Shift(word, 16);
            var fits = EmitCompare(CmpOp.Ult, length, Const(IrShape.I32, room));
            var shorter = NewBlock();
            var longer = NewBlock();
            var done = NewBlock();
            var branch = Emit(Op.Branch, IrShape.Void, fits);
            branch.Targets.Add(shorter);
            branch.Targets.Add(longer);
            AddEdge(_cur, shorter);
            AddEdge(_cur, longer);
            shorter.Sealed = longer.Sealed = true;

            _cur = shorter;
            EmitJump(done);
            _cur = longer;
            var whole = Const(IrShape.I32, room);
            EmitJump(done);

            done.Sealed = true;
            _cur = done;
            size = new IrInst(Op.Phi, IrShape.I32) { Id = _nextInst++, Block = done, Loc = _loc };
            size.Operands.Add(length);
            size.Operands.Add(whole);
            done.Insts.Add(size);
        }

        var copy = Emit(Op.CallHelper, IrShape.I64, buffer, size, from);
        copy.Aux = field.Text ? "bpf_probe_read_kernel_str" : "bpf_probe_read_kernel";
        return copy;
    }
}
