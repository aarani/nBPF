using Nbpf.Tool.Kernels;
using Nbpf.Tool.Qemu;

namespace Nbpf.Tool.Run;

/// <summary>What the command line asked for.</summary>
internal sealed record RunOptions
{
    public List<string> Inputs { get; } = [];

    /// <summary><c>all</c>, <c>target</c>, or a list; null for the command's default.</summary>
    public string? Kernels { get; set; }

    public GuestArchitecture? Architecture { get; set; }

    public Version? TargetKernel { get; set; }

    public string Configuration { get; set; } = "Release";

    public string? Filter { get; set; }

    public bool Verify { get; set; } = true;

    public bool Tests { get; set; } = true;

    public List<(string Name, string Value)> Environment { get; } = [];

    public List<string> Includes { get; } = [];

    public List<string> Modules { get; } = [];

    public List<string> ImaPolicy { get; } = [];

    public int MemoryMiB { get; set; } = 2048;

    public int? Cpus { get; set; }

    public TimeSpan? Timeout { get; set; }

    public string? ResultsDirectory { get; set; }

    public bool Offline { get; set; }

    public string? Registry { get; set; }

    public string? KernelDirectory { get; set; }

    /// <summary>The registry the guest's image is published in, when named.</summary>
    public string? GuestRegistry { get; set; }

    /// <summary>A tar of a root file system to boot instead of the published image.</summary>
    public string? GuestRoot { get; set; }

    public Accelerator? Accelerator { get; set; }

    public string? Qemu { get; set; }

    /// <summary>Print what would be booted and run, and stop.</summary>
    public bool Plan { get; set; }

    /// <summary>Print what the guest prints as it arrives.</summary>
    public bool Verbose { get; set; }
}
