using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// An attached program. One that is held by a bpf_link can be pinned (<see cref="Pin"/>), so that it stays attached after this process has gone;
/// the other mechanisms have no object to pin, and <see cref="Pin"/> says what holds them instead.
/// </summary>
public abstract partial class BpfAttachment : IDisposable
{
    // Only the attachments of this library derive from it.
    internal BpfAttachment() { }

    /// <summary>
    /// The kernel's id of the program this attachment put where it is; 0 for a struct_ops registration, which is of several, and where the kernel would not
    /// say (a process without <c>CAP_BPF</c> before Linux 5.19, with unprivileged BPF disabled).
    /// </summary>
    public uint ProgramId { get; internal set; }

    /// <summary>Where a fallback taken after attaching (a replace or a detach without the kernel's check) is reported.</summary>
    internal Action<BpfFallback>? OnFallback { get; set; }

    internal void Report(BpfFallbackKind kind, string? subject, string message) => OnFallback?.Invoke(new BpfFallback(kind, subject, message));

    /// <summary>The link that holds the program, or null when the mechanism is not a bpf_link.</summary>
    internal abstract BpfLinkHandle? LinkHandle { get; }

    /// <summary>Why there is nothing to pin, for the mechanisms that are not links.</summary>
    private protected abstract string WhyNotPinnable { get; }

    /// <summary>Where <see cref="Pin"/> pinned the link, or null.</summary>
    public string? PinnedPath { get; private set; }

    /// <summary>
    /// True when the kernel detaches the program as this process exits (a bpf_link or a perf event that only this process holds); false for a pinned
    /// link and for the mechanisms that belong to what they are attached to.
    /// </summary>
    public virtual bool DetachesOnProcessExit => PinnedPath is null;

    /// <summary>
    /// Pins the attachment's link at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>): the program then stays attached however
    /// this process ends, and <see cref="Dispose"/> only gives up this process's hold. <see cref="BpfLink.Open"/> opens it again, and removing the pin
    /// (<see cref="Unpin"/>, <see cref="BpfFs.Unpin"/>) once nothing else holds the link detaches it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The attachment is not a link, or is pinned already.</exception>
    public void Pin(string path)
    {
        var link = LinkHandle ?? throw new InvalidOperationException(WhyNotPinnable);
        if (PinnedPath is not null)
            throw new InvalidOperationException($"This attachment is pinned at '{PinnedPath}' already.");
        PinnedPath = BpfFs.Pin(link, path);
    }

    /// <summary>Removes the pin <see cref="Pin"/> made. The program stays attached while this object, or another holder, keeps the link.</summary>
    /// <exception cref="InvalidOperationException">The attachment was not pinned through this object.</exception>
    public void Unpin()
    {
        if (PinnedPath is null)
            throw new InvalidOperationException("This attachment was not pinned through this object; use BpfFs.Unpin with the pin's path.");
        BpfFs.Unpin(PinnedPath);
        PinnedPath = null;
    }

    /// <summary>
    /// Puts <paramref name="program"/> where the attachment's program is, in one step: every event runs the one or the other, none goes by
    /// unhandled. A bpf_link does this with BPF_LINK_UPDATE (Linux 5.7); XDP, tc and cgroup attachments that are no link replace theirs in their
    /// own way. The program must be of the kind the attachment takes.
    /// </summary>
    /// <exception cref="InvalidOperationException">The attachment keeps its program: attach the new one, then dispose this.</exception>
    public virtual void Update(BpfProgram program)
    {
        var link = LinkHandle ?? throw new InvalidOperationException(
            "This attachment keeps its program: attach the new program, then dispose this attachment.");
        LinkUpdate.Apply(link, program, expected: null);
        ProgramId = AttachmentOrigin.IdOf(program);
    }

    /// <summary>Gives up this process's hold of the attachment, which detaches it unless it is pinned.</summary>
    public abstract void Dispose();
}
