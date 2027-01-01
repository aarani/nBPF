namespace Nbpf.Core.ObjectFile;

/// <summary>A read-only global of an object that can be set before it is loaded (<see cref="BpfLoadOptions.Constants"/>).</summary>
/// <param name="Name">The global's name in the object.</param>
/// <param name="Member">The name of the property of the generated class's options that sets it.</param>
/// <param name="Type">Its type: <see cref="TypeCode.Boolean"/> or one of the integers.</param>
public sealed record BpfConstant(string Name, string Member, TypeCode Type);

/// <summary>
/// What a class that <c>Nbpf.SourceGen</c> generates for a BPF object is, for code that works with any of them (<c>Nbpf.Extensions.Hosting</c> does): it
/// can be loaded from the loader's options, without its type being known, and it says what can be set before.
/// </summary>
/// <typeparam name="TSelf">The generated class itself.</typeparam>
public interface IBpfSkeleton<TSelf> : IDisposable where TSelf : class, IBpfSkeleton<TSelf>
{
    /// <summary>The object's name: the <c>[BpfObject]</c> class's, or the object file's.</summary>
    static abstract string ObjectName { get; }

    /// <summary>The read-only globals that can be set before the object is loaded.</summary>
    static abstract IReadOnlyList<BpfConstant> Constants { get; }

    /// <summary>Loads the object into the kernel with <paramref name="options"/>.</summary>
    static abstract TSelf Load(BpfLoadOptions options);

    /// <summary>The loaded object, with its programs and maps by their names in it.</summary>
    BpfObject Loaded { get; }
}
