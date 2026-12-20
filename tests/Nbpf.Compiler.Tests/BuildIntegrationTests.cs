using System.Diagnostics;
using System.Text.RegularExpressions;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The MSBuild integration (COMPILER.md, M13), tried as a user would: a small project that imports the targets,
/// built with real `dotnet build` runs. Each run costs a second or two, so the facts are grouped into a few long
/// tests that follow one project through its builds.
/// </summary>
public sealed class BuildIntegrationTests : IDisposable
{
    private const string Counter = """
        using Nbpf.Kernel;

        [BpfObject]
        public static partial class Counter
        {
            [MaxEntries(1)] static ArrayMap<uint, ulong> hits;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(0);
                if (!slot.IsNull) Atomic.Add(ref slot.Value, 1);
                return XdpAction.Pass;
            }
        }
        """;

    private const string UnboundedLoop = """
        using Nbpf.Kernel;

        [BpfObject]
        public static partial class Counter
        {
            [MaxEntries(1)] static ArrayMap<uint, ulong> hits;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(0);
                if (slot.IsNull) return XdpAction.Aborted;
                if (!ctx.Packet.TryRead(0, out uint n)) return XdpAction.Pass;
                for (uint i = 0; i < n; i++)
                    Atomic.Add(ref slot.Value, 1);
                return XdpAction.Pass;
            }
        }
        """;

    private const string RefusedByTheKernel = """
        using Nbpf.Kernel;

        [BpfObject]
        public static partial class Counter
        {
            static ulong sink;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                sink = (ulong)Bpf.RedirectPeer(1, 0);
                return XdpAction.Pass;
            }
        }
        """;

