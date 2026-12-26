using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// The BTF of one loaded kernel module, split from the kernel's. <paramref name="Fd"/> is what <c>attach_btf_obj_fd</c>, a kfunc call's <c>fd_array</c> and
/// <c>value_type_btf_obj_fd</c> name the module by; <paramref name="Handle"/> owns it, and is null where nothing does (a test's).
/// </summary>
internal sealed record ModuleBtf(string Name, IBtfTypeGraph Btf, int Fd, BpfBtfHandle? Handle = null);

/// <summary>The modules' BTF, or why there is none to look in; <paramref name="NeedsNewerKernel"/> where that is the kernel's release.</summary>
internal readonly record struct ModuleBtfs(IReadOnlyList<ModuleBtf> Modules, string? Unavailable, bool NeedsNewerKernel = false);

/// <summary>
/// The types of the running kernel as one load looks them up, as libbpf does: the kernel's own BTF, and then that of each loaded module, read once, when
/// something is first looked for that the kernel's has not. Disposing closes the modules' fds; what was loaded with them keeps its own hold on the module.
/// </summary>
internal sealed class KernelTypes : IDisposable
{
    private const int EPERM = 1, ENOENT = 2;

    /// <summary>The release from which the kernel says which module a BTF object is of, and takes it for a program's target.</summary>
    internal const string ModulesSince = "5.11";

    private readonly Lazy<IBtfTypeGraph> _vmlinux;
    private readonly Func<IBtfTypeGraph, ModuleBtfs> _readModules;
    private ModuleBtfs? _modules;

    internal KernelTypes(Func<IBtfTypeGraph> vmlinux, Func<IBtfTypeGraph, ModuleBtfs> readModules)
    {
        _vmlinux = new(vmlinux);
        _readModules = readModules;
    }

    /// <summary>The running kernel's, as <paramref name="features"/> says it is.</summary>
    internal static KernelTypes Running(IKernelFeatures features) => new(TracingAttachment.LoadKernelBtf, vmlinux => ReadLoadedModules(vmlinux, features));

    /// <summary>The kernel's own BTF.</summary>
    internal IBtfTypeGraph Vmlinux => _vmlinux.Value;

    /// <summary>The loaded modules that have BTF, in the order of their BTF objects' ids.</summary>
    internal IReadOnlyList<ModuleBtf> Modules => Read().Modules;

    /// <summary>Whether the kernel is too old for any module's BTF to be found (<see cref="ModulesSince"/>).</summary>
    internal bool ModulesNeedNewerKernel => Read().NeedsNewerKernel;

    /// <summary>The end of a message about something that is in neither the kernel's BTF nor a module's: what was looked in, or why the modules were not.</summary>
    internal string ModulesSearched => Read().Unavailable is { } why
        ? $"The modules' BTF was not searched: {why}."
        : "No loaded module's BTF has it either (a module has to be loaded, and built with CONFIG_DEBUG_INFO_BTF_MODULES, to be found).";

    /// <summary>The first type of the name and kind: the kernel's, or else a module's own (libbpf's <c>find_ksym_btf_id</c>). Null when none has it.</summary>
    internal (IBtfType Type, ModuleBtf? Module)? Find(string name, BtfKind kind)
    {
        if (Vmlinux.Find(name, kind) is { } found)
            return (found, null);
        return FindInModules(name, kind);
    }

    /// <summary>The first module's own type of the name and kind.</summary>
    internal (IBtfType Type, ModuleBtf? Module)? FindInModules(string name, BtfKind kind)
    {
        foreach (var module in Modules)
        {
            if (module.Btf.FindOwn(name, kind) is { } own)
                return (own, module);
        }

        return null;
    }

    private ModuleBtfs Read() => _modules ??= _readModules(Vmlinux);

    /// <summary>libbpf's <c>load_module_btfs</c>: every BTF object of the kernel's that is a module's.</summary>
    private static ModuleBtfs ReadLoadedModules(IBtfTypeGraph vmlinux, IKernelFeatures features)
    {
        const string Privilege = "listing the kernel's BTF objects needs CAP_SYS_ADMIN";
        if (!features.HasAttachFeature(BpfAttachFeature.ModuleBtf))
            return new([], $"the kernel does not say which module a BTF object is of, which needs Linux {ModulesSince}", NeedsNewerKernel: true);

        var modules = new List<ModuleBtf>();
        try
        {
            Span<byte> name = stackalloc byte[64];
            uint id = 0;
            while (true)
            {
                int next = BpfSyscall.TryGetNextBtfId(id, out id);
                if (next == -ENOENT)
                    return new(modules, null);
                if (next == -EPERM)
                    return new([], Privilege);
                if (next < 0)
                    throw BpfSyscall.TranslateError(-next, "BPF_BTF_GET_NEXT_ID");

                int fd = BpfSyscall.TryGetBtfFdById(id);
                if (fd == -ENOENT) // the module was unloaded in between
                    continue;
                if (fd == -EPERM)
                    return new([], Privilege);
                if (fd < 0)
                    throw BpfSyscall.TranslateError(-fd, "BPF_BTF_GET_FD_BY_ID");

                var handle = new BpfBtfHandle();
                handle.SetFd(fd);
                var keep = false;
                try
                {
                    // Twice: for the name and the size, then for the data.
                    name.Clear();
                    Check(BpfSyscall.TryGetBtfInfo(handle, [], name, out var size, out var kernel));
                    var end = name.IndexOf((byte)0);
                    var module = Encoding.UTF8.GetString(name[..(end < 0 ? name.Length : end)]);
                    if (!kernel || module == "vmlinux")
                        continue;

                    var data = new byte[size];
                    Check(BpfSyscall.TryGetBtfInfo(handle, data, name, out _, out _));
                    modules.Add(new ModuleBtf(module, BtfReader.ReadSplit(data, vmlinux), fd, handle));
                    keep = true;
                }
                finally
                {
                    if (!keep)
                        handle.Dispose();
                }
            }
        }
        catch
        {
            foreach (var module in modules)
                module.Handle?.Dispose();
            throw;
        }

        static void Check(int result)
        {
            if (result < 0)
                throw BpfSyscall.TranslateError(-result, "BPF_OBJ_GET_INFO_BY_FD (BTF)");
        }
    }

    /// <summary>
    /// Leaves the module's BTF open past this, for the caller to close: what is made with it later needs it (a struct_ops map). Null where it is the caller's
    /// already, or nothing owns it.
    /// </summary>
    internal BpfBtfHandle? Keep(ModuleBtf module) => module.Handle is { } handle && _kept.Add(handle) ? handle : null;

    private readonly HashSet<BpfBtfHandle> _kept = [];

    public void Dispose()
    {
        foreach (var module in _modules?.Modules ?? [])
            if (module.Handle is { } handle && !_kept.Contains(handle))
                handle.Dispose();
    }
}
