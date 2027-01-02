using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nbpf.Tool.Guest;

/// <summary>What the guest is to do, written into its initramfs as <c>/nbpf/job.json</c>.</summary>
internal sealed class Job
{
    /// <summary>Where a step leaves files for the host.</summary>
    public const string Results = "/nbpf/results";

    /// <summary>Set for every step.</summary>
    public Dictionary<string, string> Environment { get; set; } = [];

    /// <summary>Kernel modules to load before the first step.</summary>
    public List<string> Modules { get; set; } = [];

    /// <summary>Lines of an IMA policy, written before the first step. A kernel takes one policy for as long as it runs, which only a machine of its own can give.</summary>
    public List<string> ImaPolicy { get; set; } = [];

    public List<JobStep> Steps { get; set; } = [];

    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, JobJson.Default.Job);

    public static Job FromBytes(byte[] json) =>
        JsonSerializer.Deserialize(json, JobJson.Default.Job) ?? throw new ToolException("The job file is empty.");
}

/// <summary>A command the guest runs.</summary>
internal sealed class JobStep
{
    public string Name { get; set; } = "";

    public string WorkingDirectory { get; set; } = "/";

    /// <summary>The program and its arguments.</summary>
    public List<string> Command { get; set; } = [];
}

[JsonSerializable(typeof(Job))]
internal sealed partial class JobJson : JsonSerializerContext;
