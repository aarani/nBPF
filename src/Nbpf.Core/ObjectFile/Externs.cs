using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

internal enum ExternKind
{
    /// <summary>A kernel function the program calls (a kfunc), by its id in the running kernel's BTF, or a module's.</summary>
    Function,

    /// <summary>A kernel variable with a type, by its id in the running kernel's BTF, or a module's.</summary>
    Variable,

    /// <summary>A kernel symbol of no type (<c>extern const void</c>), by its address.</summary>
    Address,

    /// <summary>A value of <c>.kconfig</c>, at an offset in the map of them.</summary>
    Config,
}

/// <summary>
/// One extern of the object, resolved against the running kernel. <see cref="Missing"/> is a weak one the kernel does not have. For a function or a variable of a
/// module, <see cref="ModuleFd"/> is the module's BTF and <see cref="FdIndex"/> its place in the program's fd array, which a call names it by; both 0 for
/// the kernel's own.
/// </summary>
internal readonly record struct Extern(
    ExternKind Kind, int BtfId = 0, ulong Address = 0, int Offset = 0, bool Missing = false, int ModuleFd = 0, short FdIndex = 0, bool ByImplName = false);

/// <summary>
/// What the object declares with <c>__ksym</c> and <c>__kconfig</c> (libbpf's externs), resolved: kernel functions and variables against the running kernel's BTF
/// and its modules', untyped symbols against <c>/proc/kallsyms</c>, and configuration values against the kernel's configuration.
/// </summary>
internal sealed class Externs
{
    private const string Ksyms = ".ksyms", Kconfig = ".kconfig";

    private readonly Dictionary<string, Extern> _byName = new(StringComparer.Ordinal);

    /// <summary>The value of the <c>.kconfig</c> map, or null when the object declares no configuration values.</summary>
    internal byte[]? Config { get; private set; }

    /// <summary>Where each <c>.kconfig</c> variable is in <see cref="Config"/>, by name.</summary>
    internal Dictionary<string, (int Offset, int Size)> ConfigLayout { get; } = new(StringComparer.Ordinal);

    internal bool TryGet(string name, out Extern found) => _byName.TryGetValue(name, out found);

    /// <summary>The fds of the modules whose kfuncs the object calls, from index 1 (0 is the kernel itself), or null when it calls none.</summary>
    internal int[]? FdArray => _moduleFds.Count == 0 ? null : [0, .. _moduleFds];

    private readonly List<int> _moduleFds = [];

    // The weak values of .kconfig the kernel does not have, which read 0.
    private readonly List<string> _missingConfig = [];

    /// <summary>The fallbacks resolving took: weak symbols left zero, and kernel functions found by an older name.</summary>
    internal IEnumerable<BpfFallback> Fallbacks
    {
        get
        {
            foreach (var (name, found) in _byName)
            {
                if (found.Missing)
                    yield return new BpfFallback(BpfFallbackKind.WeakSymbolMissing, name,
                        $"The weak symbol '{name}' is not in this kernel, so it is left zero, for the program's own check to skip what uses it.");
                else if (found.ByImplName)
                    yield return new BpfFallback(BpfFallbackKind.KfuncImplName, name,
                        $"The kernel function '{name}' is called as '{EssentialNames.Of(name)}_impl', its name before Linux 7.0.");
            }

            foreach (var name in _missingConfig)
                yield return new BpfFallback(BpfFallbackKind.WeakSymbolMissing, name,
                    $"The weak configuration value '{name}' is not one the kernel has, so the program reads 0.");
        }
    }

