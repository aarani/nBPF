using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// A map taken from a map of maps is of a type that cannot be a map. No field declares it, so the statement that uses it is marked. Markers work as in
/// <see cref="Restrictions"/>.
/// </summary>
[BpfObject]
public static partial class InnerMapMisuse
{
    [Xdp]
    public static XdpAction WideKeys(XdpContext ctx)
    {
        InnerMap<ArrayMap<ulong, ulong>> inner = default;
        return inner.IsNull || inner.Map.Lookup(1).IsNull ? XdpAction.Pass : XdpAction.Drop; // error NBPF2006
    }
}
