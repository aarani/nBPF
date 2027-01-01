namespace Nbpf.Btf;

/// <summary>
/// A parsed BTF type section. Shared read-only view used by map definitions, CO-RE
/// relocation, and C# codegen alike — see docs/loader/btf-parser.md.
/// </summary>
public interface IBtfTypeGraph
{
    /// <summary>
    /// All types in id order, excluding the implicit void at id 0 — so <c>Types[i].Id == i + 1</c>. For split BTF, the base's types and then its own.
    /// Void is never a list entry; it shows up as a null reference on <see cref="IBtfPtr.Pointee"/> and friends.
    /// To look up by type id, use <see cref="this[int]"/> rather than indexing this list.
    /// </summary>
    IReadOnlyList<IBtfType> Types { get; }

    IBtfType this[int id] { get; }

    bool TryGetType(int id, out IBtfType type);

    /// <summary>First type named <paramref name="name"/> of the given kind, or null. BTF allows name collisions across kinds (e.g. a struct and a typedef sharing a name).</summary>
    IBtfType? Find(string name, BtfKind kind);

    /// <summary>The graph this one is split off (<see cref="BtfReader.ReadSplit"/>): a module's BTF is on the kernel's. Null for a graph of its own.</summary>
    IBtfTypeGraph? BaseGraph { get; }

    /// <summary>The types this graph has of its own, in id order: all of them, but not the base's for split BTF.</summary>
    IReadOnlyList<IBtfType> OwnTypes { get; }

    /// <summary>Like <see cref="Find"/>, among <see cref="OwnTypes"/> only.</summary>
    IBtfType? FindOwn(string name, BtfKind kind);
}
