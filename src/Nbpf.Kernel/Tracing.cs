namespace Nbpf.Kernel;

/// <summary>
/// The context of an fentry program: the arguments of the traced function, as the kernel's trampoline saved them. A program may take it as its first parameter, and
/// usually does not need to: the function's arguments can be declared as parameters (<c>static int OnConnect(KPtr&lt;Vmlinux.Sock&gt; sk)</c>), typed from the
/// function's prototype. What it adds is <see cref="Arg"/>, a raw argument by position, for a function or an argument with no C# type to declare.
/// </summary>
public readonly ref struct FentryContext
{
    /// <summary>
    /// The 8-byte slot <paramref name="index"/> of the arguments, which is the function's argument <paramref name="index"/> unless a structure passed by value
    /// (two slots when it is 9 to 16 bytes) comes before it. The index must be a constant; a slot past the arguments is refused by the verifier at load.
    /// </summary>
    public ulong Arg(int index) => throw KernelOnly.Exception();
}

/// <summary>
/// The context of an fexit program: the arguments of the traced function and what it returned. The arguments, followed by the return value, can also be declared as
/// parameters (<c>static int OnConnected(KPtr&lt;Vmlinux.Sock&gt; sk, ulong uaddr, int addrLen, int ret)</c>).
/// </summary>
public readonly ref struct FexitContext
{
    /// <inheritdoc cref="FentryContext.Arg"/>
    public ulong Arg(int index) => throw KernelOnly.Exception();

    /// <summary>
    /// What the traced function returned, in all 64 bits of its slot: cast it to the function's return type (<c>(int)ctx.ReturnValue</c>). The function has to be one the
    /// compiler knows (it is in the pinned kernel BTF), since where the value is depends on how many arguments it takes.
    /// </summary>
    public ulong ReturnValue => throw KernelOnly.Exception();
}
