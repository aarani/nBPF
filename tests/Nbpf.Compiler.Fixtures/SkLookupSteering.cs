using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What <c>bpf_sk_assign</c> answered to an <c>sk_lookup</c> program, by what it was asked.</summary>
public struct SelectAnswers
{
    /// <summary>Selecting the listener where nothing was selected.</summary>
    public long First;

    /// <summary>Selecting it again with no flag: <c>-EEXIST</c>.</summary>
    public long Again;

    /// <summary>Selecting it again with <c>Replace</c> and <c>NoReuseport</c>.</summary>
    public long Replaced;

    /// <summary>Clearing the selection with a null socket: with <c>default</c>, and with what a lookup of an empty slot gave, unchecked.</summary>
    public long Cleared, ClearedByLookup;

    /// <summary>How many of the two clearings left the context with no socket.</summary>
    public ulong LeftNone;
}

/// <summary>
/// An <c>sk_lookup</c> program that has connections to port 443, where nothing listens, accepted by the listener the host put into <c>listeners</c> (the
/// kernel test's <c>KernelSkAssignTests</c>). For port 8443 it selects the listener and then takes the selection back, so those are refused.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SkLookupSteering
{
    private const uint SteeredPort = 443, ClearedPort = 8443;

    /// <summary>Slot 0 is the listener; slot 1 stays empty.</summary>
    [MaxEntries(2)] static SockMap listeners;
    [MaxEntries(1)] static ArrayMap<uint, SelectAnswers> answers;

    [SkLookup]
    public static SkAction Steer(SkLookupContext ctx)
    {
        var port = ctx.LocalPort;
        if (port != SteeredPort && port != ClearedPort)
            return SkAction.Pass;

        var found = answers.Lookup(0);
        if (found.IsNull)
            return SkAction.Pass;

        var listener = listeners.Lookup(0);
        if (listener.IsNull)
            return SkAction.Pass;

        ref var answer = ref found.Value;
        answer.First = Bpf.SkAssign(ctx, listener, default);
        answer.Again = Bpf.SkAssign(ctx, listener, default);
        answer.Replaced = Bpf.SkAssign(ctx, listener, SkAssignFlags.Replace | SkAssignFlags.NoReuseport);

        if (port == ClearedPort)
        {
            answer.Cleared = Bpf.SkAssign(ctx, default, SkAssignFlags.Replace);
            if (ctx.Sk.IsNull)
                answer.LeftNone++;

            Bpf.SkAssign(ctx, listener, default);
            var none = listeners.Lookup(1);
            answer.ClearedByLookup = Bpf.SkAssign(ctx, none, SkAssignFlags.Replace);
            if (ctx.Sk.IsNull)
                answer.LeftNone++;
            if (!none.IsNull)
                Bpf.SkRelease(none);
        }

        Bpf.SkRelease(listener);
        return SkAction.Pass;
    }
}
