using Nbpf.Kernel;

namespace Playground.Kernel;

/// <summary>
/// Watches KVM from the host: how often each vCPU thread leaves its guest, how long it runs the guest in between, and a
/// histogram of those times. It hangs off KVM's own tracepoints (<c>kvm:kvm_entry</c>, <c>kvm:kvm_exit</c> and
/// <c>kvm:kvm_userspace_exit</c>), so it works on any host that runs virtual machines (QEMU, Firecracker, cloud-hypervisor,
/// libvirt) and needs nothing from the guests.
///
/// A vCPU is a thread of the VMM, so a thread id identifies one. <c>kvm_entry</c> is the host handing the CPU to the guest and
/// <c>kvm_exit</c> the guest handing it back, so the time between them is time spent in the guest.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class Hypervisor
{
    /// <summary>Thread id to the <c>ktime</c> of its last <c>kvm_entry</c>.</summary>
    [MaxEntries(4096)] static HashMap<uint, ulong> enteredAt;

    /// <summary>Thread id to how many times it left the guest.</summary>
    [MaxEntries(4096)] static HashMap<uint, ulong> exits;

    /// <summary>Thread id to the nanoseconds it has spent in the guest.</summary>
    [MaxEntries(4096)] static HashMap<uint, ulong> guestNanos;

    /// <summary>Thread id to how many exits went on to the VMM in userspace (MMIO, port I/O, and so on) rather than being handled in the kernel.</summary>
    [MaxEntries(4096)] static HashMap<uint, ulong> userspaceExits;

    /// <summary>Bucket n counts guest runs of at least 2^n and less than 2^(n+1) nanoseconds.</summary>
    [MaxEntries(40)] static ArrayMap<uint, ulong> runLength;

    [Tracepoint("kvm", "kvm_entry")]
    public static int Entry(TracepointContext ctx)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var now = Bpf.KtimeGetNs();
        enteredAt.Update(tid, now);
        return 0;
    }

    [Tracepoint("kvm", "kvm_exit")]
    public static int Exit(TracepointContext ctx)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var now = Bpf.KtimeGetNs();

        var since = enteredAt.Lookup(tid);
        if (since.IsNull) return 0; // the exit of a guest run that began before this program was attached
        var ran = now - since.Value;
        enteredAt.Delete(tid);

        // A map cannot be passed to a helper method, so the add-or-insert is written out where it is used.
        var count = exits.Lookup(tid);
        if (count.IsNull) exits.Update(tid, 1UL);
        else Atomic.Add(ref count.Value, 1);

        var total = guestNanos.Lookup(tid);
        if (total.IsNull) guestNanos.Update(tid, ran);
        else Atomic.Add(ref total.Value, ran);

        // floor(log2(ran)), by a loop that halves it: at most 40 rounds, so at most 2^40 ns (about 18 minutes), the last bucket's floor.
        uint bucket = 0;
        var rest = ran;
        for (uint i = 0; i < 39; i++)
        {
            if (rest <= 1) break;
            rest >>= 1;
            bucket++;
        }

        var slot = runLength.Lookup(bucket);
        if (!slot.IsNull) Atomic.Add(ref slot.Value, 1);
        return 0;
    }

    [Tracepoint("kvm", "kvm_userspace_exit")]
    public static int UserspaceExit(TracepointContext ctx)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var count = userspaceExits.Lookup(tid);
        if (count.IsNull) userspaceExits.Update(tid, 1UL);
        else Atomic.Add(ref count.Value, 1);
        return 0;
    }
}