    internal static Externs Resolve(IElfObject elf, IBtfTypeGraph? btf, KernelTypes kernel, IKernelFeatures features)
    {
        var externs = new Externs();
        if (btf is null)
            return externs;

        var weak = new HashSet<string>(
            elf.Symbols.Where(s => s.SectionIndex == 0 && s.Binding == ElfSymbolBinding.Weak).Select(s => s.Name), StringComparer.Ordinal);

        if (btf.Find(Ksyms, BtfKind.Datasec) is IBtfDatasec ksyms)
        {
            foreach (var function in ksyms.Functions)
                externs._byName[function.Name] = externs.Callable(function.Name, KernelFunction(function.Name, kernel, weak.Contains(function.Name)), kernel, features, weak.Contains(function.Name));
            var untyped = new List<string>();
            foreach (var variable in ksyms.Variables.Select(v => v.Variable))
            {
                if (Strip(variable.Type) is null)
                    untyped.Add(variable.Name);
                else
                    externs._byName[variable.Name] = kernel.Find(variable.Name, BtfKind.Var) is var (found, module)
                        ? new Extern(ExternKind.Variable, BtfId: found.Id, ModuleFd: module?.Fd ?? 0)
                        : weak.Contains(variable.Name)
                            ? new Extern(ExternKind.Variable, Missing: true)
                            : throw new InvalidOperationException(
                                $"the running kernel's BTF has no variable '{variable.Name}', which the object declares as a typed __ksym. {kernel.ModulesSearched}");
            }

            externs.ResolveAddresses(untyped, weak);
        }

        if (btf.Find(Kconfig, BtfKind.Datasec) is IBtfDatasec kconfig)
            externs.ResolveConfig(kconfig, weak);

        return externs;
    }

    /// <summary>
    /// The function of the kernel's BTF, or else of a module's, that an extern of this name is: as libbpf, the name without its "___flavour" suffix, so
    /// an object means the same to both (<c>scx_bpf_dsq_insert___v2___compat</c> is <c>scx_bpf_dsq_insert___v2</c>). <see cref="Extern.ModuleFd"/> says
    /// which module's it is.
    /// </summary>
    internal static Extern KernelFunction(string name, KernelTypes kernel, bool weak)
    {
        var essential = EssentialNames.Of(name);
        // A kfunc whose last argument the verifier fills in itself was named "..._impl" before 7.0 hid that argument (bpf_wq_set_callback): the call is the same.
        // As libbpf, the modules are searched only when the kernel itself has no such function.
        var found = kernel.Vmlinux.Find(essential, BtfKind.Func) is { } own ? (own, null)
            : kernel.Vmlinux.Find(essential + "_impl", BtfKind.Func) is { } implementation ? (implementation, null)
            : kernel.FindInModules(essential, BtfKind.Func) ?? kernel.FindInModules(essential + "_impl", BtfKind.Func);
        return found is var (function, module)
            ? new Extern(ExternKind.Function, BtfId: function.Id, ModuleFd: module?.Fd ?? 0, ByImplName: function.Name == essential + "_impl")
            : weak
                ? new Extern(ExternKind.Function, Missing: true)
                : throw new InvalidOperationException(
                    $"the running kernel has no kfunc '{essential}' (its BTF has no function of that name): it needs a newer kernel, or one built with the feature, " +
                    $"or the module that has it loaded. {kernel.ModulesSearched}");
    }

    /// <summary>
    /// Gives a module's kfunc its place in the fd array, or, on a kernel that cannot call one, says so: a weak one is left missing, for the program's own
    /// check (<c>bpf_ksym_exists</c>) to skip.
    /// </summary>
    private Extern Callable(string name, Extern function, KernelTypes kernel, IKernelFeatures features, bool weak)
    {
        const int EINVAL = 22; // what a kernel without module kfuncs answers such a call
        if (function.ModuleFd == 0)
            return function;

        if (!features.HasAttachFeature(BpfAttachFeature.ModuleKfunc))
        {
            return weak
                ? new Extern(ExternKind.Function, Missing: true)
                : throw new BpfFeatureUnsupportedException(
                    $"calling '{name}', a kfunc of the kernel module '{kernel.Modules.First(m => m.Fd == function.ModuleFd).Name}',",
                    KernelFeatureCatalog.Since(BpfAttachFeature.ModuleKfunc), EINVAL);
        }

        var index = _moduleFds.IndexOf(function.ModuleFd);
        if (index < 0)
        {
            _moduleFds.Add(function.ModuleFd);
            index = _moduleFds.Count - 1;
        }

        return function with { FdIndex = checked((short)(index + 1)) };
    }

