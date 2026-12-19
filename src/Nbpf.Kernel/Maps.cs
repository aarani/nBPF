using System.Runtime.CompilerServices;

namespace Nbpf.Kernel;

/// <summary>
/// The result of a map lookup. A lookup can miss, so the compiler refuses to let
/// <see cref="Value"/> be read on a path where <see cref="IsNull"/> has not been
/// checked: "possible null dereference, add a null check after Lookup".
/// </summary>
public readonly ref struct MapValue<TValue> where TValue : unmanaged
{
    private readonly ref TValue _value;

    internal MapValue(ref TValue value) => _value = ref value;

    /// <summary>True when the key was not in the map.</summary>
    public bool IsNull => Unsafe.IsNullRef(ref _value);

    /// <summary>The value stored in the map. Check <see cref="IsNull"/> first.</summary>
    public ref TValue Value => ref _value;
}

/// <summary>
/// An array map (<c>BPF_MAP_TYPE_ARRAY</c>). Declare it as an attributed static field
/// with no initializer: <c>[MaxEntries(1)] static ArrayMap&lt;uint, ulong&gt; drops;</c>.
/// These types exist only for the compiler to recognize; their bodies are stubs.
/// </summary>
public sealed class ArrayMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private ArrayMap() { }

    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    public void Update(TKey key, in TValue value) => throw KernelOnly.Exception();
}

/// <summary>A hash map (<c>BPF_MAP_TYPE_HASH</c>), declared like <see cref="ArrayMap{TKey,TValue}"/>.</summary>
public sealed class HashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private HashMap() { }

    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    public void Update(TKey key, in TValue value) => throw KernelOnly.Exception();

    public void Delete(TKey key) => throw KernelOnly.Exception();
}
