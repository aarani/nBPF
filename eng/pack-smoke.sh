#!/usr/bin/env bash
# Builds a program, and an application that loads it, from the packages eng/pack.sh made, the way a user would: new projects that reference only the two meta packages,
# restored from the local feed alone (no nuget.org) into a package cache of its own, so nothing built earlier in this checkout can stand in for a package.
#
#   eng/pack.sh && eng/pack-smoke.sh [--run]
#
# Nothing is loaded into the kernel without --run. With it the application, as built and as published, loads a program, as root: for CI and for a machine you may
# break.
#
# The program has a BPF program that reads fields from three packages (the core types, Nbpf.Kernel.Types.Fs and Nbpf.Kernel.Types.Mm), an XDP program that reads
# generated packet headers, and an fentry,
# a kprobe and a tracepoint program with typed parameters (Nbpf.Kernel.Types.Net and .Tracepoints among them).
# It has to build to three object files, which proves the compiler and its targets arrive through Nbpf.Kernel.All, and the kernel types resolve across packages.
#
# A second project, an application that references the first and only Nbpf.Userspace.All (which has to bring the loader), then has to carry every object inside its
# own assembly: that is Nbpf.Core's targets arriving through the meta package (buildTransitive) and finding the first project's objects, which BpfObject.Load(typeof(Counter))
# looks for, and the class the generator (Nbpf.SourceGen, a dependency of Nbpf.Userspace.All) writes for each, which the application's code uses. The first project sets nothing for
# being built as Debug by the application, and the application is not made optimized. The application is then published with NativeAOT, with every warning an error (the AOT
# compiler comes from nuget.org), and with --run it loads the program both ways there too: by its type, which cannot ask the runtime who called, and through the generated class.
#
# Nbpf.Testing is what a program's tests reference: a third project, with that package alone (which has to bring the loader), builds a packet with it, reads it
# back, asks a requirement and compiles against a test run.
#
# Nbpf.Extensions.Hosting is what a service adds to Nbpf.Userspace.All: a fourth project puts the first one's program in a host, with a handler of events, a
# counter and a health check, and builds the host without starting it. Its Microsoft.Extensions.* packages come from nuget.org, the Nbpf ones from the feed.
#
# Last, Nbpf.Compiler.Tool is installed as a .NET tool from the same feed, and its nbpf-compiler compiles the first project's assembly too.
set -euo pipefail
cd "$(dirname "$0")/.."

root="$PWD"
version="${NBPF_VERSION:-$(cat artifacts/version.txt)}"
[ -d artifacts/packages ] || { echo "error: no artifacts/packages: run eng/pack.sh first" >&2; exit 1; }

dir=artifacts/smoke
rm -rf "$dir"
mkdir -p "$dir"
export NUGET_PACKAGES="$root/$dir/.packages"

cat > "$dir/nuget.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$root/artifacts/packages" />
  </packageSources>
</configuration>
XML

