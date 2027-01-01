namespace Nbpf.Extensions.Hosting;

/// <summary>
/// Why the host could not start an object: a value of the options that is wrong, or something the options asked for that failed. A refusal by the verifier is
/// not one of these: it comes out as the loader throws it (<see cref="Nbpf.Core.Native.BpfVerifierException"/>).
/// </summary>
public sealed class BpfStartException : InvalidOperationException
{
    /// <summary>
    /// The configuration key that holds the value, such as <c>Firewall:Programs:Filter:Interface</c>; for an object with no configuration section, the
    /// option's path under the object's name.
    /// </summary>
    public string ConfigurationKey { get; }

    public BpfStartException(string configurationKey, string reason, Exception? inner = null)
        : base($"{configurationKey}: {reason}", inner) => ConfigurationKey = configurationKey;
}
