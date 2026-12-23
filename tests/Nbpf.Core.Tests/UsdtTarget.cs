using System.Runtime.InteropServices;

namespace Nbpf.Core.Tests;

/// <summary>usdt-target.so (usdt-target.c), loaded into the test process: the functions the uprobe_multi and USDT tests probe, here and in the compiler's tests.</summary>
internal static class UsdtTarget
{
    internal static readonly string Path = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "usdt-target.so");

    private static readonly Lazy<nint> Library = new(() => NativeLibrary.Load(Path));

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void Arguments(int number, ulong value, nint pair, nint array, long index);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void Twice(long x);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int Guarded();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int Unary(int x);

    internal static T Function<T>(string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(Library.Value, name));
}
