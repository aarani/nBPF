using Nbpf.Btf;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// The program types that trace or hook into the kernel: the section each attribute puts a program in (libbpf's names, which the loader reads) and the values the
/// verifier lets it return.
/// </summary>
internal static class TracingProgramTypes
{
    /// <summary>The kind and section of a program marked with one of these attributes, or null for any other attribute.</summary>
    internal static (ProgramKind Kind, string Section)? Of(ClrAttribute attribute)
    {
        string Text() => attribute.FixedArguments[0].Value as string ?? "";
        string Sleeps() => attribute.NamedArguments.FirstOrDefault(n => n.Name == "Sleepable").Value is true ? ".s" : "";
        bool Writable() => attribute.NamedArguments.FirstOrDefault(n => n.Name == "Writable").Value is true;
        return attribute.TypeName switch
        {
            "Nbpf.Kernel.RawTracepointAttribute" when Writable() => (ProgramKind.RawTracepointWritable, $"raw_tp.w/{Text()}"),
            "Nbpf.Kernel.RawTracepointAttribute" => (ProgramKind.RawTracepoint, $"raw_tp/{Text()}"),
            "Nbpf.Kernel.BtfTracepointAttribute" => (ProgramKind.BtfTracepoint, $"tp_btf/{Text()}"),
            "Nbpf.Kernel.FmodRetAttribute" => (ProgramKind.FmodRet, $"fmod_ret{Sleeps()}/{Text()}"),
            "Nbpf.Kernel.LsmAttribute" => (ProgramKind.Lsm, $"lsm{Sleeps()}/{Text()}"),
            "Nbpf.Kernel.LsmCgroupAttribute" => (ProgramKind.LsmCgroup, $"lsm_cgroup/{Text()}"),
            "Nbpf.Kernel.IteratorAttribute" => (ProgramKind.Iterator, $"iter{Sleeps()}/{Text()}"),
            "Nbpf.Kernel.SyscallAttribute" => (ProgramKind.Syscall, "syscall"),
            "Nbpf.Kernel.PerfEventAttribute" => (ProgramKind.PerfEvent, "perf_event"),
            _ => null,
        };
    }

    /// <summary>The release that added this kind of program, where it is newer than what compiled programs require anyway (5.15); else null.</summary>
    internal static Helpers.KernelVersion? Since(ProgramInfo program) => program.Kind switch
    {
        ProgramKind.LsmCgroup => new Helpers.KernelVersion(6, 0),
        ProgramKind.Netkit => new Helpers.KernelVersion(6, 7),
        ProgramKind.StructOps when program.Slot!.Structure == "sched_ext_ops" => new Helpers.KernelVersion(6, 12),
        _ => null,
    };

    /// <summary>The values the verifier lets this program return, or null where it takes any.</summary>
    internal static ReturnRange? Returns(ProgramInfo program)
    {
        switch (program.Kind)
        {
            case ProgramKind.Iterator:
                return new ReturnRange(0, 1);
            case ProgramKind.Lsm or ProgramKind.LsmCgroup:
            {
                var hook = ProgramParameters.Function(program);
                var found = KernelPrototypes.Find("bpf_lsm_" + hook);
                if (found.Count == 0)
                    return null;
                var returnsNothing = KernelPrototypes.Strip(found[0].Proto.ReturnType) is null;
                if (program.Kind == ProgramKind.LsmCgroup)
                    return returnsNothing ? new ReturnRange(1, 1) : new ReturnRange(0, 1);
                return returnsNothing ? null : LsmHooks.Bool.Contains(hook) ? new ReturnRange(0, 1) : new ReturnRange(-4095, 0);
            }

            default:
                return null;
        }
    }
}
