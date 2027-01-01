using System.Diagnostics;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The MSBuild integration (docs/compiler/msbuild-integration.md), tried as a user would: a small project that imports the targets,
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

    private const string WholeTunnelKey = """
        using Nbpf.Kernel;
        using Nbpf.Kernel.Structs;

        [BpfObject(License = "GPL")]
        public static partial class Counter
        {
            static long sink;

            [Tc]
            public static TcAction Count(SkBuffContext skb)
            {
                BpfTunnelKey key = default;
                sink = Bpf.SkbSetTunnelKey(skb, in key, default);
                return TcAction.Ok;
            }
        }
        """;

    private static readonly string Root = FindRoot();
    private static readonly string Configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name; // bin/<Configuration>/net10.0/

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "nbpf-build-" + Guid.NewGuid().ToString("N"));
    private string? _packageCache; // set by a test that restores packages of its own, so the user's cache is left alone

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

    private void WriteProject(string source, string? directory = null, string extraReferences = "")
    {
        directory ??= _directory;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "Sample.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Library</OutputType>
                <NoWarn>CS0649;CS8618</NoWarn>
                <NbpfCompilerPath>{CompilerPath}</NbpfCompilerPath>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{Path.Combine(Root, "src", "Nbpf.Kernel", "Nbpf.Kernel.csproj")}" />
                {extraReferences}
              </ItemGroup>
              <Import Project="{Path.Combine(Path.GetDirectoryName(CompilerPath)!, "build", "Nbpf.Compiler.targets")}" />
            </Project>
            """);
        File.WriteAllText(Path.Combine(directory, "Program.cs"), source);
    }

    private (int Exit, string Output) Dotnet(params string[] args) => DotnetIn(_directory, args);

    private (int Exit, string Output) DotnetIn(string directory, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in args.Concat(["-nodeReuse:false", "-v:d", "-nologo", "-p:UseSharedCompilation=false"]))
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        if (_packageCache is not null)
            start.Environment["NUGET_PACKAGES"] = _packageCache;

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
    public void A_warning_of_the_compilers_is_shown_and_the_build_goes_on()
    {
        // The kernel types of the structures helpers take are in Nbpf.Kernel.Types.
        WriteProject(WholeTunnelKey, extraReferences: $"""<ProjectReference Include="{Path.Combine(Root, "src", "Nbpf.Kernel.Types", "Nbpf.Kernel.Types.csproj")}" />""");

        var (exit, output) = Build();

        Assert.True(exit == 0, output);
        Assert.Matches(@"Program\.cs\(13,\d+\): warning NBPF5004: 'bpf_skb_set_tunnel_key' is given 44 bytes", output);
        Assert.True(File.Exists(ObjectPath));

        File.Delete(ObjectPath);
        var (newer, newerOutput) = Build("-p:NbpfTargetKernel=5.19");
        Assert.True(newer == 0, newerOutput);
        Assert.DoesNotContain("NBPF5004", newerOutput);
        Assert.True(File.Exists(ObjectPath));
    }

    [Fact]
    public void A_debug_build_of_a_project_with_programs_is_optimized_by_the_build_itself()
    {
        // The project sets nothing: Debug is what `dotnet build` is, and what an application builds the projects it references as.
        WriteProject(Counter);
        var assembly = Path.Combine(_directory, "bin", "Debug", "net10.0", "Sample.dll");

        var (exit, output) = Build();
        Assert.True(exit == 0, output);
        Assert.True(ReadAssembly(assembly).IsOptimized, "the assembly should have been built with optimizations");
        Assert.True(File.Exists(ObjectPath));

        // Even when asked not to: a Debug assembly is not a program the compiler can read, so there is nothing to refuse and nothing to keep.
        Assert.Equal(0, Build("-p:Optimize=false", "-p:NbpfTargetKernel=6.8").Exit);
        Assert.True(ReadAssembly(assembly).IsOptimized);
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
    public void An_editors_background_build_writes_no_object_and_gives_the_editor_the_analyzer_a_build_leaves_out()
    {
        var analyzer = Path.Combine(Root, "src", "Nbpf.Analyzers", "bin", Configuration, "net10.0", "Nbpf.Analyzers.dll");
        WriteProject(Counter, extraReferences: $"""<Analyzer Include="{analyzer}" />""");

        // Design-time builds are what an IDE runs in Debug to feed its analyzers and completion.
        var (_, output) = Build("-p:Optimize=false", "-p:DesignTimeBuild=true"); // whatever the build itself does with a design-time build is the SDK's business
        Assert.False(File.Exists(ObjectPath), "a background build should not write BPF objects");

        // What the editor reads its analyzers from: the compiler's command line, which is asked for and not run.
        var (exit, editor) = Dotnet("msbuild", "-restore", "-t:Compile", "-p:DesignTimeBuild=true", "-p:SkipCompilerExecution=true", "-p:ProvideCommandLineArgs=true",
            "-getItem:CscCommandLineArgs");
        Assert.True(exit == 0, editor);
        Assert.Matches(@"/analyzer:[^""]*Nbpf\.Analyzers\.dll", editor);
        Assert.False(File.Exists(ObjectPath));

        // A real build compiles the program itself, and its C# compiler is not given the analyzer.
        var (built, real) = Build("-p:ProvideCommandLineArgs=true", "--no-incremental", "-getItem:CscCommandLineArgs");
        Assert.True(built == 0, real);
        Assert.DoesNotContain("Nbpf.Analyzers.dll", real[real.IndexOf("\"CscCommandLineArgs\"", StringComparison.Ordinal)..]);
        Assert.True(File.Exists(ObjectPath));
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

    // ------------------------------------------------------------ a program that loads what another project compiled

    private string KernelDirectory => Path.Combine(_directory, "kernel");
    private string HostDirectory => Path.Combine(_directory, "host");
    private string KernelObject => Path.Combine(KernelDirectory, "bin", "Debug", "net10.0", "Counter.bpf.o");

    /// <summary>A library that references the program's project and has the loader's targets, built as Debug like an application.</summary>
    /// <summary>
    /// The generator as built, which is what a package's <c>analyzers/dotnet/cs</c> folder is to NuGet: the compiler loads an analyzer's dependencies only from the
    /// analyzers it is given, so what the generator reads objects and compiles programs with is given too.
    /// </summary>
    private string AnalyzerReferences => $"""<Analyzer Include="{Path.Combine(Root, "src", "Nbpf.SourceGen", "bin", Configuration, "net10.0", "*.dll")}" />""";

    private void WriteHost(bool skeleton = false)
    {
        Directory.CreateDirectory(HostDirectory);
        File.WriteAllText(Path.Combine(HostDirectory, "Host.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Library</OutputType>
                <NbpfCompilerPath>{CompilerPath}</NbpfCompilerPath>
                <RootNamespace>App</RootNamespace>
                <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
                <CompilerGeneratedFilesOutputPath>generated</CompilerGeneratedFilesOutputPath>
              </PropertyGroup>
              <ItemGroup>
                <!-- The generated files are written inside the project to be read back by a test: the project's own glob must not compile them a second time. -->
                <Compile Remove="generated/**" />
                {(skeleton ? AnalyzerReferences : "")}
                <ProjectReference Include="../kernel/Sample.csproj" />
                <ProjectReference Include="{Path.Combine(Root, "src", "Nbpf.Core", "Nbpf.Core.csproj")}" />
              </ItemGroup>
              <!-- From the packages the host gets the compiler's targets too, through the project it references. -->
              <Import Project="{Path.Combine(Path.GetDirectoryName(CompilerPath)!, "build", "Nbpf.Compiler.targets")}" />
              <Import Project="{Path.Combine(Root, "src", "Nbpf.Core", "build", "Nbpf.Core.targets")}" />
            </Project>
            """);
        File.WriteAllText(Path.Combine(HostDirectory, "Host.cs"), "public static class Host;");
    }

    /// <summary>The keys of the <c>AssemblyMetadata</c> attributes of a built assembly.</summary>
    private static string[] MetadataKeys(string path)
    {
        var context = new AssemblyLoadContext("metadata", isCollectible: true);
        try
        {
            return context.LoadFromStream(new MemoryStream(File.ReadAllBytes(path))).GetCustomAttributesData()
                .Where(a => a.AttributeType.FullName == typeof(System.Reflection.AssemblyMetadataAttribute).FullName)
                .Select(a => (string)a.ConstructorArguments[0].Value!).ToArray();
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>The resources the built host assembly carries, by name, read in an assembly context of their own.</summary>
    private Dictionary<string, byte[]> HostResources()
    {
        var path = Path.Combine(HostDirectory, "bin", "Debug", "net10.0", "Host.dll");
        var context = new AssemblyLoadContext("host", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(new MemoryStream(File.ReadAllBytes(path)));
            var resources = new Dictionary<string, byte[]>();
            foreach (var name in assembly.GetManifestResourceNames())
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                var bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
                resources.Add(name, bytes);
            }
            return resources;
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void A_project_that_references_a_program_carries_its_object_and_follows_it_when_it_changes()
    {
        WriteProject(Counter, KernelDirectory);
        WriteHost();

        // The program's project is built here as Debug, like the host, and sets nothing; the host never saw a file name.
        var (exit, output) = DotnetIn(HostDirectory, "build");
        Assert.True(exit == 0, output);
        var resources = HostResources();
        Assert.Equal(["Nbpf/Sample/Counter.bpf.o"], resources.Keys);
        Assert.Equal(File.ReadAllBytes(KernelObject), resources["Nbpf/Sample/Counter.bpf.o"]);
        // The program's assembly says that a build of it writes objects, which is what an editor's generator goes by; the host's, which writes none, does not,
        // though the compiler's targets reach it too.
        Assert.Contains("NbpfObjects", MetadataKeys(Path.Combine(KernelDirectory, "bin", "Debug", "net10.0", "Sample.dll")));
        Assert.DoesNotContain("NbpfObjects", MetadataKeys(Path.Combine(HostDirectory, "bin", "Debug", "net10.0", "Host.dll")));
        Assert.False(File.Exists(Path.Combine(HostDirectory, "bin", "Debug", "net10.0", "Counter.bpf.o")), "the object is in the assembly, not next to it");
        // And as the text a generator is handed, which is the object too.
        var text = Path.Combine(HostDirectory, "obj", "Debug", "net10.0", "nbpf", "Sample", "Counter.bpf.o.base64");
        Assert.Equal(File.ReadAllBytes(KernelObject), Convert.FromBase64String(File.ReadAllText(text)));

        // A changed program reaches the host's assembly with the next build of the host.
        Thread.Sleep(1100);
        File.WriteAllText(Path.Combine(KernelDirectory, "Program.cs"), Counter.Replace("XdpAction.Pass", "XdpAction.Drop"));
        var (again, second) = DotnetIn(HostDirectory, "build");
        Assert.True(again == 0, second);
        var changed = HostResources()["Nbpf/Sample/Counter.bpf.o"];
        Assert.Equal(File.ReadAllBytes(KernelObject), changed);
        Assert.NotEqual(resources["Nbpf/Sample/Counter.bpf.o"], changed);
        Assert.Equal(changed, Convert.FromBase64String(File.ReadAllText(text)));

        // An object written again with what it had leaves the text alone, so the compiler has no new input.
        var written = File.GetLastWriteTimeUtc(text);
        Thread.Sleep(1100);
        File.SetLastWriteTimeUtc(KernelObject, DateTime.UtcNow);
        var (unchanged, third) = DotnetIn(HostDirectory, "build");
        Assert.True(unchanged == 0, third);
        Assert.Equal(written, File.GetLastWriteTimeUtc(text));
    }

    [Fact]
    public void Embedding_can_be_turned_off_and_a_program_that_does_not_compile_stops_the_host_build()
    {
        WriteProject(Counter, KernelDirectory);
        WriteHost();

        var (off, offOutput) = DotnetIn(HostDirectory, "build", "-p:NbpfEmbedObjects=false");
        Assert.True(off == 0, offOutput);
        Assert.Empty(HostResources());

        WriteProject(UnboundedLoop, KernelDirectory);
        var (exit, output) = DotnetIn(HostDirectory, "build");
        Assert.NotEqual(0, exit);
        Assert.Contains("error NBPF6001: this loop has no bound", output);
    }

    // ------------------------------------------------------------ data shared by the program and the host

    private const string SharedTypes = """
        namespace Shared;

        /// <summary>An event as both sides see it: declared once, in a project that is neither the program's nor the host's.</summary>
        public struct PacketEvent
        {
            public uint Sequence;
            public ushort Tag;
            public byte First;
            public byte Second;
        }

        /// <summary>A longest-prefix-match key: the kernel's layout, a prefix length and then the address.</summary>
        public struct RouteKey
        {
            public uint PrefixLength;
            public uint Address;
        }
        """;

    private const string SharedUser = """
        using Nbpf.Kernel;
        using Shared;

        [BpfObject]
        public static partial class Counter
        {
            [MaxEntries(1 << 12)] static RingBuffer events;
            [MaxEntries(1)] static ArrayMap<uint, PacketEvent> last;
            [MaxEntries(16)] static LpmTrieMap<RouteKey, PacketEvent> routes;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                RouteKey key;
                key.PrefixLength = 32;
                key.Address = 2;

                PacketEvent e;
                e.Sequence = 7;
                e.Tag = 9;
                e.First = 1;
                e.Second = 2;
                events.Output(e);
                last.Update(0, e);
                routes.Update(in key, in e);
                return XdpAction.Pass;
            }
        }
        """;

    [Fact]
    public void A_struct_declared_in_a_third_project_is_one_type_for_the_program_and_the_host()
    {
        var shared = Path.Combine(_directory, "shared");
        Directory.CreateDirectory(shared);
        File.WriteAllText(Path.Combine(shared, "Shared.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Library</OutputType>
              </PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(shared, "Types.cs"), SharedTypes);
        WriteProject(SharedUser, KernelDirectory, extraReferences: """<ProjectReference Include="../shared/Shared.csproj" />""");
        WriteHost();
        // The host reads what the program writes with the same types: this has to compile, with nothing declared on the host's side.
        File.WriteAllText(Path.Combine(HostDirectory, "Host.cs"), """
            using Nbpf.Core.ObjectFile;
            using Shared;

            public static class Host
            {
                public static void Read(BpfObject obj)
                {
                    var last = obj.Maps["last"].AsTyped<uint, PacketEvent>();
                    var routes = obj.Maps["routes"].AsTyped<RouteKey, PacketEvent>();
                    using var events = obj.Maps["events"].AsRingBuf<PacketEvent>();
                }
            }
            """);

        var (exit, output) = DotnetIn(HostDirectory, "build");
        Assert.True(exit == 0, output);

        // The program's side: the types came out of the third assembly with the layout the host's copy of the same type has.
        var resource = HostResources()["Nbpf/Sample/Counter.bpf.o"];
        var btf = Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(resource).FindSection(".BTF")!.Data);
        var packet = btf.Types.OfType<Nbpf.Btf.IBtfStruct>().Single(t => t.Name == "PacketEvent");
        Assert.Equal(8, packet.SizeBytes);
        Assert.Equal(["Sequence", "Tag", "First", "Second"], packet.Members.Select(m => m.Name).ToArray());
        Assert.Equal([0u, 32u, 48u, 56u], packet.Members.Select(m => m.BitOffset).ToArray());
        Assert.Equal(8, btf.Types.OfType<Nbpf.Btf.IBtfStruct>().Single(t => t.Name == "RouteKey").SizeBytes);
    }

    [Fact]
    public void A_struct_from_a_package_is_found_too_though_a_library_does_not_copy_packages_beside_itself()
    {
        _packageCache = Path.Combine(_directory, "packages");
        var shared = Path.Combine(_directory, "shared");
        var feed = Path.Combine(_directory, "feed");
        Directory.CreateDirectory(shared);
        File.WriteAllText(Path.Combine(shared, "Shared.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Library</OutputType>
                <PackageId>Shared</PackageId>
                <Version>1.0.0</Version>
              </PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(shared, "Types.cs"), SharedTypes);
        var (packed, packOutput) = DotnetIn(shared, "pack", "-o", feed);
        Assert.True(packed == 0, packOutput);

        // The program's project gets the types from the package, restored from that folder alone: no project reference, so nothing copies them beside its assembly.
        WriteProject(SharedUser, KernelDirectory, extraReferences: """<PackageReference Include="Shared" Version="1.0.0" />""");
        var project = Path.Combine(KernelDirectory, "Sample.csproj");
        File.WriteAllText(project, File.ReadAllText(project).Replace("<TargetFramework>net10.0</TargetFramework>",
            $"<TargetFramework>net10.0</TargetFramework><RestoreSources>{feed}</RestoreSources>"));

        var (exit, output) = DotnetIn(KernelDirectory, "build");
        Assert.True(exit == 0, output);
        Assert.True(File.Exists(KernelObject), "the object should have been written");
        Assert.False(File.Exists(Path.Combine(KernelDirectory, "bin", "Debug", "net10.0", "Shared.dll")), "the package's assembly is not beside the program's, which is the point of the test");

        var btf = Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(File.ReadAllBytes(KernelObject)).FindSection(".BTF")!.Data);
        Assert.Equal(8, btf.Types.OfType<Nbpf.Btf.IBtfStruct>().Single(t => t.Name == "PacketEvent").SizeBytes);
    }

    // ------------------------------------------------------------ the skeleton the host gets for a program

    private const string ConfiguredProgram = """
        using Nbpf.Kernel;

        public struct PacketEvent
        {
            public uint Calls;
            public ushort Limit;
        }

        [BpfObject]
        public static partial class Counter
        {
            static readonly ushort Limit = 5;
            static ulong calls;
            [MaxEntries(1)] static ArrayMap<uint, ulong> hits;
            [MaxEntries(1 << 12)] static RingBuffer<PacketEvent> events;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(0);
                if (slot.IsNull) return XdpAction.Aborted;
                Atomic.Add(ref slot.Value, (ulong)Limit); // what the host set is what shows
                calls += 1;

                PacketEvent e;
                e.Calls = (uint)calls;
                e.Limit = Limit;
                events.Output(e);
                return XdpAction.Pass;
            }
        }
        """;

    private const string SkeletonHost = """
        namespace App;

        public static class Host
        {
            // Typed members: this does not compile unless the generated class has them, with these types.
            public static ulong Run(ushort? limit)
            {
                using var skeleton = CounterSkeleton.Load(limit is { } value ? new CounterSkeleton.Options { Limit = value } : null);
                Nbpf.Core.XdpProgram program = skeleton.Count; // the kind it is, with the ways of attaching that kind has
                Nbpf.Core.Maps.BpfMap<uint, ulong> hits = skeleton.Hits;
                Nbpf.Core.BpfRingBuf<PacketEvent> events = skeleton.Events; // typed: the program says what it sends, and the type is the program's own (the host references its project)
                program.TestRun(new byte[64]);
                return hits[0u];
            }

            public static ushort Default => CounterSkeleton.Defaults.Limit;

            // The event the program sent, read from the buffer by a consumer of the event's own type.
            public static string RunEvent()
            {
                using var skeleton = CounterSkeleton.Load(new CounterSkeleton.Options { Limit = 7 });
                skeleton.Count.TestRun(new byte[64]);
                var seen = "";
                using var stop = new System.Threading.CancellationTokenSource(System.TimeSpan.FromSeconds(10));
                skeleton.Events.Consume((scoped ref readonly PacketEvent e) =>
                {
                    seen = $"{e.Calls}:{e.Limit}";
                    stop.Cancel();
                }, stop.Token);
                return seen;
            }

            // A global the program writes, set by the host before a run and read after it: a property, not a lookup by name.
            public static ulong RunCalls()
            {
                using var skeleton = CounterSkeleton.Load();
                skeleton.Calls = 40;
                skeleton.Count.TestRun(new byte[64]);
                return skeleton.Calls;
            }
        }
        """;

    private string SkeletonHostDll => Path.Combine(HostDirectory, "bin", "Debug", "net10.0", "Host.dll");

    private void BuildSkeletonHost()
    {
        WriteProject(ConfiguredProgram, KernelDirectory);
        WriteHost(skeleton: true);
        File.WriteAllText(Path.Combine(HostDirectory, "Host.cs"), SkeletonHost);
        var (exit, output) = DotnetIn(HostDirectory, "build");
        Assert.True(exit == 0, output);
    }

    [Fact]
    public void A_host_gets_a_class_for_the_program_with_its_programs_maps_and_globals_as_members()
    {
        BuildSkeletonHost();

        var written = Directory.GetFiles(Path.Combine(HostDirectory, "generated"), "*.Skeleton.g.cs", SearchOption.AllDirectories);
        var source = File.ReadAllText(Assert.Single(written));
        Assert.Contains("namespace App", source);
        Assert.Contains("public sealed class CounterSkeleton", source);
        Assert.Contains("public ushort? Limit { get; init; }", source);
        Assert.Contains("public const ushort Limit = 5;", source);
        Assert.Contains("public ulong Calls", source);
        // A build takes nothing from the referenced project's source: the classes are of the objects it wrote.
        // The event is the program's own struct, which the host references: used as it is, not written a second time into the class.
        Assert.Contains("BpfRingBuf<global::PacketEvent> Events", source);
        Assert.DoesNotContain("public struct PacketEvent", source);
        Assert.Contains("GetManifestResourceStream(\"Nbpf/Sample/Counter.bpf.o\")", source);
        // The object the class reads is the one the build embedded: the resource name the generated code asks for is there.
        Assert.Contains("Nbpf/Sample/Counter.bpf.o", HostResources().Keys);
    }

    [Fact]
    public void A_map_of_a_generated_header_is_typed_with_that_header_on_the_host()
    {
        var types = Path.Combine(Root, "src", "Nbpf.Kernel.Types", "Nbpf.Kernel.Types.csproj");
        WriteProject("""
            using Nbpf.Kernel;
            using Nbpf.Kernel.Structs;

            [BpfObject]
            public static partial class Counter
            {
                [MaxEntries(1)] static ArrayMap<uint, Iphdr> last;

                [Xdp]
                public static XdpAction Count(XdpContext ctx)
                {
                    var slot = last.Lookup(0);
                    if (!slot.IsNull) ctx.Packet.TryRead(14, out slot.Value);
                    return XdpAction.Pass;
                }
            }
            """, KernelDirectory, extraReferences: $"""<ProjectReference Include="{types}" />""");
        WriteHost(skeleton: true);
        // This does not compile unless the class types the map with the kernel's header, not with a copy of it.
        File.WriteAllText(Path.Combine(HostDirectory, "Host.cs"), """
            namespace App;

            public static class Host
            {
                public static uint Source()
                {
                    using var skeleton = CounterSkeleton.Load();
                    Nbpf.Core.Maps.BpfMap<uint, Nbpf.Kernel.Structs.Iphdr> last = skeleton.Last;
                    return last[0u].Saddr;
                }
            }
            """);

        var (exit, output) = DotnetIn(HostDirectory, "build");

        Assert.True(exit == 0, output);
        var source = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(HostDirectory, "generated"), "*.Skeleton.g.cs", SearchOption.AllDirectories)));
        Assert.Contains("global::Nbpf.Kernel.Structs.Iphdr", source);
        Assert.DoesNotContain("public struct Iphdr", source);
    }

    [Fact]
    public void An_editors_background_build_of_a_host_hands_the_generator_the_last_builds_objects_for_what_its_source_cannot_give()
    {
        BuildSkeletonHost();

        // The background build of an editor compiles nothing. The generator there compiles the referenced program from its source, but a package's objects are
        // all there is of it, and so are the last build's of a program whose declarations do not compile just now: the build must still say where they are.
        var (exit, output) = DotnetIn(HostDirectory, "msbuild", "-t:ResolveReferences", "-p:DesignTimeBuild=true", "-getItem:AdditionalFiles");

        Assert.True(exit == 0, output);
        Assert.Contains("Counter.bpf.o.base64", output);
        Assert.Contains("\"NbpfAssembly\": \"Sample\"", output);
    }

    [Fact]
    public void A_changed_program_changes_the_class_with_the_next_build()
    {
        BuildSkeletonHost();
        Assert.Contains("Limit", File.ReadAllText(Directory.GetFiles(Path.Combine(HostDirectory, "generated"), "*.Skeleton.g.cs", SearchOption.AllDirectories).Single()));

        // The program's global is renamed: the host, which uses the old name, no longer builds, at the line that uses it.
        Thread.Sleep(1100);
        File.WriteAllText(Path.Combine(KernelDirectory, "Program.cs"), ConfiguredProgram.Replace("Limit", "Ceiling"));
        var (exit, output) = DotnetIn(HostDirectory, "build");

        Assert.NotEqual(0, exit);
        var errors = string.Join("\n", output.Split('\n').Where(l => l.Contains(" error ", StringComparison.Ordinal)).Distinct());
        Assert.True(Regex.IsMatch(output, @"Host\.cs\(\d+,\d+\): error CS\d+: .*Limit"), errors.Length > 0 ? errors : "no error lines; exit " + exit + "\n" + output[^Math.Min(output.Length, 3000)..]);
    }

    [KernelFact]
    public void The_generated_class_loads_the_program_and_the_host_can_set_what_the_program_was_compiled_with()
    {
        BuildSkeletonHost();
        var host = System.Reflection.Assembly.LoadFrom(SkeletonHostDll).GetType("App.Host")!;
        ulong Run(ushort? limit) => (ulong)host.GetMethod("Run")!.Invoke(null, [limit])!;

        Assert.Equal(5ul, Run(null));      // as compiled
        Assert.Equal(9ul, Run((ushort)9)); // set before the verifier saw it
        Assert.Equal((ushort)5, (ushort)host.GetProperty("Default")!.GetValue(null)!);
        Assert.Equal(41ul, (ulong)host.GetMethod("RunCalls")!.Invoke(null, null)!); // set to 40, and the program added one
        Assert.Equal("1:7", (string)host.GetMethod("RunEvent")!.Invoke(null, null)!);   // the first run, with the limit the host set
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
