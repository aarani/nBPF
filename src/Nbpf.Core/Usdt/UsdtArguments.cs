using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Nbpf.Btf;

namespace Nbpf.Core;

/// <summary>How a USDT argument is got at when the probe is hit (<c>enum __bpf_usdt_arg_type</c>).</summary>
internal enum UsdtArgumentKind : byte
{
    /// <summary>A constant.</summary>
    Constant = 0,

    /// <summary>In a register.</summary>
    Register = 1,

    /// <summary>In user memory, at a register plus an offset.</summary>
    Dereference = 2,

    /// <summary>In user memory, at a register plus a second register, scaled, plus an offset.</summary>
    Indexed = 3,
}

/// <summary>One argument of a USDT probe site.</summary>
/// <param name="Kind">How it is got at.</param>
/// <param name="Value">The constant, or the offset added to the register.</param>
/// <param name="Register">The register, by the name of its member of <c>struct pt_regs</c> (arm64's <c>x0</c> to <c>x30</c> are elements of one).</param>
/// <param name="Index">The index register of an indexed argument.</param>
/// <param name="ScaleShift">The index's scale, as a shift.</param>
/// <param name="Size">The argument's size in bytes: 1, 2, 4 or 8.</param>
/// <param name="Signed">Whether it is sign-extended.</param>
internal readonly record struct UsdtArgument(
    UsdtArgumentKind Kind, ulong Value, string? Register, string? Index, byte ScaleShift, int Size, bool Signed);

/// <summary>
/// Reads the argument descriptions of USDT notes (GNU assembler operands, after their size and an <c>@</c>) and writes them as libbpf's
/// <c>struct __bpf_usdt_spec</c>, which the BPF side reads arguments by.
/// </summary>
internal static partial class UsdtArguments
{
    internal const ushort EM_X86_64 = 62, EM_AARCH64 = 183;

    /// <summary>USDT_MAX_ARG_CNT.</summary>
    internal const int MaxArguments = 12;

    /// <summary>The size of <c>struct __bpf_usdt_spec</c>: twelve 16-byte arguments, a cookie and a count.</summary>
    internal const int SpecSize = 208;

    [GeneratedRegex(@"^(-?\d+)?\(%([a-z0-9]+),%([a-z0-9]+)(?:,([1248]))?\)$")]
    private static partial Regex X86Indexed();

    [GeneratedRegex(@"^(-?\d+)?\(%([a-z0-9]+)\)$")]
    private static partial Regex X86Memory();

    [GeneratedRegex(@"^%([a-z0-9]+)$")]
    private static partial Regex X86Register();

    [GeneratedRegex(@"^\$(-?\d+)$")]
    private static partial Regex X86Constant();

    [GeneratedRegex(@"^\[([a-z0-9]+)(?:,(-?\d+))?\]$")]
    private static partial Regex ArmMemory();

    [GeneratedRegex(@"^-?\d+$")]
    private static partial Regex ArmConstant();

    /// <summary>The arguments that <paramref name="text"/> describes, for a binary of ELF machine <paramref name="machine"/>.</summary>
    internal static IReadOnlyList<UsdtArgument> Parse(string text, ushort machine)
    {
        if (machine is not (EM_X86_64 or EM_AARCH64))
            throw new NotSupportedException($"USDT arguments are read for x86_64 and arm64 binaries; this one is ELF machine {machine}.");

        var arguments = new List<UsdtArgument>();
        foreach (var token in Split(text))
        {
            var at = token.IndexOf('@', StringComparison.Ordinal);
            if (at <= 0 || !int.TryParse(token.AsSpan(0, at), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var size)
                || Math.Abs(size) is not (1 or 2 or 4 or 8))
                throw Unsupported(arguments.Count, token, "its size is not that of a 1, 2, 4 or 8 byte integer");
            var operand = token[(at + 1)..];
            var argument = machine == EM_X86_64 ? X86(operand) : Arm64(operand);
            arguments.Add((argument ?? throw Unsupported(arguments.Count, token, "it is not a register, constant or memory operand this reads"))
                with { Size = Math.Abs(size), Signed = size < 0 });
        }

        if (arguments.Count > MaxArguments)
            throw new NotSupportedException($"The probe has {arguments.Count} arguments; at most {MaxArguments} are read.");
        return arguments;
    }

