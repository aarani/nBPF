#!/usr/bin/env bash
# Builds a program from the packages eng/pack.sh made, the way a user would: a new project that references only the two meta packages, restored from the local
# feed alone (no nuget.org) into a package cache of its own, so nothing built earlier in this checkout can stand in for a package.
#
#   eng/pack.sh && eng/pack-smoke.sh
#
# The program has a BPF program that reads fields from three packages (the core types, Nbpf.Kernel.Types.Fs and Nbpf.Kernel.Types.Mm) and an XDP program, and
# a host class that uses the loader. It has to build to two object files, which proves the compiler and its targets arrive through Nbpf.Kernel.All, the kernel
# types resolve across packages, and Nbpf.Userspace.All brings the loader.
set -euo pipefail
cd "$(dirname "$0")/.."

root="$PWD"
version="${NBPF_VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}"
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
    <PackageReference Include="Nbpf.Kernel.All" Version="$version" />
    <PackageReference Include="Nbpf.Userspace.All" Version="$version" />
  </ItemGroup>
</Project>
XML

cat > "$dir/Program.cs" <<'CS'
using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Counter
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out EthHdr eth) || eth.Proto != EtherType.IPv4) return XdpAction.Pass;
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

// Host code: Nbpf.Userspace.All has to bring the loader.
public static class Host
{
    public static Type Loader => typeof(Nbpf.Core.ObjectFile.BpfObject);
}
CS

( cd "$dir" && dotnet build -c Release --configfile nuget.config -nologo -v:m )

for object in Counter Inspect; do
    file="$dir/bin/Release/net10.0/$object.bpf.o"
    [ -f "$file" ] || { echo "error: $file was not built" >&2; exit 1; }
    [ "$(head -c 4 "$file" | od -An -c | tr -d ' ')" = '177ELF' ] || { echo "error: $file is not an ELF file" >&2; exit 1; }
    echo "ok: $file ($(wc -c < "$file") bytes)"
done