    private static readonly string Root = FindRoot();
    private static readonly string Configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name; // bin/<Configuration>/net10.0/

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "nbpf-build-" + Guid.NewGuid().ToString("N"));

    public BuildIntegrationTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); }
        catch (IOException) { }
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }

    private string CompilerPath => Path.Combine(Root, "src", "Nbpf.Compiler", "bin", Configuration, "net10.0", "Nbpf.Compiler.dll");
    private string ObjectPath => Path.Combine(_directory, "bin", "Debug", "net10.0", "Counter.bpf.o");
    private string Source => Path.Combine(_directory, "Program.cs");

    private void WriteProject(string source)
    {
        File.WriteAllText(Path.Combine(_directory, "Sample.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Library</OutputType>
                <Optimize>true</Optimize>
                <NoWarn>CS0649;CS8618</NoWarn>
                <NbpfCompilerPath>{CompilerPath}</NbpfCompilerPath>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{Path.Combine(Root, "src", "Nbpf.Kernel", "Nbpf.Kernel.csproj")}" />
              </ItemGroup>
              <Import Project="{Path.Combine(Path.GetDirectoryName(CompilerPath)!, "build", "Nbpf.Compiler.targets")}" />
            </Project>
            """);
        File.WriteAllText(Source, source);
    }

    private (int Exit, string Output) Dotnet(params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = _directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in args.Concat(["-nodeReuse:false", "-v:d", "-nologo", "-p:UseSharedCompilation=false"]))
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(4)), "dotnet did not finish");
        return (process.ExitCode, output.Result + error.Result);
    }

    private (int Exit, string Output) Build(params string[] args) => Dotnet(["build", .. args]);

    private static bool Skipped(string output) => output.Contains("Skipping target \"NbpfCompile\"", StringComparison.Ordinal);

    // ------------------------------------------------------------ what a build makes

    [Fact]
    public void A_build_writes_the_object_next_to_the_assembly_and_an_unchanged_build_does_nothing()
    {
        WriteProject(Counter);

        var (exit, output) = Build();
        Assert.True(exit == 0, output);
        Assert.False(Skipped(output));
        Assert.Contains("nbpf: 1 BPF object(s) in", output);

        // A real BPF object: the program, its map and the line info the verifier's refusals are traced through.
        var elf = ElfReader.Read(File.ReadAllBytes(ObjectPath));
        Assert.Equal(ElfMachine.Bpf, elf.Machine);
        Assert.Contains(elf.Symbols, s => s.Name == "Count");
        Assert.NotNull(elf.FindSection(".BTF.ext"));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(ObjectPath)!, "Sample.dll")), "the object belongs beside the assembly");

        var written = File.GetLastWriteTimeUtc(ObjectPath);
        Thread.Sleep(1100);
        var (again, second) = Build();
        Assert.True(again == 0, second);
        Assert.True(Skipped(second), "an unchanged build should skip the compiler");
        Assert.Contains("nbpf: 1 BPF object(s) in", second); // still registered, so a later clean and incremental clean see it
        Assert.Equal(written, File.GetLastWriteTimeUtc(ObjectPath));
    }

    [Fact]
    public void A_changed_source_a_changed_option_or_a_missing_object_builds_again_and_clean_removes_it()
    {
        WriteProject(Counter);
        Assert.Equal(0, Build().Exit);
        var first = File.ReadAllBytes(ObjectPath);

        // The source.
        Thread.Sleep(1100);
        File.WriteAllText(Source, Counter.Replace("XdpAction.Pass", "XdpAction.Drop"));
        var (_, changed) = Build();
        Assert.False(Skipped(changed));
        Assert.NotEqual(first, File.ReadAllBytes(ObjectPath));

        // An option.
        var before = File.GetLastWriteTimeUtc(ObjectPath);
        Thread.Sleep(1100);
        var (_, option) = Build("-p:NbpfTargetKernel=6.8");
        Assert.False(Skipped(option));
        Assert.NotEqual(before, File.GetLastWriteTimeUtc(ObjectPath));

        // An object that went missing, though nothing else changed.
        File.Delete(ObjectPath);
        var (_, deleted) = Build("-p:NbpfTargetKernel=6.8");
        Assert.False(Skipped(deleted));
        Assert.True(File.Exists(ObjectPath));

        // Clean takes the object (and the build's own bookkeeping) with it.
        Assert.Equal(0, Dotnet("clean").Exit);
        Assert.False(File.Exists(ObjectPath));
        Assert.Empty(Directory.GetFiles(Path.Combine(_directory, "obj"), "nbpf*", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_project_built_without_a_pdb_still_builds_again_when_its_assembly_changes()
    {
        // With a pdb the pdb changes whenever the assembly does; without one the assembly is all there is to go by.
        WriteProject(Counter);
        var (exit, output) = Build("-p:DebugType=none");
        Assert.True(exit == 0, output);
        Assert.True(File.Exists(ObjectPath));

        // Nothing changed: it skips (a missing pdb must not make the target run every time).
        Assert.True(Skipped(Build("-p:DebugType=none").Output), "an unchanged build without a pdb should skip the compiler");

        Thread.Sleep(1100);
        File.WriteAllText(Source, Counter.Replace("XdpAction.Pass", "XdpAction.Drop"));
        var (_, changed) = Build("-p:DebugType=none");
        Assert.False(Skipped(changed), "the compiler should have run again");
    }

    [Fact]
    public void A_program_the_compiler_refuses_fails_the_build_at_the_C_sharp_line()
    {
        WriteProject(UnboundedLoop);

        var (exit, output) = Build();

        Assert.NotEqual(0, exit);
        var line = File.ReadAllLines(Source).Select((text, i) => (text, line: i + 1)).First(p => p.text.Contains("for (uint i")).line;
        Assert.Matches(new Regex($@"Program\.cs\({line},\d+\): error NBPF6001: this loop has no bound"), output);
        Assert.False(File.Exists(ObjectPath));

        // Fixing it builds, and the option that turns the loop check off gets the unfixed one through.
        var (off, offOutput) = Build("-p:NbpfCheckLoopBounds=false");
        Assert.True(off == 0, offOutput);
        Assert.True(File.Exists(ObjectPath));
    }

    [Fact]
    public void A_build_that_is_not_optimized_stops_before_the_C_sharp_compiler_runs()
    {
        WriteProject(Counter);

        var (exit, output) = Build("-p:Optimize=false");

        Assert.NotEqual(0, exit);
        Assert.Contains("error NBPFBUILD4: BPF programs are compiled only from optimized IL", output);
        Assert.False(File.Exists(Path.Combine(_directory, "bin", "Debug", "net10.0", "Sample.dll")), "the C# compiler should not have run");
        Assert.False(File.Exists(ObjectPath));

        // The same project, optimized, builds: the guard is about the build, not the project.
        Assert.Equal(0, Build("-p:Optimize=true").Exit);
    }

    [Fact]
    public void The_compiler_itself_refuses_an_assembly_that_was_not_built_optimized()
    {
        // Built with the target off, so MSBuild's guard is out of the way and the assembly is a real Debug one.
        WriteProject(Counter);
        var (built, buildOutput) = Build("-p:Optimize=false", "-p:NbpfEnabled=false");
        Assert.True(built == 0, buildOutput);
        var assembly = Path.Combine(_directory, "bin", "Debug", "net10.0", "Sample.dll");
        Assert.False(ReadAssembly(assembly).IsOptimized);

        foreach (var command in new[] { "ir", "asm", "obj", "verify" })
        {
            var error = new StringWriter();
            string[] args = command == "obj" ? [command, assembly, "--out", Path.Combine(_directory, "out")] : [command, assembly];
            var exit = Cli.Run(args, new StringWriter(), error);

            Assert.True(exit is 1 or 2, $"{command} exited {exit}");
            if (command != "verify" || OperatingSystem.IsLinux())
                Assert.Contains("error NBPF3005: 'Sample' was built without optimizations", error.ToString());
        }

        Assert.False(Directory.Exists(Path.Combine(_directory, "out")), "nothing is written for a Debug assembly");
    }

    [Fact]
    public void An_editors_background_build_is_not_held_to_it_and_makes_no_objects()
    {
        WriteProject(Counter);

        // Design-time builds are what an IDE runs in Debug to feed its analyzers and completion.
        var (exit, output) = Build("-p:Optimize=false", "-p:DesignTimeBuild=true");

        Assert.DoesNotContain("NBPFBUILD4", output);
        Assert.False(File.Exists(ObjectPath), "a background build should not write BPF objects");
        _ = exit; // whatever the build itself does with a design-time build is the SDK's business
    }

    private static Nbpf.Compiler.IL.LoadedAssembly ReadAssembly(string path)
    {
        var set = new Nbpf.Compiler.IL.AssemblySet();
        return set.Open(path);
    }

    [Fact]
    public void The_target_can_be_turned_off_and_a_missing_compiler_is_an_error_that_says_so()
    {
        WriteProject(Counter);

        var (exit, output) = Build("-p:NbpfEnabled=false");
        Assert.True(exit == 0, output);
        Assert.False(File.Exists(ObjectPath));

        var (missing, text) = Build("-p:NbpfCompilerPath=/no/such/Nbpf.Compiler.dll");
        Assert.NotEqual(0, missing);
        Assert.Contains("error NBPFBUILD1: Nbpf.Compiler.dll was not found", text);
    }

    // ------------------------------------------------------------ the optional verify step

    [Fact]
    public void Without_Linux_and_without_a_command_asking_to_verify_is_an_error_that_says_what_to_set()
    {
        if (OperatingSystem.IsLinux())
            return; // here the default command works: the kernel tests below cover it

        WriteProject(Counter);
        var (exit, output) = Build("-p:NbpfVerify=true");

        Assert.NotEqual(0, exit);
        Assert.Contains("error NBPFBUILD2: NbpfVerify loads the objects into the running kernel, which needs Linux", output);
        Assert.Contains("eng/verify-linux.sh", output);
    }

    [Fact]
    public void A_helper_the_floor_kernel_refuses_fails_the_build_without_a_kernel_and_the_option_hands_it_to_the_kernel()
    {
        WriteProject(RefusedByTheKernel);

        var (exit, output) = Build();

        Assert.NotEqual(0, exit);
        var line = File.ReadAllLines(Source).Select((text, i) => (text, line: i + 1)).First(p => p.text.Contains("RedirectPeer")).line;
        Assert.Matches(new Regex($@"Program\.cs\({line},\d+\): error NBPF5002: 'bpf_redirect_peer' cannot be called from Xdp programs"), output);
        Assert.False(File.Exists(ObjectPath));

        var (off, offOutput) = Build("-p:NbpfCheckHelpers=false");
        Assert.True(off == 0, offOutput);
        Assert.True(File.Exists(ObjectPath));
    }

    [KernelFact]
    public void The_verify_step_accepts_what_the_kernel_accepts()
    {
        WriteProject(Counter);

        var (exit, output) = Build("-p:NbpfVerify=true");

        Assert.True(exit == 0, output);
        Assert.Contains("verified Counter.bpf.o: 1 program(s) accepted by kernel", output);
    }

    [KernelFact]
    public void The_verify_step_fails_the_build_at_the_line_the_kernel_refused()
    {
        WriteProject(RefusedByTheKernel);

        // The compiler knows 5.15 refuses this helper to XDP; the point here is that the kernel's refusal fails the build too.
        var (exit, output) = Build("-p:NbpfVerify=true", "-p:NbpfCheckHelpers=false");

        Assert.NotEqual(0, exit);
        var line = File.ReadAllLines(Source).Select((text, i) => (text, line: i + 1)).First(p => p.text.Contains("RedirectPeer")).line;
        Assert.Matches(new Regex($@"Program\.cs\({line},\d+\): error NBPF7002: 'bpf_redirect_peer'"), output);
        Assert.True(File.Exists(ObjectPath), "the object was built; it is the kernel that refused it");
    }
}
