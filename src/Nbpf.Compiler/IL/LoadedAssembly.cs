using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace Nbpf.Compiler.IL;

/// <summary>
/// A managed assembly opened for reading: its metadata, the IL bodies behind it, and its
/// portable PDB (embedded or next to it) when there is one. The compiler never loads
/// user code into the process; everything is read from the file.
/// </summary>
public sealed class LoadedAssembly : IDisposable
{
    private readonly PEReader _pe;
    private readonly MetadataReaderProvider? _pdbProvider;
    private Dictionary<string, TypeDefinitionHandle>? _typesByName;
    private IReadOnlyList<ClrType>? _types;

    private LoadedAssembly(string path, PEReader pe, MetadataReader metadata, MetadataReaderProvider? pdbProvider, AssemblySet set)
    {
        Path = path;
        _pe = pe;
        Metadata = metadata;
        _pdbProvider = pdbProvider;
        Pdb = pdbProvider?.GetMetadataReader();
        Set = set;
        Name = metadata.GetString(metadata.GetAssemblyDefinition().Name);
        Signatures = new SignatureProvider(this);
    }

    /// <summary>The simple assembly name, e.g. <c>Nbpf.Compiler.Fixtures</c>.</summary>
    public string Name { get; }

    public string Path { get; }

    public MetadataReader Metadata { get; }

    /// <summary>The attributes on the assembly itself.</summary>
    public ImmutableArray<ClrAttribute> CustomAttributes
    {
        get
        {
            if (_attributes.IsDefault)
                ImmutableInterlocked.InterlockedInitialize(ref _attributes, ClrAttribute.Read(this, Metadata.GetAssemblyDefinition().GetCustomAttributes()));
            return _attributes;
        }
    }

    private ImmutableArray<ClrAttribute> _attributes;

    /// <summary>
    /// False when the assembly was built without optimizations (a Debug build). Roslyn marks such an assembly with
    /// <c>DebuggableAttribute</c> with <c>DisableOptimizations</c> (0x100), or the older two-bool form whose second
    /// argument says the JIT optimizer is disabled. An assembly with no such attribute is optimized.
    /// </summary>
    public bool IsOptimized
    {
        get
        {
            foreach (var attribute in CustomAttributes.Where(a => a.TypeName == "System.Diagnostics.DebuggableAttribute"))
            {
                if (attribute.FixedArguments is [{ Value: int modes }])
                    return (modes & 0x100) == 0;
                if (attribute.FixedArguments is [_, { Value: bool jitOptimizerDisabled }])
                    return !jitOptimizerDisabled;
            }

            return true;
        }
    }

    /// <summary>The portable PDB's metadata, or null when the assembly has no PDB we could find.</summary>
    public MetadataReader? Pdb { get; }

    /// <summary>The set this assembly belongs to, used to chase references into other assemblies.</summary>
    public AssemblySet Set { get; }

    internal SignatureProvider Signatures { get; }

    internal static LoadedAssembly Open(string path, AssemblySet set) => Open(path, new PEReader(File.OpenRead(path)), null, set);

    /// <summary>An assembly that is in memory, with its portable PDB beside it; <paramref name="path"/> is what to call it.</summary>
    internal static LoadedAssembly Open(string path, byte[] image, byte[]? symbols, AssemblySet set) =>
        Open(path, new PEReader(ImmutableCollectionsMarshal.AsImmutableArray(image)), symbols, set);

    private static LoadedAssembly Open(string path, PEReader pe, byte[]? symbols, AssemblySet set)
    {
        try
        {
            if (!pe.HasMetadata)
                throw new BadImageFormatException($"{path} is not a managed assembly.");

            var metadata = pe.GetMetadataReader();
            if (!metadata.IsAssembly)
                throw new BadImageFormatException($"{path} is a module, not an assembly.");

            MetadataReaderProvider? pdbProvider;
            if (symbols is not null)
                pdbProvider = MetadataReaderProvider.FromPortablePdbImage(ImmutableCollectionsMarshal.AsImmutableArray(symbols));
            else
                pe.TryOpenAssociatedPortablePdb(path, pdbPath => File.Exists(pdbPath) ? File.OpenRead(pdbPath) : null, out pdbProvider, out _);
            return new LoadedAssembly(path, pe, metadata, pdbProvider, set);
        }
        catch
        {
            pe.Dispose();
            throw;
        }
    }

    /// <summary>Every type the assembly defines, in metadata order, nested types included.</summary>
    public IReadOnlyList<ClrType> Types =>
        LazyInitializer.EnsureInitialized(ref _types, () => Metadata.TypeDefinitions.Select(h => new ClrType(this, h)).ToList());

    /// <summary>The type with this handle.</summary>
    public ClrType GetType(TypeDefinitionHandle handle) =>
        Types[System.Reflection.Metadata.Ecma335.MetadataTokens.GetRowNumber(handle) - 1];

