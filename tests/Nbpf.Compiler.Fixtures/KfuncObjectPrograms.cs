using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>An object of a list. The link is not first, so that going to and from it takes arithmetic.</summary>
public struct Item
{
    public ulong Value;
    public BpfListNode Link;
}

/// <summary>An object of a tree.</summary>
public struct TreeItem
{
    public ulong Key;
    public BpfRbNode Node;
}

/// <summary>A reference counted object.</summary>
public struct Counted
{
    public BpfRefcount References;
    public ulong Value;
}

/// <summary>A map value that holds a list and a tree, and their lock.</summary>
public struct Containers
{
    public BpfSpinLock Lock;
    public BpfListHead<Item> Items;
    public BpfRbRoot<TreeItem> Tree;
}

/// <summary>
/// Allocated objects (6.2 to 6.8): put in a list and taken out, ordered in a tree by a method of the program's, and reference counted.
/// Slots of <c>seen</c>: 0 the value popped from the front, 1 from the back, 2 the least key of the tree,
/// 5 whether a second reference was given.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KfuncObjects
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, Containers> states;

    private static bool Less(ref TreeItem a, ref TreeItem b) => a.Key < b.Key;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Lists(SkBuffContext skb)
    {
        var state = states.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;
        ref var s = ref state.Value;

        var a = Kfuncs.BpfObjNew<Item>();
        if (a.IsNull)
            return TcAction.Ok;
        a.Value.Value = 7;
        var b = Kfuncs.BpfObjNew<Item>();
        if (b.IsNull)
        {
            Kfuncs.BpfObjDrop(a);
            return TcAction.Ok;
        }

        b.Value.Value = 9;
        Bpf.SpinLock(ref s.Lock);
        Kfuncs.BpfListPushFront(ref s.Items, a);
        Kfuncs.BpfListPushBack(ref s.Items, b);
        var first = Kfuncs.BpfListPopFront(ref s.Items);
        var last = Kfuncs.BpfListPopBack(ref s.Items);
        Bpf.SpinUnlock(ref s.Lock);
        if (!first.IsNull)
        {
            Store(0, first.Value.Value);
            Kfuncs.BpfObjDrop(first);
        }

        if (!last.IsNull)
        {
            Store(1, last.Value.Value);
            Kfuncs.BpfObjDrop(last);
        }

        return TcAction.Ok;
    }

    private static void Add(ref Containers s, ulong key)
    {
        var item = Kfuncs.BpfObjNew<TreeItem>();
        if (item.IsNull)
            return;
        item.Value.Key = key;
        Bpf.SpinLock(ref s.Lock);
        Kfuncs.BpfRbtreeAdd(ref s.Tree, item, Less);
        Bpf.SpinUnlock(ref s.Lock);
    }

    [Tc]
    public static TcAction Tree(SkBuffContext skb)
    {
        var state = states.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;
        ref var s = ref state.Value;

        Add(ref s, 5);
        Add(ref s, 3);
        Add(ref s, 8);
        Bpf.SpinLock(ref s.Lock);
        var least = Kfuncs.BpfRbtreeFirst(ref s.Tree);
        if (least.IsNull)
        {
            Bpf.SpinUnlock(ref s.Lock);
            return TcAction.Ok;
        }

        var removed = Kfuncs.BpfRbtreeRemove(ref s.Tree, least);
        Bpf.SpinUnlock(ref s.Lock);
        if (!removed.IsNull)
        {
            Store(2, removed.Value.Key);
            Kfuncs.BpfObjDrop(removed);
        }

        return TcAction.Ok;
    }

    [Tc]
    public static TcAction References(SkBuffContext skb)
    {
        var counted = Kfuncs.BpfObjNew<Counted>();
        if (counted.IsNull)
            return TcAction.Ok;
        var again = Kfuncs.BpfRefcountAcquire(counted);
        if (!again.IsNull)
        {
            Store(5, 1);
            Kfuncs.BpfObjDrop(again);
        }

        Kfuncs.BpfObjDrop(counted);
        return TcAction.Ok;
    }
}

/// <summary>
/// Looking at a list and a tree without taking anything out (<c>bpf_list_front</c> and the rest, 6.16). Slots of <c>seen</c>: 0 the front, 1 the back, 2 the root's
/// key, 3 the key on its left, 4 on its right.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class LatestKfuncs
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, Containers> states;

    private static bool Less(ref TreeItem a, ref TreeItem b) => a.Key < b.Key;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    private static void Add(ref Containers s, ulong key)
    {
        var item = Kfuncs.BpfObjNew<TreeItem>();
        if (!item.IsNull)
        {
            item.Value.Key = key;
            Bpf.SpinLock(ref s.Lock);
            Kfuncs.BpfRbtreeAdd(ref s.Tree, item, Less);
            Bpf.SpinUnlock(ref s.Lock);
        }

        var link = Kfuncs.BpfObjNew<Item>();
        if (!link.IsNull)
        {
            link.Value.Value = key;
            Bpf.SpinLock(ref s.Lock);
            Kfuncs.BpfListPushBack(ref s.Items, link);
            Bpf.SpinUnlock(ref s.Lock);
        }
    }

    [Tc]
    public static TcAction Look(SkBuffContext skb)
    {
        var state = states.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;
        ref var s = ref state.Value;

        Add(ref s, 5);
        Add(ref s, 3);
        Add(ref s, 8);

        ulong front = 0, back = 0, root = 0, left = 0, right = 0;
        Bpf.SpinLock(ref s.Lock);
        var first = Kfuncs.BpfListFront(ref s.Items);
        if (!first.IsNull)
            front = first.Value.Value;
        var last = Kfuncs.BpfListBack(ref s.Items);
        if (!last.IsNull)
            back = last.Value.Value;
        var top = Kfuncs.BpfRbtreeRoot(ref s.Tree);
        if (!top.IsNull)
        {
            root = top.Value.Key;
            var smaller = Kfuncs.BpfRbtreeLeft(ref s.Tree, top);
            if (!smaller.IsNull)
                left = smaller.Value.Key;
            var larger = Kfuncs.BpfRbtreeRight(ref s.Tree, top);
            if (!larger.IsNull)
                right = larger.Value.Key;
        }

        Bpf.SpinUnlock(ref s.Lock);
        Store(0, front);
        Store(1, back);
        Store(2, root);
        Store(3, left);
        Store(4, right);
        return TcAction.Ok;
    }
}
