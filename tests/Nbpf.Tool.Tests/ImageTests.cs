using System.IO.Compression;
using Nbpf.Tool.Images;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Registry;

namespace Nbpf.Tool.Tests;

public class ImageTests
{
    [Fact]
    public void A_cpio_archive_holds_directories_files_links_and_devices()
    {
        var output = new MemoryStream();
        using (var cpio = new CpioWriter(output))
        {
            cpio.Directory("bin");
            cpio.File("bin/tool", "abc"u8, 0b111_101_101);
            cpio.File("empty", []);
            cpio.Symlink("sbin", "bin");
            cpio.CharacterDevice("dev", 5, 1);
            cpio.File("long", new MemoryStream(new byte[300_001]), 300_001);
        }

        var entries = Archives.ReadCpio(output.ToArray());

        Assert.Equal(["bin", "bin/tool", "empty", "sbin", "dev", "long"], entries.Select(e => e.Name));
        Assert.True(entries[0].IsDirectory);
        Assert.Equal(0x81EDu, entries[1].Mode); // a file, rwxr-xr-x
        Assert.Equal("abc", entries[1].Text);
        Assert.Empty(entries[2].Data);
        Assert.True(entries[3].IsSymlink);
        Assert.Equal("bin", entries[3].Text);
        Assert.Equal((5u, 1u), (entries[4].Major, entries[4].Minor));
        Assert.Equal(300_001, entries[5].Data.Length);
    }

    [Fact]
    public void A_name_from_the_root_and_a_short_content_are_refused()
    {
        using var cpio = new CpioWriter(new MemoryStream());

        Assert.Throws<ArgumentException>(() => cpio.Directory("/etc"));
        Assert.Throws<EndOfStreamException>(() => cpio.File("f", new MemoryStream(new byte[3]), 4));
    }

    [Fact]
    public void Layers_replace_remove_and_hide_what_is_below()
    {
        var root = new RootFileSystem();
        root.Apply(Archives.Tar(
            ("./etc/", null, null), ("./etc/keep", "1", null), ("./etc/replaced", "old", null), ("./etc/removed", "2", null),
            ("./opaque/", null, null), ("./opaque/below", "3", null),
            ("./gone/", null, null), ("./gone/with-its-directory", "4", null),
            ("./usr/", null, null), ("./usr/bin/", null, null), ("./usr/bin/sh", "shell", null), ("./bin", null, "usr/bin"),
            ("./directory-then-file/", null, null), ("./directory-then-file/child", "5", null)));
        root.Apply(Archives.Tar(
            ("etc/replaced", "new", null), ("etc/.wh.removed", "", null),
            ("opaque/above", "6", null), ("opaque/.wh..wh..opq", "", null),
            (".wh.gone", "", null),
            ("usr/bin/hard", "hard", "usr/bin/sh"),
            ("directory-then-file", "now a file", null)));

        Assert.Equal(
            ["bin", "directory-then-file", "etc", "etc/keep", "etc/replaced", "opaque", "opaque/above", "usr", "usr/bin", "usr/bin/hard", "usr/bin/sh"],
            root.Nodes.Keys);
        Assert.Equal("new"u8.ToArray(), root.Nodes["etc/replaced"].Content);
        Assert.Equal("usr/bin", root.Nodes["bin"].Target);
        Assert.Equal("shell"u8.ToArray(), root.Nodes["usr/bin/hard"].Content);
        Assert.Equal(NodeKind.File, root.Nodes["directory-then-file"].Kind);
    }

    [Fact]
    public void A_layer_that_names_a_path_above_the_root_is_refused()
    {
        Assert.Throws<ToolException>(() => new RootFileSystem().Apply(Archives.Tar(("../escape", "x", null))));
    }

    [Fact]
    public void What_is_written_has_every_directory_before_what_is_in_it()
    {
        var root = new RootFileSystem();
        root.Apply(Archives.Tar(("a-b", "1", null), ("a/", null, null), ("a/c", "2", null), ("a.d", "3", null)));

        var output = new MemoryStream();
        using (var cpio = new CpioWriter(output))
            root.Write(cpio);

        var names = Archives.ReadCpio(output.ToArray()).Select(e => e.Name).ToList();
        Assert.True(names.IndexOf("a") < names.IndexOf("a/c"));
        Assert.Equal(4, names.Count);
    }
}

