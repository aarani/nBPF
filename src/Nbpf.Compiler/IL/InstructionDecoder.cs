using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace Nbpf.Compiler.IL;

/// <summary>Decodes a method body's IL bytes into <see cref="Instruction"/>s with their tokens resolved.</summary>
internal static class InstructionDecoder
{
    internal static List<Instruction> Decode(LoadedAssembly assembly, MethodBodyBlock body)
    {
        var signatures = assembly.Signatures;
        var metadata = assembly.Metadata;
        var reader = body.GetILReader();
        var instructions = new List<Instruction>();

        while (reader.RemainingBytes > 0)
        {
            var offset = reader.Offset;
            var first = reader.ReadByte();
            byte second = 0;
            if (first == 0xFE)
            {
                if (reader.RemainingBytes == 0)
                    throw new BadImageFormatException($"IL_{offset:X4}: the 0xFE opcode prefix ends the method.");
                second = reader.ReadByte();
            }

            if (!OpCodeTable.TryGet(first, second, out var op))
                throw new BadImageFormatException($"IL_{offset:X4}: unknown opcode 0x{first:X2}{(first == 0xFE ? second.ToString("X2") : "")}.");

            object? operand = null;
            var token = 0;
            try
            {
                switch (op.OperandType)
                {
                    case OperandType.InlineNone:
                        break;
                    case OperandType.ShortInlineBrTarget:
                        var shortRel = reader.ReadSByte();
                        operand = reader.Offset + shortRel;
                        break;
                    case OperandType.InlineBrTarget:
                        var rel = reader.ReadInt32();
                        operand = reader.Offset + rel;
                        break;
                    case OperandType.InlineSwitch:
                        var count = reader.ReadInt32();
                        if (count < 0 || count > reader.RemainingBytes / 4)
                            throw new BadImageFormatException("switch table longer than the method.");
                        var relatives = new int[count];
                        for (var i = 0; i < count; i++)
                            relatives[i] = reader.ReadInt32();
                        var origin = reader.Offset;
                        operand = relatives.Select(r => origin + r).ToArray();
                        break;
                    case OperandType.ShortInlineI:
                        operand = op == OpCodes.Unaligned ? reader.ReadByte() : (int)reader.ReadSByte();
                        break;
                    case OperandType.InlineI:
                        operand = reader.ReadInt32();
                        break;
                    case OperandType.InlineI8:
                        operand = reader.ReadInt64();
                        break;
                    case OperandType.ShortInlineR:
                        operand = reader.ReadSingle();
                        break;
                    case OperandType.InlineR:
                        operand = reader.ReadDouble();
                        break;
                    case OperandType.ShortInlineVar:
                        operand = (int)reader.ReadByte();
                        break;
                    case OperandType.InlineVar:
                        operand = (int)reader.ReadUInt16();
                        break;
                    case OperandType.InlineString:
                        token = reader.ReadInt32();
                        operand = metadata.GetUserString(MetadataTokens.UserStringHandle(token & 0x00FFFFFF));
                        break;
                    case OperandType.InlineField:
                        token = reader.ReadInt32();
                        operand = signatures.ResolveField(MetadataTokens.EntityHandle(token));
                        break;
                    case OperandType.InlineMethod:
                        token = reader.ReadInt32();
                        operand = signatures.ResolveMethod(MetadataTokens.EntityHandle(token));
                        break;
                    case OperandType.InlineType:
                        token = reader.ReadInt32();
                        operand = signatures.ResolveType(MetadataTokens.EntityHandle(token));
                        break;
                    case OperandType.InlineTok:
                        token = reader.ReadInt32();
                        var handle = MetadataTokens.EntityHandle(token);
                        operand = handle.Kind switch
                        {
                            HandleKind.FieldDefinition => signatures.ResolveField(handle),
                            HandleKind.MethodDefinition or HandleKind.MethodSpecification => signatures.ResolveMethod(handle),
                            HandleKind.MemberReference => IsFieldReference(metadata, handle)
                                ? signatures.ResolveField(handle)
                                : signatures.ResolveMethod(handle),
                            _ => signatures.ResolveType(handle),
                        };
                        break;
                    case OperandType.InlineSig:
                        token = reader.ReadInt32();
                        operand = signatures.ResolveStandaloneSignature(
                            (StandaloneSignatureHandle)MetadataTokens.EntityHandle(token));
                        break;
                    default:
                        throw new BadImageFormatException($"operand type {op.OperandType} is not valid in a method body.");
                }
            }
            catch (BadImageFormatException e) when (!e.Message.StartsWith("IL_", StringComparison.Ordinal))
            {
                throw new BadImageFormatException($"IL_{offset:X4}: {op.Name}: {e.Message}", e);
            }

            instructions.Add(new Instruction(offset, reader.Offset - offset, op, operand, token));
        }

        CheckBranchTargets(instructions);
        return instructions;
    }

    private static bool IsFieldReference(MetadataReader metadata, EntityHandle handle) =>
        metadata.GetMemberReference((MemberReferenceHandle)handle).GetKind() == MemberReferenceKind.Field;

    private static void CheckBranchTargets(List<Instruction> instructions)
    {
        var starts = instructions.Select(i => i.Offset).ToHashSet();
        foreach (var instruction in instructions)
        {
            foreach (var target in instruction.BranchTargets)
            {
                if (!starts.Contains(target))
                    throw new BadImageFormatException(
                        $"IL_{instruction.Offset:X4}: {instruction.OpCode.Name} jumps to IL_{target:X4}, which is not an instruction.");
            }
        }
    }
}
