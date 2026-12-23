using System.Runtime.CompilerServices;

namespace Nbpf.Kernel;

/// <summary>
/// The context of a USDT program (<see cref="UsdtAttribute"/>), passed by value: the registers the probed instruction is reached with, from which the
/// probe's arguments are read as the probe's note says where they are. The loader writes that into the object's <c>__bpf_usdt_specs</c> map when it
/// attaches the program, as libbpf does for programs that include <c>usdt.bpf.h</c>.
/// </summary>
public readonly ref struct UsdtContext
{
    /// <summary>How many arguments the probe has (<c>bpf_usdt_arg_cnt</c>).</summary>
    public int ArgCount => throw KernelOnly.Exception();

    /// <summary>The cookie the program was attached with (<c>bpf_usdt_cookie</c>).</summary>
    public ulong Cookie => throw KernelOnly.Exception();

    /// <summary>
    /// The argument at <paramref name="index"/>, a constant from 0 to 11, widened to 64 bits as the probe's note says it is signed or not; 0 where
    /// the probe has no such argument or it cannot be read (see <see cref="TryArg"/>).
    /// </summary>
    public long Arg(int index) => throw KernelOnly.Exception();

    /// <summary>
    /// Reads the argument at <paramref name="index"/>, a constant from 0 to 11 (<c>bpf_usdt_arg</c>): false where the probe has no such argument, or
    /// where it is in memory that cannot be read, such as a page that is not there.
    /// </summary>
    public bool TryArg(int index, out long value) => throw KernelOnly.Exception();
}

/// <summary>Where one argument of a USDT probe is: libbpf's <c>struct __bpf_usdt_arg_spec</c>, which the loader fills in.</summary>
internal struct UsdtArgSpec
{
    /// <summary>The constant itself, or the offset from a register's value.</summary>
    public ulong ValOff;

    /// <summary>
    /// The low byte is where the argument is (<see cref="UsdtRuntime"/>'s kinds); for an indexed one, bits 8 to 19 are the index register's offset
    /// in <c>struct pt_regs</c> and bits 20 to 23 the scale, as a shift.
    /// </summary>
    public uint ArgType;

    /// <summary>The register's offset in <c>struct pt_regs</c>.</summary>
    public short RegOff;

    public byte ArgSigned;

    /// <summary>How far to shift the value left and right again to keep the argument's own bytes.</summary>
    public sbyte ArgBitshift;
}

[InlineArray(12)]
internal struct UsdtArgSpecs
{
    private UsdtArgSpec _element;
}

/// <summary>libbpf's <c>struct __bpf_usdt_spec</c>: the value of <c>__bpf_usdt_specs</c>.</summary>
internal struct UsdtSpec
{
    public UsdtArgSpecs Args;
    public ulong UsdtCookie;
    public short ArgCnt;
}

/// <summary>
/// What the members of <see cref="UsdtContext"/> do in the kernel, the counterpart of libbpf's <c>usdt.bpf.h</c>. The compiler inlines these into the
/// program and adds the map to the object; compiled programs need Linux 5.15, which has BPF cookies, so the spec id is the attach cookie.
/// </summary>
internal static class UsdtRuntime
{
    private const uint Constant = 0, Register = 1, Dereference = 2, Indexed = 3;

#pragma warning disable CS0649, CS8618 // The compiler makes the map of this field.
    [MaxEntries(256)]
    internal static ArrayMap<uint, UsdtSpec> __bpf_usdt_specs;
#pragma warning restore CS0649, CS8618

    internal static int ArgCount(UsdtContext ctx)
    {
        var found = __bpf_usdt_specs.Lookup((uint)Bpf.GetAttachCookie(ctx));
        return found.IsNull ? 0 : found.Value.ArgCnt;
    }

    internal static ulong Cookie(UsdtContext ctx)
    {
        var found = __bpf_usdt_specs.Lookup((uint)Bpf.GetAttachCookie(ctx));
        return found.IsNull ? 0 : found.Value.UsdtCookie;
    }

    internal static long ArgValue(UsdtContext ctx, int index) => TryArg(ctx, index, out var value) ? value : 0;

    internal static bool TryArg(UsdtContext ctx, int index, out long value)
    {
        value = 0;
        var found = __bpf_usdt_specs.Lookup((uint)Bpf.GetAttachCookie(ctx));
        if (found.IsNull)
            return false;

        ref var spec = ref found.Value;
        if (index >= spec.ArgCnt)
            return false;

        ref var arg = ref ArgAt(ref spec, index);
        var kind = arg.ArgType & 0xff;
        ulong val = 0;
        if (kind == Constant)
        {
            val = arg.ValOff;
        }
        else if (kind is Register or Dereference or Indexed)
        {
            var registers = RegistersAddress(ctx);
            if (Bpf.ProbeReadKernel(ref val, registers + (ushort)arg.RegOff) != 0)
                return false;

            if (kind == Indexed)
            {
                ulong indexRegister = 0;
                if (Bpf.ProbeReadKernel(ref indexRegister, registers + ((arg.ArgType >> 8) & 0xfff)) != 0)
                    return false;
                val += indexRegister << (int)((arg.ArgType >> 20) & 0xf);
            }

            if (kind != Register && Bpf.ProbeReadUser(ref val, val + arg.ValOff) != 0)
                return false;
        }
        else
        {
            return false;
        }

        var shift = (int)arg.ArgBitshift;
        val <<= shift;
        value = arg.ArgSigned != 0 ? (long)val >> shift : (long)(val >> shift);
        return true;
    }

    /// <summary>The address of the context, the <c>struct pt_regs</c> the registers are read from.</summary>
    private static ulong RegistersAddress(UsdtContext ctx) => throw KernelOnly.Exception();

    /// <summary>One of the specs of a <see cref="UsdtSpec"/>, at a constant index: the verifier follows the offset into the map value.</summary>
    private static ref UsdtArgSpec ArgAt(ref UsdtSpec spec, int index) => throw KernelOnly.Exception();
}