public class ImageParentTests
{
    [Fact]
    public void A_directory_no_layer_has_an_entry_for_is_written_before_what_is_in_it()
    {
        var root = new Images.RootFileSystem();
        root.Apply(Archives.Tar(("usr/share/file", "1", null), ("usr/share/other", "2", null)));

        var output = new MemoryStream();
        using (var cpio = new Images.CpioWriter(output))
            root.Write(cpio);

        Assert.Equal(["usr", "usr/share", "usr/share/file", "usr/share/other"], Archives.ReadCpio(output.ToArray()).Select(e => e.Name));
    }

    [Fact]
    public void A_package_installed_into_a_linked_directory_goes_where_the_link_points()
    {
        var root = new RootFileSystem();
        root.Apply(Archives.Tar(("usr/", null, null), ("usr/bin/", null, null), ("usr/sbin/", null, null), ("bin", null, "usr/bin"), ("sbin", null, "/usr/sbin")));

        root.Install(Archives.Tar(("./bin/", null, null), ("./bin/ip", "ip", null), ("./sbin/", null, null), ("./sbin/tc", "tc", null),
            ("./sbin/ip", null, "/bin/ip"), ("./etc/", null, null), ("./etc/.wh.kept", "not a whiteout here", null)));
        root.Add("sbin/bpftool", "bpftool"u8.ToArray(), 0b111_101_101);
        root.Link("sbin/iptables", "xtables-nft-multi");

        Assert.Equal(["bin", "etc", "etc/.wh.kept", "sbin", "usr", "usr/bin", "usr/bin/ip", "usr/sbin", "usr/sbin/bpftool", "usr/sbin/ip", "usr/sbin/iptables", "usr/sbin/tc"],
            root.Nodes.Keys);
        Assert.Equal(NodeKind.Symlink, root.Nodes["bin"].Kind);
        Assert.Equal(NodeKind.Symlink, root.Nodes["sbin"].Kind);
        Assert.Equal("/bin/ip", root.Nodes["usr/sbin/ip"].Target);
    }

    [Theory]
    [InlineData("data.tar.zst")]
    [InlineData("data.tar.gz")]
    [InlineData("data.tar")]
    public void A_package_gives_its_files_however_they_are_compressed(string member)
    {
        var package = Archives.Deb(member, Archives.Tar(("usr/bin/tool", "abc", null)).ToArray());
        var root = new RootFileSystem();

        root.Install(DebPackage.Data(package));

        Assert.Equal("abc"u8.ToArray(), root.Nodes["usr/bin/tool"].Content);
    }

    [Fact]
    public void What_is_not_a_package_is_refused()
    {
        Assert.Throws<ToolException>(() => DebPackage.Data("not an archive"u8.ToArray()));
        Assert.Throws<ToolException>(() => DebPackage.Data(Archives.Deb("control.tar.gz", [1, 2, 3])));
        Assert.Throws<ToolException>(() => DebPackage.Data(Archives.Deb("data.tar.xz", [1, 2, 3])));
        Assert.Throws<ToolException>(() => DebPackage.Data(Archives.Deb("data.tar", [1, 2, 3])[..^2]));
    }

    [Fact]
    public void Bpftool_is_taken_from_its_release_archive()
    {
        var root = new RootFileSystem();
        var archive = new MemoryStream();
        using (var gzip = new GZipStream(archive, CompressionMode.Compress, leaveOpen: true))
            Archives.Tar(("bpftool", "static", null)).CopyTo(gzip);

        GuestTools.AddBpftool(root, archive.ToArray());

        Assert.Equal("static"u8.ToArray(), root.Nodes["usr/sbin/bpftool"].Content);
        Assert.Equal(0b111_101_101, root.Nodes["usr/sbin/bpftool"].Mode);
    }

    [Theory]
    [InlineData("amd64")]
    [InlineData("arm64")]
    public void Every_command_of_the_guest_is_pinned_for_it(string platform)
    {
        var packages = GuestTools.Packages(platform == "amd64" ? GuestArchitecture.X64 : GuestArchitecture.Arm64);

        Assert.Equal(["bpftool", "ethtool", "iproute2", "iptables", "iputils-ping", "kmod", "nftables"],
            packages.Select(p => p.Name).Intersect(["bpftool", "ethtool", "iproute2", "iptables", "iputils-ping", "kmod", "nftables"]).Order(StringComparer.Ordinal));
        Assert.All(packages, p =>
        {
            Assert.Matches("^[0-9a-f]{64}$", p.Sha256);
            Assert.Contains(platform, p.Url.AbsoluteUri + p.Architecture);
            Assert.True(p.Name == "bpftool" ? p.Url.Host == "github.com" : p.Url.Host == "snapshot.ubuntu.com" && p.Url.AbsolutePath.EndsWith(".deb", StringComparison.Ordinal), p.Url.AbsoluteUri);
        });
    }
}
