using Nbpf.Kernel;

// Two objects that would be written to one file (NBPF3007): the names differ only in case, which Windows and macOS ignore.
namespace Nbpf.Compiler.NegativeFixtures.SameNames.One
{
    [BpfObject]
    public static class Twin
    {
        [Xdp]
        public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
    }
}

namespace Nbpf.Compiler.NegativeFixtures.SameNames.Two
{
    [BpfObject]
    public static class TWIN
    {
        [Xdp]
        public static XdpAction Drop(XdpContext ctx) => XdpAction.Drop;
    }

    [BpfObject]
    public static class Single
    {
        [Xdp]
        public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
    }
}
