---
title: Test a program
sidebar_position: 4
---

# Test a program

A packet program can be tested without sending a packet: the kernel runs a loaded program on bytes you give it (`BPF_PROG_TEST_RUN`) and hands back the
verdict and the packet as the program left it. Nothing is attached, so a test cannot disturb the machine's network. `Nbpf.Testing` builds the packets, runs
the program and reads what comes out.

## A test project

This project tests the firewall of the tutorial's [chapter 6](../tutorial/firewall.md). It references the project with the BPF program, the loader and
`Nbpf.Testing`, plus the test framework you like; the example uses xunit.

<!-- sample: examples/Tutorial/Tests/Tests.csproj -->
```xml title="Tests/Tests.csproj"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Kernel/Kernel.csproj" />
    <PackageReference Include="Nbpf.Userspace.All" Version="0.1.0-preview.6" />
    <PackageReference Include="Nbpf.Testing" Version="0.1.0-preview.6" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>
</Project>
```

## Skip what cannot run

Loading a program needs Linux and privileges. A test on a machine without them should be skipped, with the reason, and not fail. `Requirements` has a check
for each need, which returns `null` when it is met and the reason when it is not. `Nbpf.Testing` references no test framework, so the attribute is yours:

<!-- sample: examples/Tutorial/Tests/BpfFactAttribute.cs -->
```csharp title="Tests/BpfFactAttribute.cs"
using Nbpf.Core.Native;
using Nbpf.Testing;
using Xunit;

namespace Tests;

// A test that loads a program: skipped, with the reason, where it cannot be (not Linux, no privileges, too old a kernel).
public sealed class BpfFactAttribute : FactAttribute
{
    public BpfFactAttribute() => Skip = Requirements.All(
        Requirements.ProgramType(BpfProgType.Xdp),
        Requirements.KernelVersion("5.15"));
}
```

There are checks for the program and map types and the features of the running kernel, its version, kernel BTF, tracefs, bpffs, cgroup v2, `::1` and the
processor architecture. With NUnit or MSTest, call them where those frameworks ignore a test (`Assert.Ignore`, `Assert.Inconclusive`).

## The tests

<!-- sample: examples/Tutorial/Tests/FirewallTests.cs -->
```csharp title="Tests/FirewallTests.cs"
using Nbpf.Kernel;
using Nbpf.Testing;
using Xunit;

namespace Tests;

public class FirewallTests
{
    private const ushort Blocked = 9999;

    // A frame from 10.0.0.1 to 10.0.0.2 with a UDP datagram in it. Lengths and checksums are worked out.
    private static PacketBuilder Datagram(ushort port) => new PacketBuilder()
        .Ethernet()
        .IPv4("10.0.0.1", "10.0.0.2")
        .Udp(40000, port)
        .Payload("hello");

    [BpfFact]
    public void Drops_the_blocked_port_and_counts_it()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        var run = firewall.Filter.Run(Datagram(Blocked).Build());

        Assert.Equal(XdpAction.Drop, run.Action);
        Assert.Equal(1ul, firewall.Dropped);
    }

    [BpfFact]
    public void Passes_another_port_and_leaves_the_packet_alone()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });
        var frame = Datagram(53).Build();

        var run = firewall.Filter.Run(frame);

        Assert.Equal(XdpAction.Pass, run.Action);
        Assert.Equal(frame, run.Data);
        Assert.Equal(53, run.Packet.Udp!.DestinationPort);
        Assert.True(run.Packet.ChecksumsValid);
        Assert.Equal(0ul, firewall.Dropped);
    }

    [BpfFact]
    public void Finds_the_port_behind_IPv4_options()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });
        // Four no-operation options: the UDP header starts four bytes further on.
        var frame = new PacketBuilder()
            .Ethernet()
            .IPv4("10.0.0.1", "10.0.0.2", ip => ip.Options = [1, 1, 1, 1])
            .Udp(40000, Blocked)
            .Build();

        Assert.Equal(XdpAction.Drop, firewall.Filter.Run(frame).Action);
    }
}
```

Each test loads the program afresh, so its maps and globals start from nothing. Run them as root, on Linux:

```bash
sudo dotnet test Tests
```

## Packets

`PacketBuilder` stacks headers from the outside in: `Ethernet`, `Vlan`, `Arp`, `IPv4`, `IPv6` and its extension headers, `Tcp`, `Udp`, `Icmp`, `Icmpv6`,
`Vxlan`, `Geneve` and `Payload`. Lengths, type fields and checksums follow from what comes after. To make a bad packet, set the field yourself:

```csharp
var frame = new PacketBuilder()
    .Ethernet()
    .IPv4("10.0.0.1", "10.0.0.2", ip => ip.Checksum = 0xdead)
    .Tcp(49152, 80, TcpFlags.Syn, tcp => tcp.Options = [TcpOption.MaximumSegmentSize(1460)])
    .Build();
```

`BuildFragments` splits a packet into IP fragments. `ParsedPacket.Parse` reads a frame back: a property for each header, `Inner` for the packet in a tunnel,
and for each checksum whether it is right. That is how to assert a rewrite such as NAT:

```csharp
var run = program.Run(frame);                     // a TcProgram
Assert.Equal(TcAction.Ok, run.Action);
Assert.Equal(IPAddress.Parse("10.0.0.99"), run.Packet.IPv4!.Destination);
Assert.True(run.Packet.ChecksumsValid);
```

## What can be run

`Run` is there for each program type the kernel can test-run. The typed programs of a skeleton have it; for a `BpfProgram` of `BpfObject`, wrap it
(`new XdpProgram(obj.Programs["filter"])`).

| Program | What goes in | What comes out | Kernel |
|---|---|---|---|
| XDP | a frame; ingress interface, queue, metadata, repeat, live frames | `XdpAction`, the frame, the metadata | 5.4; context 5.15; live frames 5.18 |
| tc | a frame; mark, priority, `cb` and the rest of `__sk_buff`, repeat, how much of the frame is linear | `TcAction`, the frame, the context | 5.4; most context fields 5.10; a part in fragments 6.19 |
| socket filter, cgroup_skb, lwt | a frame, as for tc (lwt takes none in fragments) | bytes kept, allowed or not, `BpfRetCode`; the packet from its network header | 5.4 |
| flow dissector | a frame and flags | the verdict (before 6.1, `Ok` or `Drop` only) and the flow keys | 5.4 |
| sk_lookup | the two ends and the protocol | `SkAction` and the socket chosen | 5.13 |
| netfilter | a frame and a hook | `NfVerdict` | 6.4 |
| raw tracepoint | the arguments, a CPU | the return value | 5.10 |
| fentry, fexit, fmod_ret | nothing: the kernel calls its test functions | what the attached programs made of them | 5.5; fmod_ret 5.10, and before 6.2 only with `CONFIG_FUNCTION_ERROR_INJECTION` |
| syscall | a context struct | the return value and the context | 5.14 |
| struct_ops | the operation's arguments (the kernel's `bpf_dummy_ops` only) | the return value and the state | 5.16 |

The kernel has no test run for tracepoint, kprobe, uprobe, perf_event, LSM, sockmap, sock_ops and the other cgroup programs. Test those by attaching them and
causing the event.

## On other kernels, and from Windows or macOS

These tests load into the kernel of the machine they run on. [Test on every kernel](test-on-every-kernel.md) runs the same project in virtual machines, on
every supported kernel, from Linux, macOS or Windows.