    private void ResolveAddresses(List<string> names, HashSet<string> weak)
    {
        if (names.Count == 0)
            return;

        var wanted = new HashSet<string>(names, StringComparer.Ordinal);
        foreach (var line in File.ReadLines("/proc/kallsyms"))
        {
            // "address type name" and, for a module's symbol, "[module]".
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3 && wanted.Contains(parts[2]) && ulong.TryParse(parts[0], NumberStyles.HexNumber, null, out var address) && address != 0)
            {
                // As libbpf: a name at two addresses could mean either.
                if (_byName.TryGetValue(parts[2], out var found) && found.Address != address)
                    throw new InvalidOperationException($"/proc/kallsyms has '{parts[2]}' at two addresses, 0x{found.Address:x} and 0x{address:x}: the __ksym is ambiguous.");
                _byName[parts[2]] = new Extern(ExternKind.Address, Address: address);
            }
        }

        foreach (var name in wanted.Where(n => !_byName.ContainsKey(n)))
        {
            _byName[name] = weak.Contains(name)
                ? new Extern(ExternKind.Address, Missing: true)
                : throw new InvalidOperationException($"/proc/kallsyms has no symbol '{name}' (or hides its address: reading it needs CAP_SYSLOG).");
        }
    }

    private void ResolveConfig(IBtfDatasec section, HashSet<string> weak)
    {
        var values = new List<(string Name, byte[] Bytes, int Align)>();
        Dictionary<string, string>? config = null;
        foreach (var variable in section.Variables.Select(v => v.Variable))
        {
            var type = Strip(variable.Type) ?? throw new InvalidOperationException($"the .kconfig value '{variable.Name}' has no type.");
            var bytes = new byte[SizeOf(type)];
            var name = variable.Name;
            string? text;
            switch (name)
            {
                case "LINUX_KERNEL_VERSION":
                    text = KernelVersionCode().ToString(CultureInfo.InvariantCulture);
                    break;
                case "LINUX_HAS_BPF_COOKIE":
                    text = HasBpfCookie ? "y" : "n";
                    break;
                case "LINUX_HAS_SYSCALL_WRAPPER":
                    text = File.ReadLines("/proc/kallsyms").Any(l => l.EndsWith(" __x64_sys_bpf", StringComparison.Ordinal) || l.EndsWith(" __arm64_sys_bpf", StringComparison.Ordinal)) ? "y" : "n";
                    break;
                default:
                    config ??= ReadKernelConfig();
                    text = config.GetValueOrDefault(name);
                    break;
            }

            if (text is not null)
                Encode(name, type, text, bytes);
            else if (weak.Contains(name))
                _missingConfig.Add(name);
            else
                throw new InvalidOperationException(config is { Count: 0 }
                    ? $"the object reads '{name}', and the kernel's configuration cannot be read (/proc/config.gz or /boot/config-<release>)."
                    : $"the running kernel has no value for '{name}'; declare it __weak to read 0.");

            values.Add((name, bytes, AlignOf(type)));
        }

        // libbpf's layout (cmp_externs), so that a program reads each value at the same offset under both: by alignment, the largest
        // first, then by size, the smallest first, then by name.
        var offset = 0;
        foreach (var (name, bytes, align) in values.OrderByDescending(v => v.Align).ThenBy(v => v.Bytes.Length).ThenBy(v => v.Name, StringComparer.Ordinal))
        {
            offset = (offset + align - 1) / align * align;
            ConfigLayout[name] = (offset, bytes.Length);
            _byName[name] = new Extern(ExternKind.Config, Offset: offset);
            offset += bytes.Length;
        }

        Config = new byte[offset];
        foreach (var (name, bytes, _) in values)
            bytes.CopyTo(Config, ConfigLayout[name].Offset);
    }

    /// <summary>The alignment of a <c>.kconfig</c> value's type, as libbpf's <c>btf__align_of</c>: a number's size, and an array's element's.</summary>
    private static int AlignOf(IBtfType type) => type is IBtfArray array ? AlignOf(Strip(array.ElementType)!) : Math.Min(SizeOf(type), 8);

    private static void Encode(string name, IBtfType type, string value, byte[] into)
    {
        // A tristate is y, n or m: a bool is y or not, libbpf_tristate is n=0, y=1, m=2, and a char is the letter.
        if (type is IBtfInt { IsBool: true })
        {
            into[0] = (byte)(value == "y" ? 1 : 0);
            return;
        }

        if (type is IBtfEnum && type.Name == "libbpf_tristate")
        {
            WriteNumber(into, value switch { "y" => 1UL, "m" => 2UL, _ => 0UL });
            return;
        }

        if (type is IBtfArray)
        {
            var text = Encoding.UTF8.GetBytes(value.Trim('"'));
            text.AsSpan(0, Math.Min(text.Length, into.Length - 1)).CopyTo(into);
            return;
        }

        if (into.Length == 1 && value is "y" or "n" or "m")
        {
            into[0] = (byte)value[0];
            return;
        }

        var number = value switch
        {
            "y" => 1UL,
            "n" or "m" => 0UL,
            _ when value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) => ulong.Parse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            _ when long.TryParse(value, CultureInfo.InvariantCulture, out var signed) => unchecked((ulong)signed),
            _ => throw new InvalidOperationException($"the configuration value of '{name}' is '{value}', which is not a number."),
        };
        WriteNumber(into, number);
    }

    private static void WriteNumber(byte[] into, ulong value)
    {
        Span<byte> little = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(little, value);
        little[..Math.Min(into.Length, 8)].CopyTo(into);
    }

    private static IBtfType? Strip(IBtfType? type)
    {
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; break;
                case IBtfQualifier qualifier: type = qualifier.Target; break;
                default: return type;
            }
        }
    }

    private static int SizeOf(IBtfType type) => type switch
    {
        IBtfInt i => (int)i.SizeBytes,
        IBtfEnum e => (int)e.SizeBytes,
        IBtfArray a => (int)a.Length * SizeOf(Strip(a.ElementType)!),
        _ => throw new InvalidOperationException($"a .kconfig value of BTF kind {type.Kind} is not supported: use bool, a tristate, a number or a char array."),
    };

    /// <summary>BPF_FUNC_get_attach_cookie.</summary>
    private const int GetAttachCookie = 174;

    /// <summary>
    /// What <c>LINUX_HAS_BPF_COOKIE</c> says: a program may ask for its attach cookie, and a perf-event link gives it one. Found by asking the
    /// kernel, as libbpf's <c>FEAT_BPF_COOKIE</c> is, and not from its version (5.15 upstream): a distribution's older kernel may have them.
    /// The USDT attachments, which pass the cookie the program then asks for, go by the same answer.
    /// </summary>
    internal static bool HasBpfCookie =>
        KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.PerfLinkCookie)
        && KernelFeatures.Running.HasHelper(BpfProgType.Kprobe, GetAttachCookie);

    /// <summary>KERNEL_VERSION(major, minor, patch) of the running kernel; Ubuntu's signature file has the upstream version where uname does not.</summary>
    private static int KernelVersionCode()
    {
        var release = File.Exists("/proc/version_signature")
            ? File.ReadAllText("/proc/version_signature").Trim().Split(' ')[^1]
            : File.ReadAllText("/proc/sys/kernel/osrelease").Trim();
        var parts = release.Split('.', '-', '+');
        int Part(int i) => i < parts.Length && int.TryParse(parts[i], out var n) ? n : 0;
        return (Part(0) << 16) + (Part(1) << 8) + Math.Min(Part(2), 255);
    }

    private static Dictionary<string, string> ReadKernelConfig()
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var release = File.ReadAllText("/proc/sys/kernel/osrelease").Trim();
        using var reader = File.Exists("/proc/config.gz")
            ? new StreamReader(new GZipStream(File.OpenRead("/proc/config.gz"), CompressionMode.Decompress))
            : File.Exists($"/boot/config-{release}") ? new StreamReader(File.OpenRead($"/boot/config-{release}")) : null;
        while (reader?.ReadLine() is { } line)
        {
            var equals = line.IndexOf('=');
            if (equals > 0 && line.StartsWith("CONFIG_", StringComparison.Ordinal))
                values[line[..equals]] = line[(equals + 1)..];
        }

        return values;
    }
}
