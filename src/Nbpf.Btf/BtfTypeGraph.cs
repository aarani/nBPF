namespace Nbpf.Btf;

/// <inheritdoc cref="IBtfTypeGraph"/>
internal sealed class BtfTypeGraph : IBtfTypeGraph
{
    /// <summary>This graph's own types; split BTF's ids start after the base's.</summary>
    private readonly BtfTypeNode[] _types;

    private readonly BtfTypeGraph? _base;

    /// <summary>The number of types of the base: the own type of id <c>n</c> is at <c>n - _baseCount - 1</c>.</summary>
    private readonly int _baseCount;

    /// <summary>Built on first use — CO-RE looks types up by name constantly, but a plain load never does.</summary>
    private Dictionary<(string Name, BtfKind Kind), IBtfType>? _byName;

    internal BtfTypeGraph(BtfTypeNode[] types, BtfStringTable strings, BtfTypeGraph? baseGraph)
    {
        _types = types;
        _base = baseGraph;
        _baseCount = baseGraph?.Types.Count ?? 0;
        Strings = strings;
        OwnTypes = Array.AsReadOnly(types);
        Types = baseGraph is null ? OwnTypes : new SplitTypes(baseGraph.Types, OwnTypes);
    }

    /// <summary>The strings, which split BTF on top of this graph continues.</summary>
    internal BtfStringTable Strings { get; }

    public IReadOnlyList<IBtfType> Types { get; }

    public IReadOnlyList<IBtfType> OwnTypes { get; }

    public IBtfTypeGraph? BaseGraph => _base;

    public IBtfType this[int id] =>
        TryGetType(id, out var type)
            ? type
            : throw new ArgumentOutOfRangeException(nameof(id), id,
                $"BTF type id out of range; this blob has ids 1..{Types.Count}" +
                (id == 0 ? " and id 0 is void, which is not a type entry" : string.Empty));

    public bool TryGetType(int id, out IBtfType type)
    {
        if (id > _baseCount && id - _baseCount <= _types.Length)
        {
            type = _types[id - _baseCount - 1];
            return true;
        }

        if (id <= _baseCount && _base is not null)
            return _base.TryGetType(id, out type);

        type = null!;
        return false;
    }

    public IBtfType? Find(string name, BtfKind kind) => _base?.Find(name, kind) ?? FindOwn(name, kind);

    public IBtfType? FindOwn(string name, BtfKind kind)
    {
        if (name.Length == 0)
            return null;

        if (_byName is null)
        {
            var index = new Dictionary<(string, BtfKind), IBtfType>(_types.Length);
            foreach (var type in _types)
            {
                if (type.Name.Length == 0)
                    continue;

                var key = (type.Name, type.Kind);
                if (!index.ContainsKey(key))
                    index[key] = type; // first definition wins
            }

            _byName = index;
        }

        return _byName.TryGetValue((name, kind), out var found) ? found : null;
    }

    /// <summary>Resolves a wire type id, mapping id 0 to null (void).</summary>
    internal IBtfType? ResolveOptional(uint id) =>
        id == 0 ? null : Resolve(id, null, null);

    /// <summary>Resolves a wire type id that must name a real type; id 0 (void) is an error here.</summary>
    internal IBtfType ResolveRequired(uint id, BtfTypeNode owner, string what) =>
        Resolve(id, owner, what)!;

    /// <summary>Resolves a wire type id that must name a real type of a specific kind.</summary>
    internal T ResolveRequired<T>(uint id, BtfTypeNode owner, string what) where T : class, IBtfType
    {
        var resolved = ResolveRequired(id, owner, what);
        if (resolved is not T typed)
            throw new BtfFormatException(
                $"{owner} {what} refers to type id {id}, which is {resolved.Kind}, not the expected kind");

        return typed;
    }

    private IBtfType? Resolve(uint id, BtfTypeNode? owner, string? what)
    {
        if (id == 0)
        {
            if (owner is null)
                return null;

            throw new BtfFormatException($"{owner} {what} refers to void (type id 0), which is not valid here");
        }

        if (id > int.MaxValue || !TryGetType((int)id, out var type))
            throw new BtfFormatException(owner is null
                ? $"BTF type id {id} is out of range; this blob has ids 1..{Types.Count}"
                : $"{owner} {what} refers to type id {id}, which is out of range 1..{Types.Count}");

        return type;
    }

    /// <summary>The types of split BTF, the base's and then its own, without a copy of the base's for every module.</summary>
    private sealed class SplitTypes(IReadOnlyList<IBtfType> baseTypes, IReadOnlyList<IBtfType> own) : IReadOnlyList<IBtfType>
    {
        public int Count => baseTypes.Count + own.Count;

        public IBtfType this[int index] => index < baseTypes.Count ? baseTypes[index] : own[index - baseTypes.Count];

        public IEnumerator<IBtfType> GetEnumerator() => Enumerable.Concat(baseTypes, own).GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