cat > "$dir/Smoke.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <NoWarn>CS0649;CS8618</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <Compile Remove="host/**;testing/**;service/**" />
    <PackageReference Include="Nbpf.Kernel.All" Version="$version" />
  </ItemGroup>
</Project>
XML

cat > "$dir/Program.cs" <<'CS'
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class Counter
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        // Packet headers from the core (Nbpf.Kernel.Types).
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Tcp) return XdpAction.Pass;
        if (!p.Has<Tcphdr>(34)) return XdpAction.Pass;
        ref var tcp = ref p.RefAt<Tcphdr>(34);
        if (tcp.Dest != 80) return XdpAction.Pass;
        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}

// Reads fields from three packages: task_struct (Nbpf.Kernel.Types), fs_struct (.Fs) and mm_struct (.Mm).
[BpfObject(License = "GPL")]
public static partial class Inspect
{
    [MaxEntries(3)] static ArrayMap<uint, ulong> seen;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(TracepointContext ctx)
    {
        var task = Vmlinux.CurrentTask();
        var pid = seen.Lookup(0);
        if (!pid.IsNull) pid.Value = (ulong)task.Pid;
        var umask = seen.Lookup(1);
        if (!umask.IsNull) umask.Value = (ulong)task.Fs.Umask;
        var mappings = seen.Lookup(2);
        if (!mappings.IsNull) mappings.Value = (ulong)task.Mm.MapCount;
        return 0;
    }
}

// One program of each tracing kind, typed: fentry and kprobe parameters from the kernel function's prototype, and a tracepoint's own context (Nbpf.Kernel.Types.Tracepoints).
[BpfObject(License = "GPL")]
public static partial class Trace
{
    [MaxEntries(3)] static ArrayMap<uint, ulong> seen;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull) entry.Value = value;
    }

    [Fentry("tcp_v4_connect")]
    public static int Connect(KPtr<Vmlinux.Sock> sk)
    {
        Store(0, sk.SkCommon.SkcDport);
        return 0;
    }

    [Kprobe("vfs_read")]
    public static int Read(KPtr<Vmlinux.File> file, ulong buffer, ulong count)
    {
        Store(1, count);
        return 0;
    }

    [Tracepoint("sched", "sched_process_exec")]
    public static int Exec(Tracepoints.Sched.SchedProcessExec ctx)
    {
        Store(2, (ulong)ctx.Pid);
        return 0;
    }
}
CS

( cd "$dir" && dotnet build -c Release --configfile nuget.config -nologo -v:m )

for object in Counter Inspect Trace; do
    file="$dir/bin/Release/net10.0/$object.bpf.o"
    [ -f "$file" ] || { echo "error: $file was not built" >&2; exit 1; }
    [ "$(head -c 4 "$file" | od -An -c | tr -d ' ')" = '177ELF' ] || { echo "error: $file is not an ELF file" >&2; exit 1; }
    echo "ok: $file ($(wc -c < "$file") bytes)"
done

# The application: Debug, like any other, with the loader from the meta package and the program's project as a reference.
mkdir -p "$dir/host"
cat > "$dir/host/Host.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <!-- For the publish below only: the build before it restores from the local feed alone, and NativeAOT's compiler is not in it. -->
    <PublishAot Condition="'\$(SmokeAot)' == 'true'">true</PublishAot>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Smoke.csproj" />
    <PackageReference Include="Nbpf.Userspace.All" Version="$version" />
  </ItemGroup>
</Project>
XML

cat > "$dir/host/Program.cs" <<'CS'
using Nbpf.Core.ObjectFile;

// Loading it needs Linux and BPF privileges: `dotnet Host.dll --load`. Without that, the check is that the object is a resource of this assembly, and that the generated class
// (from Nbpf.SourceGen, which arrives through Nbpf.Userspace.All: this only compiles if it did) has the program, the map and the options as typed members.
if (args.Contains("--load"))
{
    using var loaded = BpfObject.Load(typeof(Counter));
    Console.WriteLine($"ok: loaded by type, programs: {string.Join(", ", loaded.Programs.Keys)}");

    using var skeleton = Host.CounterSkeleton.Load(new Host.CounterSkeleton.Options());
    Console.WriteLine($"ok: loaded through the generated class, program {skeleton.Filter.Program.Type}, map of {skeleton.Drops.MaxEntries} entries");
}
else
{
    // Not run here, only compiled: the generated class has the program and the map as typed members.
    Action<Host.CounterSkeleton> members = skeleton =>
    {
        Nbpf.Core.XdpProgram filter = skeleton.Filter;
        Nbpf.Core.Maps.BpfMap<uint, ulong> drops = skeleton.Drops;
        GC.KeepAlive(filter);
        GC.KeepAlive(drops);
    };
    GC.KeepAlive(members);
    Console.WriteLine("ok: the generated class has its program and its map as typed members");
}

foreach (var name in new[] { "Nbpf/Smoke/Counter.bpf.o", "Nbpf/Smoke/Inspect.bpf.o", "Nbpf/Smoke/Trace.bpf.o" })
{
    using var stream = typeof(Program).Assembly.GetManifestResourceStream(name);
    if (stream is null) { Console.Error.WriteLine($"error: this assembly has no resource {name}"); return 1; }
    var magic = new byte[4];
    stream.ReadExactly(magic);
    if (magic[0] != 0x7f || magic[1] != (byte)'E' || magic[2] != (byte)'L' || magic[3] != (byte)'F') { Console.Error.WriteLine($"error: {name} is not an ELF file"); return 1; }
    Console.WriteLine($"ok: {name} ({stream.Length} bytes)");
}
return 0;
CS

( cd "$dir/host" && dotnet build --configfile ../nuget.config -nologo -v:m && dotnet bin/Debug/net10.0/Host.dll )

# For what also needs nuget.org (NativeAOT's compiler, the generic host): the Nbpf packages still come from the local feed alone.
cat > "$dir/nuget.mixed.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$root/artifacts/packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Nbpf.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML

# The same application published with NativeAOT: a trim or AOT warning of the loader or the generated class fails it.
( cd "$dir/host" && dotnet publish -c Release -o ../host.native -p:SmokeAot=true -p:RestoreConfigFile="$root/$dir/nuget.mixed.config" \
    -p:TreatWarningsAsErrors=true -p:TrimmerSingleWarn=false -nologo -v:q )
[ -x "$dir/host.native/Host" ] && ! [ -e "$dir/host.native/Host.dll" ] || { echo "error: the application was not published as a native executable" >&2; exit 1; }
"$dir/host.native/Host"
echo "ok: published the application with NativeAOT"

if [ "${1:-}" = "--run" ]; then
    for application in "dotnet $dir/host/bin/Debug/net10.0/Host.dll" "$dir/host.native/Host"; do
        # shellcheck disable=SC2086 # the command and its argument
        sudo env "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" $application --load
        echo "ok: loaded with $application"
    done
fi

# A program's tests: Nbpf.Testing alone, which needs no test framework.
mkdir -p "$dir/testing"
cat > "$dir/testing/Testing.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Nbpf.Testing" Version="$version" />
  </ItemGroup>
</Project>
XML

cat > "$dir/testing/Program.cs" <<'CS'
using Nbpf.Core;
using Nbpf.Kernel;
using Nbpf.Testing;

var frame = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, 53).Payload("hello").Build();
var packet = ParsedPacket.Parse(frame);
if (packet.Udp?.DestinationPort != 53 || !packet.ChecksumsValid) { Console.Error.WriteLine("error: the packet read back is not the one built"); return 1; }
// Not run here, only compiled: a test run of an XDP program loads it, which needs privileges.
Func<XdpProgram, XdpAction> run = program => program.Run(frame).Action;
GC.KeepAlive(run);
if (Requirements.KernelVersion("999.0") is null) { Console.Error.WriteLine("error: no kernel is that new"); return 1; }
Console.WriteLine($"ok: built and read a packet of {frame.Length} bytes");
return 0;
CS

( cd "$dir/testing" && dotnet build --configfile ../nuget.config -nologo -v:m && dotnet bin/Debug/net10.0/Testing.dll )

# A service: Nbpf.Extensions.Hosting beside the meta package.
mkdir -p "$dir/service"
cat > "$dir/service/Service.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Smoke.csproj" />
    <PackageReference Include="Nbpf.Userspace.All" Version="$version" />
    <PackageReference Include="Nbpf.Extensions.Hosting" Version="$version" />
    <PackageReference Include="Microsoft.Extensions.Hosting" Version="10.0.0" />
  </ItemGroup>
</Project>
XML

cat > "$dir/service/Program.cs" <<'CS'
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Nbpf.Extensions.Hosting;

// Starting it loads the program, which needs privileges: building it resolves every service the package added, and loads nothing.
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddBpf<Service.CounterSkeleton>(builder.Configuration.GetSection("Counter"))
    .AddCounter("counter.drops", s => s.Drops, unit: "{packet}")
    .AddHealthCheck();
using var host = builder.Build();
var services = host.Services.GetServices<IHostedService>().Count(s => s.GetType().Namespace!.StartsWith("Nbpf.", StringComparison.Ordinal));
if (services != 1) { Console.Error.WriteLine($"error: {services} hosted services of the package"); return 1; }
Console.WriteLine($"ok: a host with the program, and {BpfMetrics.MeterName}");
return 0;
CS

( cd "$dir/service" && dotnet build --configfile ../nuget.mixed.config -nologo -v:m && dotnet bin/Debug/net10.0/Service.dll )

# The command line as a .NET tool (Nbpf.Compiler.Tool), installed from the same feed and run on the program as built beside the application, where the assemblies of
# the packages it references are. Only commands that compile: verify would load the programs.
dotnet tool install Nbpf.Compiler.Tool --version "$version" --tool-path "$dir/tools" --configfile "$dir/nuget.config"
"$dir/tools/nbpf-compiler" dump "$dir/host/bin/Debug/net10.0/Smoke.dll" --no-il
"$dir/tools/nbpf-compiler" obj "$dir/host/bin/Debug/net10.0/Smoke.dll" --out "$dir/tool-objects"
for object in Counter Inspect Trace; do
    [ -s "$dir/tool-objects/$object.bpf.o" ] || { echo "error: the tool did not write $object.bpf.o" >&2; exit 1; }
done
echo "ok: the tool package runs"
