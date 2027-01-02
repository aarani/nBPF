using Nbpf.Tool.Kernels;
using Nbpf.Tool.Qemu;

namespace Nbpf.Tool.Tests;

public class CommandLineTests
{
    [Fact]
    public void Options_are_read_in_both_forms()
    {
        var (command, options) = CommandLine.Parse(
        [
            "test", "a.csproj", "--kernels", "5.15", "--kernel=6.1", "--arch", "aarch64", "--env", "A=b=c", "--include=.",
            "--no-verify", "--accel", "tcg", "--memory", "4096", "--timeout=30", "--offline",
        ]);

        Assert.Equal("test", command);
        Assert.Equal(["a.csproj"], options.Inputs);
        Assert.Equal("5.15,6.1", options.Kernels);
        Assert.Equal(GuestArchitecture.Arm64, options.Architecture);
        Assert.Equal(("A", "b=c"), Assert.Single(options.Environment));
        Assert.Equal(["."], options.Includes);
        Assert.False(options.Verify);
        Assert.True(options.Tests);
        Assert.True(options.Offline);
        Assert.Equal(Accelerator.Tcg, options.Accelerator);
        Assert.Equal((4096, TimeSpan.FromMinutes(30)), (options.MemoryMiB, options.Timeout));
    }

    [Theory]
    [InlineData("test", "--nonsense")]
    [InlineData("test", "--memory", "lots")]
    [InlineData("test", "--kernels")]
    [InlineData("test", "--offline=yes")]
    [InlineData("test", "--env", "novalue")]
    [InlineData("verify", "--fetch")]
    public void What_is_not_understood_is_a_usage_error(params string[] args)
    {
        Assert.Throws<UsageException>(() => CommandLine.Parse(args));
    }

    [Fact]
    public void Every_option_is_in_the_usage_text()
    {
        var source = Repository.Text("src/Nbpf.Tool/CommandLine.cs");
        var parser = source[source.IndexOf("switch (argument)", StringComparison.Ordinal)..];

        foreach (System.Text.RegularExpressions.Match option in System.Text.RegularExpressions.Regex.Matches(parser, "case \"(--[a-z-]+)\""))
            Assert.Contains(option.Groups[1].Value, CommandLine.Usage);
    }
}