    /// <summary>
    /// <c>struct __bpf_usdt_spec</c> for <paramref name="arguments"/>. <paramref name="registerOffset"/> gives where in <c>struct pt_regs</c>
    /// a register is.
    /// </summary>
    internal static byte[] Spec(IReadOnlyList<UsdtArgument> arguments, ulong cookie, Func<string, int> registerOffset)
    {
        var spec = new byte[SpecSize];
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];
            var entry = spec.AsSpan(i * 16, 16);
            BinaryPrimitives.WriteUInt64LittleEndian(entry, argument.Value);
            entry[8] = (byte)argument.Kind;
            if (argument.Index is not null) // idx_reg_off:12, scale_bitshift:4; zero otherwise, where older headers have the rest of arg_type
                BinaryPrimitives.WriteUInt16LittleEndian(entry[9..], (ushort)(registerOffset(argument.Index) | argument.ScaleShift << 12));
            if (argument.Register is not null)
                BinaryPrimitives.WriteInt16LittleEndian(entry[12..], (short)registerOffset(argument.Register));
            entry[14] = argument.Signed ? (byte)1 : (byte)0;
            entry[15] = (byte)(64 - argument.Size * 8);
        }

        BinaryPrimitives.WriteUInt64LittleEndian(spec.AsSpan(192), cookie);
        BinaryPrimitives.WriteInt16LittleEndian(spec.AsSpan(200), (short)arguments.Count);
        return spec;
    }

    /// <summary>Where <paramref name="register"/> is in the <c>struct pt_regs</c> that <paramref name="btf"/> describes.</summary>
    internal static int RegisterOffset(IBtfTypeGraph btf, ushort machine, string register)
    {
        if (btf.Find("pt_regs", BtfKind.Struct) is not IBtfStruct registers)
            throw new InvalidOperationException("The kernel's BTF has no struct pt_regs.");

        if (machine == EM_AARCH64 && register.StartsWith('x'))
            return Member(registers.Members, "regs") + 8 * int.Parse(register.AsSpan(1), CultureInfo.InvariantCulture)
                ?? throw Missing(register);
        return Member(registers.Members, register) ?? throw Missing(register);

        static InvalidOperationException Missing(string register) =>
            new($"The kernel's struct pt_regs has no register '{register}': the probed binary is not of this machine's architecture.");

        // The registers may sit in anonymous unions and structures.
        static int? Member(IReadOnlyList<BtfMember> members, string name)
        {
            foreach (var member in members)
            {
                if (member.Name == name)
                    return (int)member.BitOffset / 8;
                if (member.Name.Length != 0)
                    continue;
                var inner = member.Type switch { IBtfStruct s => s.Members, IBtfUnion u => u.Members, _ => null };
                if (inner is not null && Member(inner, name) is { } offset)
                    return (int)member.BitOffset / 8 + offset;
            }

            return null;
        }
    }

    /// <summary>The arguments, which spaces separate; arm64 also writes spaces inside its brackets.</summary>
    private static IEnumerable<string> Split(string text)
    {
        var token = new StringBuilder();
        var depth = 0;
        foreach (var c in text)
        {
            if (c is '[' or '(')
                depth++;
            else if (c is ']' or ')')
                depth--;

            if (c != ' ')
                token.Append(c);
            else if (depth == 0 && token.Length > 0)
            {
                yield return token.ToString();
                token.Clear();
            }
        }

        if (token.Length > 0)
            yield return token.ToString();
    }

    private static UsdtArgument? X86(string operand)
    {
        if (X86Constant().Match(operand) is { Success: true } constant)
            return Number(constant.Groups[1].Value) is { } value ? new(UsdtArgumentKind.Constant, value, null, null, 0, 0, false) : null;
        if (X86Register().Match(operand) is { Success: true } register)
            return X86Name(register.Groups[1].Value) is { } name ? new(UsdtArgumentKind.Register, 0, name, null, 0, 0, false) : null;
        if (X86Memory().Match(operand) is { Success: true } memory)
        {
            return X86Name(memory.Groups[2].Value) is { } name && Offset(memory.Groups[1]) is { } offset
                ? new(UsdtArgumentKind.Dereference, offset, name, null, 0, 0, false)
                : null;
        }

        if (X86Indexed().Match(operand) is { Success: true } indexed)
        {
            var scale = indexed.Groups[4].Success ? indexed.Groups[4].Value[0] : '1';
            var shift = (byte)(scale switch { '2' => 1, '4' => 2, '8' => 3, _ => 0 });
            return X86Name(indexed.Groups[2].Value) is { } name && X86Name(indexed.Groups[3].Value) is { } index && Offset(indexed.Groups[1]) is { } offset
                ? new(UsdtArgumentKind.Indexed, offset, name, index, shift, 0, false)
                : null;
        }

        return null;

        static ulong? Offset(Group group) => group.Success ? Number(group.Value) : 0;
    }

    private static UsdtArgument? Arm64(string operand)
    {
        if (ArmConstant().IsMatch(operand) || operand is "xzr" or "wzr")
        {
            var value = operand is "xzr" or "wzr" ? 0 : Number(operand);
            return value is { } constant ? new(UsdtArgumentKind.Constant, constant, null, null, 0, 0, false) : null;
        }

        if (ArmMemory().Match(operand) is { Success: true } memory)
        {
            var offset = memory.Groups[2].Success ? Number(memory.Groups[2].Value) : 0;
            return Arm64Name(memory.Groups[1].Value) is { } name && offset is { } at
                ? new(UsdtArgumentKind.Dereference, at, name, null, 0, 0, false)
                : null;
        }

        return Arm64Name(operand) is { } register ? new(UsdtArgumentKind.Register, 0, register, null, 0, 0, false) : null;
    }

    private static ulong? Number(string text) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var signed) ? (ulong)signed
        : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var unsigned) ? unsigned
        : null;

    /// <summary>The member of x86_64's <c>struct pt_regs</c> a register name, of any width, is part of.</summary>
    private static string? X86Name(string register) => register switch
    {
        "rax" or "eax" or "ax" or "al" => "ax",
        "rbx" or "ebx" or "bx" or "bl" => "bx",
        "rcx" or "ecx" or "cx" or "cl" => "cx",
        "rdx" or "edx" or "dx" or "dl" => "dx",
        "rsi" or "esi" or "si" or "sil" => "si",
        "rdi" or "edi" or "di" or "dil" => "di",
        "rbp" or "ebp" or "bp" or "bpl" => "bp",
        "rsp" or "esp" or "sp" or "spl" => "sp",
        "rip" or "eip" => "ip",
        _ => NumberedRegister(register, 'r', 8, 15) ?? NumberedRegister(register.TrimEnd('d', 'w', 'b'), 'r', 8, 15),
    };

    private static string? Arm64Name(string register) =>
        register == "sp" ? "sp"
        : NumberedRegister(register, 'x', 0, 30) ?? NumberedRegister(register, 'w', 0, 30)?.Replace('w', 'x');

    private static string? NumberedRegister(string register, char prefix, int first, int last) =>
        register.Length >= 2 && register[0] == prefix
        && int.TryParse(register.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= first && number <= last
            ? register
            : null;

    private static NotSupportedException Unsupported(int index, string token, string why) =>
        new($"USDT argument {index} ('{token}') can't be read: {why}.");
}
