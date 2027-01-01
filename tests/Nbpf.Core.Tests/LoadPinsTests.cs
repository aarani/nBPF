using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>What pinning decides without the kernel: where a load pins a map, and what an opened pin's fd is taken for.</summary>
public class LoadPinsTests
{
    private const string Root = "/sys/fs/bpf/app";

    private static BpfMapSpec PinnedByName(string name) =>
        new(name, BpfMapType.Array, 4, 8, 1, 0, InitialValue: null, Freeze: false, PinByName: true);

    [LinuxFact]
    public void A_map_pinned_by_name_goes_in_the_pin_root()
    {
        var pins = new LoadPins(new BpfLoadOptions { PinRootPath = Root });

        Assert.Equal($"{Root}/counts", pins.PathOf(PinnedByName("counts")));
        Assert.Null(pins.PathOf(PinnedByName("counts") with { PinByName = false }));
        Assert.Equal($"{BpfFs.DefaultPath}/counts", new LoadPins(null).PathOf(PinnedByName("counts")));
    }

    [Theory]
    [InlineData("../escaped")]
    [InlineData("/etc/escaped")]
    [InlineData("deeper/counts")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    public void A_map_pinned_by_name_whose_name_is_no_file_name_is_refused(string name)
    {
        var pins = new LoadPins(new BpfLoadOptions { PinRootPath = Root });

        var refused = Assert.Throws<InvalidDataException>(() => pins.PathOf(PinnedByName(name)));
        Assert.Equal(new BpfPinFailure(null, name, null), BpfPinFailure.Of(refused));
        Assert.Contains($"'{name}'", refused.Message);
        Assert.Contains("MapPinPaths", refused.Message);
        // Before anything is made.
        Assert.Throws<InvalidDataException>(() => pins.CheckMaps([PinnedByName(name)], hasConfig: false));
    }

    [LinuxFact]
    public void A_path_given_for_such_a_map_is_where_it_goes()
    {
        var pins = new LoadPins(new BpfLoadOptions
        {
            PinRootPath = Root,
            MapPinPaths = new Dictionary<string, string> { ["../escaped"] = $"{Root}/named" },
        });

        Assert.Equal($"{Root}/named", pins.PathOf(PinnedByName("../escaped")));
    }

    [LinuxFact]
    public void A_refused_pin_says_which_it_is()
    {
        var map = new LoadPins(new BpfLoadOptions { MapPinPaths = new Dictionary<string, string> { ["absent"] = $"{Root}/absent" } });
        Assert.Equal(
            new BpfPinFailure($"{Root}/absent", "absent", null),
            BpfPinFailure.Of(Assert.Throws<ArgumentException>(() => map.CheckMaps([], hasConfig: false))));

        var program = new LoadPins(new BpfLoadOptions { ProgramPinPaths = new Dictionary<string, string> { ["absent"] = $"{Root}/absent" } });
        Assert.Equal(
            new BpfPinFailure($"{Root}/absent", null, "absent"),
            BpfPinFailure.Of(Assert.Throws<ArgumentException>(() => program.CheckPrograms([]))));

        var twice = new LoadPins(new BpfLoadOptions { PinRootPath = Root, MapPinPaths = new Dictionary<string, string> { ["b"] = $"{Root}/a" } });
        Assert.Equal(
            new BpfPinFailure($"{Root}/a", null, null),
            BpfPinFailure.Of(Assert.Throws<ArgumentException>(() => twice.CheckMaps([PinnedByName("a"), PinnedByName("b")], hasConfig: false))));

        Assert.Null(BpfPinFailure.Of(new InvalidOperationException()));
    }

    [Theory]
    [InlineData("anon_inode:bpf-map", "bpf-map")]
    [InlineData("anon_inode:[bpf-map]", "bpf-map")]
    [InlineData("anon_inode:bpf_link", "bpf_link")]
    [InlineData("/sys/fs/bpf/counts", "/sys/fs/bpf/counts")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_name_of_an_fd_is_read_from_what_proc_links_it_to(string? target, string? name) =>
        Assert.Equal(name, BpfFs.FdNameOf(target));

    [Fact]
    public void The_name_of_an_fd_says_what_is_pinned()
    {
        Assert.Equal(BpfObjectKind.Map, BpfFs.KindOf("bpf-map"));
        Assert.Equal(BpfObjectKind.Program, BpfFs.KindOf("bpf-prog"));
        Assert.Equal(BpfObjectKind.Link, BpfFs.KindOf("bpf_link"));
        Assert.Equal(BpfObjectKind.Link, BpfFs.KindOf("bpf-link"));
        Assert.Null(BpfFs.KindOf("bpf-raw-tracepoint"));
        Assert.Null(BpfFs.KindOf(null));
    }

    [Fact]
    public void Without_proc_an_opened_pin_is_refused_with_the_reason()
    {
        var noProc = BpfFs.UnknownKind("/sys/fs/bpf/counts", fdName: null);
        Assert.Contains("/proc/self/fd", noProc.Message);
        Assert.Contains("mount -t proc", noProc.Message);
        Assert.DoesNotContain("''", noProc.Message);

        var other = BpfFs.UnknownKind("/sys/fs/bpf/counts", "btf");
        Assert.Contains("'btf'", other.Message);
        Assert.Contains("neither a map, a program nor a link", other.Message);
    }
}
