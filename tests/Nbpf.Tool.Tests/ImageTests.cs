using Nbpf.Tool.Images;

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
}