    /// <summary>The method with this handle.</summary>
    public ClrMethod GetMethod(MethodDefinitionHandle handle) =>
        GetType(Metadata.GetMethodDefinition(handle).GetDeclaringType()).Methods.First(m => m.Handle == handle);

    /// <summary>The field with this handle.</summary>
    public ClrField GetField(FieldDefinitionHandle handle) =>
        GetType(Metadata.GetFieldDefinition(handle).GetDeclaringType()).Fields.First(f => f.Handle == handle);

    /// <summary>Finds a type this assembly defines by its full name (nested types joined with <c>+</c>).</summary>
    internal TypeDefinitionHandle? FindType(string fullName)
    {
        if (_typesByName is null)
        {
            var index = new Dictionary<string, TypeDefinitionHandle>();
            foreach (var handle in Metadata.TypeDefinitions)
                index[TypeNames.FullName(Metadata, handle)] = handle;
            _typesByName = index;
        }

        return _typesByName.TryGetValue(fullName, out var found) ? found : null;
    }

    internal MethodBodyBlock GetMethodBody(int rva) => _pe.GetMethodBody(rva);

    public void Dispose()
    {
        _pdbProvider?.Dispose();
        _pe.Dispose();
    }

    public override string ToString() => Name;
}

/// <summary>
/// The assemblies one compilation can see: the one being compiled plus whatever it
/// references that can be found in the search directories. A reference into an assembly
/// that isn't found (typically the framework) stays symbolic, which is all the compiler
/// needs for those.
/// </summary>
public sealed class AssemblySet : IDisposable
{
    // One set is shared by everything that reads the same assemblies (the compiler's tests run their classes in parallel over one), so every
    // access to its dictionary and list is under this lock. It is reentrant: opening an assembly can look up the ones it references.
    private readonly object _lock = new();
    private readonly List<string> _searchDirectories = [];
    private readonly Dictionary<string, LoadedAssembly?> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _references = new(StringComparer.OrdinalIgnoreCase); // the files named one by one, by assembly name

    /// <summary>
    /// What reads a source file a PDB names, for the line text an object quotes: the file, unless this says otherwise. An editor gives the text it has, which the
    /// file may not be yet.
    /// </summary>
    public Func<string, string[]?> Sources { get; init; } = path => File.Exists(path) ? File.ReadAllLines(path) : null;

    /// <summary>
    /// Names the file of one referenced assembly, <c>Name.dll</c>, opened when something in it is looked for: for a caller that knows which assemblies are
    /// referenced, and has no folder to be searched.
    /// </summary>
    public void AddReference(string path)
    {
        lock (_lock)
            _references[System.IO.Path.GetFileNameWithoutExtension(path)] = path;
    }

    /// <summary>Adds a directory in which referenced assemblies (<c>Name.dll</c>) are looked for.</summary>
    public void AddSearchDirectory(string directory)
    {
        lock (_lock)
            _searchDirectories.Add(directory);
    }

    /// <summary>Opens the assembly to compile and registers it under its own name.</summary>
    public LoadedAssembly Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        lock (_lock)
        {
            var assembly = LoadedAssembly.Open(path, this);
            _byName[assembly.Name] = assembly;
            if (System.IO.Path.GetDirectoryName(path) is { } directory && !_searchDirectories.Contains(directory))
                _searchDirectories.Add(directory);
            return assembly;
        }
    }

    /// <summary>
    /// Registers an assembly that is in memory under its own name, to compile it or for a reference to it to find: what an editor has of a project, which is
    /// no file. Its portable PDB, when given, is where its lines are read from.
    /// </summary>
    public LoadedAssembly Add(byte[] image, byte[]? symbols = null)
    {
        lock (_lock)
        {
            var assembly = LoadedAssembly.Open("(in memory)", image, symbols, this);
            _byName[assembly.Name] = assembly;
            return assembly;
        }
    }

    /// <summary>The loaded assembly of that simple name, loading it from the search directories on first use; null if it isn't there.</summary>
    public LoadedAssembly? Find(string name)
    {
        lock (_lock)
            return FindLocked(name);
    }

    private LoadedAssembly? FindLocked(string name)
    {
        if (_byName.TryGetValue(name, out var cached))
            return cached;

        LoadedAssembly? found = null;
        var candidates = _references.TryGetValue(name, out var reference)
            ? [reference]
            : _searchDirectories.Select(directory => System.IO.Path.Combine(directory, name + ".dll"));
        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate))
                continue;

            try
            {
                found = LoadedAssembly.Open(candidate, this);
            }
            catch (BadImageFormatException)
            {
                // Native or non-assembly file of the same name: not what a reference means.
                continue;
            }

            break;
        }

        _byName[name] = found;
        return found;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var assembly in _byName.Values.Where(a => a is not null).Distinct())
                assembly!.Dispose();
            _byName.Clear();
        }
    }
}
