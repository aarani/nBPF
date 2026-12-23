using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A node that points to its own type.</summary>
public unsafe struct ListNode
{
    public ListNode* Next;
    public ulong Visits;
}

/// <summary>Two structures that point at each other.</summary>
public unsafe struct Parent
{
    public Child* First;
}

public unsafe struct Child
{
    public Parent* Owner;
}

/// <summary>Map values whose types lead back to themselves through pointers, so the object's BTF has cycles.</summary>
[BpfObject]
public static partial class LinkedNodes
{
    [MaxEntries(1)] static HashMap<uint, ListNode> nodes;
    [MaxEntries(1)] static HashMap<uint, Parent> parents;

    [Xdp]
    public static XdpAction Visit(XdpContext ctx)
    {
        uint key = 0;
        var node = nodes.Lookup(key);
        if (!node.IsNull)
            Atomic.Add(ref node.Value.Visits, 1);
        return parents.Lookup(key).IsNull ? XdpAction.Pass : XdpAction.Drop;
    }
}
