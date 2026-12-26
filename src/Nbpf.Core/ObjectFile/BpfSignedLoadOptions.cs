namespace Nbpf.Core.ObjectFile;

/// <summary>Options for <see cref="BpfObject.LoadSigned(byte[], BpfSignedLoadOptions?)"/>.</summary>
/// <remarks>There are none of <see cref="BpfLoadOptions"/>' here: what a signed loader makes is what was signed, so constants cannot be set at load.</remarks>
public sealed class BpfSignedLoadOptions
{
    /// <summary>
    /// The keyring the kernel looks in for the certificate that verifies the signature (<c>BPF_PROG_LOAD</c>'s <c>keyring_id</c>):
    /// <list type="bullet">
    /// <item>0, the default: the keys built into the kernel;</item>
    /// <item>1 (<c>VERIFY_USE_SECONDARY_KEYRING</c>): the built-in keys and those added under them, such as machine owner keys;</item>
    /// <item>2 (<c>VERIFY_USE_PLATFORM_KEYRING</c>): the firmware's keys;</item>
    /// <item>-9 (<c>KEY_SPEC_BPF_KEYRING</c>, Linux 7.4): the <c>.bpf</c> keyring, provisioned at boot;</item>
    /// <item>any other: a keyring of the caller's, by its serial, or -3 (<c>KEY_SPEC_SESSION_KEYRING</c>) for the session's.</item>
    /// </list>
    /// </summary>
    public int KeyringId { get; init; }
}
