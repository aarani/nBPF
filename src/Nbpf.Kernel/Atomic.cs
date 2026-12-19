namespace Nbpf.Kernel;

/// <summary>
/// Atomic read-modify-write on memory a program can reach, such as a map value. Use
/// these rather than <see cref="Interlocked"/>: <c>Add</c> returns nothing, so it
/// compiles to a plain atomic add, while <c>FetchAdd</c> returns the old value and needs
/// ISA v3 (kernel 5.12+). On the host they are ordinary interlocked operations.
/// </summary>
public static class Atomic
{
    public static void Add(ref int target, int value) => Interlocked.Add(ref target, value);
    public static void Add(ref uint target, uint value) => Interlocked.Add(ref target, value);
    public static void Add(ref long target, long value) => Interlocked.Add(ref target, value);
    public static void Add(ref ulong target, ulong value) => Interlocked.Add(ref target, value);

    /// <summary>Adds <paramref name="value"/> and returns what <paramref name="target"/> held before.</summary>
    public static int FetchAdd(ref int target, int value) => Interlocked.Add(ref target, value) - value;
    public static uint FetchAdd(ref uint target, uint value) => Interlocked.Add(ref target, value) - value;
    public static long FetchAdd(ref long target, long value) => Interlocked.Add(ref target, value) - value;
    public static ulong FetchAdd(ref ulong target, ulong value) => Interlocked.Add(ref target, value) - value;
}
