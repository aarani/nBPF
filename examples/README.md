# Examples

Programs that use nBPF the way anyone outside this repository would: from the packages on nuget.org, with no project
reference into `src/`. `examples/Directory.Build.props` is empty on purpose, so the repository's own build settings do not
reach them, and `examples/nuget.config` restores from nuget.org alone. They are not part of `nBPF.sln`. CI does not build the
Playground; it builds and runs the Tutorial, from the packages it has just packed, and `dotnet nbpf` runs the Tutorial, TestingPlatform and Network.

All ask for `0.1.0-preview.6`.

`Mistakes/` is the exception: programs that are wrong on purpose, with no project to build them. See [Mistakes](#mistakes).

## Tutorial

The code of the [tutorial on nbpf.io](https://nbpf.io/learn/tutorial/setup), which teaches eBPF and nBPF one small step at a time. `Kernel/` has one
`[BpfObject]` class for each chapter, and each `Host.<Chapter>/` is that chapter's application: its `Program.cs` is what the page tells the reader to put
in their own `Host/Program.cs`. `Tests/` is an xunit project that tests the firewall with `Nbpf.Testing`, the code of the how-to page on testing a program.
The pages show these files, and the website's build fails if a page and its file differ.

| Chapter | Object | What it teaches |
|---|---|---|
| 1 | `Hello` | A tracepoint program that counts execs in a global; load, attach, read |
| 2 | `Counter` | A hash map: execs by user |
| 3 | `Events` | A ring buffer of typed events, with a struct both sides share |
| 4 | `Family` | Kernel structures: `task_struct` and its parents, read with CO-RE |
| 5 | `Packets` | XDP: read packet headers, count by protocol |
| 6 | `Firewall` | XDP: drop a UDP port set by the application; `BPF_PROG_TEST_RUN` |
| 7 | `Timing` | A kprobe and a kretprobe on `kernel_clone`, joined by a map |
| 8 | `Debugging` | `bpf_trace_printk`, and catching the loader's exceptions |

```bash
cd examples/Tutorial/Host.Hello
dotnet build
sudo dotnet bin/Debug/net10.0/Host.dll
```

`eng/tutorial-smoke.sh` builds all of it from `artifacts/packages`; with `--run` it runs each application for a few seconds as root and checks its output, and
runs the tests, which is what CI does.

## TestingPlatform

The tutorial's firewall again, tested by test projects of Microsoft.Testing.Platform, which are executables of their own and need no
`Microsoft.NET.Test.Sdk`: `MSTest/` and `Xunit/` (xunit v3), over `Tutorial/Kernel/`. `eng/tool-demo.sh` runs them in QEMU on the target kernel,
on Linux, macOS and Windows:

```bash
dotnet nbpf test examples/TestingPlatform --kernels target
```

## Network

Tests on a real link: a network namespace on the other end of a veth pair, set up with `ip`, `tc`, `nft` and `iptables`, with the tutorial's firewall
attached to it and a datagram sent at it. They need root, and `eng/tool-demo.sh` runs them in QEMU on every supported kernel (the one that attaches the
program skips below 5.15):

```bash
dotnet nbpf test examples/Network
```

Run directly on Linux (`sudo -E dotnet test examples/Network`) they make their namespace on your machine, and delete it; the firewall rules they write are
inside it.

## Mistakes

One C# file for each mistake the compiler catches, to look at in the [browser playground](../playground/README.md), which opens each as a kernel project
of its own. There is no project here, and nothing builds them: every one is an error. The line that is wrong ends in `// error NBPF…`, and the
playground's tests (`playground/Tests`) check that each file raises exactly the errors it is marked with.

| File | The mistake | Error |
|---|---|---|
| `Allocation.cs` | An object created in a program | `NBPF2001` |
| `MissingNullCheck.cs` | A map entry used without asking whether it is there | `NBPF1001` |
| `TooMuchStack.cs` | More local variables than a program has room for | `NBPF2009` |
| `UnboundedLoop.cs` | A loop the kernel could not know ends | `NBPF6001` |
| `UncheckedPacket.cs` | A byte of a packet read without asking whether the packet is that long | `NBPF1003` |

## Playground

A grab bag of BPF programs written in C#, to exercise as much of the compiler and the loader as one small project can. It is
two projects, the way an application that uses nBPF is: `Kernel/` (`Playground.Kernel`, a library of `[BpfObject]` classes,
compiled to one `.bpf.o` each by `dotnet build`) and `Host/` (`Playground`, an ordinary application that references it).
The host's build carries the objects inside its own assembly and writes a typed class for each, `LoopsSkeleton`, `WireSkeleton`,
`SchedSkeleton` and `HypervisorSkeleton`, so the host reaches programs, maps and globals by name and type
(`wire.Observe.Attach("eth0")`, `wire.ByProtocol[17]`, `wire.Seen`) and no `.bpf.o` file is looked for at run time. The structs the
programs send (`DatagramEvent`, `ExecEvent`, `CloneEvent`) are declared once, in `Kernel/`, and the host uses the same types.

| Object | Program type | What it does |
|---|---|---|
| `Loops` | XDP, eight programs | Every loop shape the compiler can prove bounded: constant, masked, checked before the loop, counting down, strided, nested, capped by a step count, one read per iteration. The host runs each with `BPF_PROG_TEST_RUN` and compares the result with the same loop in C#. |
| `Wire` | XDP, two programs | `Observe` counts IPv4 packets by protocol and reports UDP datagrams (scanning up to 32 payload bytes in a bounded loop) through a typed ring buffer; `Guard` drops a dead TTL, an oversized ping and a blocked port, and counts why. The host sets `WatchPort` and `BlockedPort` as options of `WireSkeleton.Load` and reads the program's `seen` global as a property. |
| `Sched` | tracepoint `sched_process_exec`; kprobe and kretprobe on `kernel_clone` | Reads `task_struct` and `mm_struct` fields (two kernel type packages, relocated against the running kernel's BTF) at every exec. The kprobe stamps every new process and thread (`fork`, `vfork` and `clone` all end in `kernel_clone`) when it begins and the kretprobe, which sees the return value, reports the child and how long the call took, or counts the failure in a global. |
| `Hypervisor` | tracepoints `kvm_entry`, `kvm_exit`, `kvm_userspace_exit` | Per vCPU thread: how often it leaves its guest, how many exits go on to the VMM in userspace, how long it runs the guest, and a log2 histogram of those runs (a loop that halves a number, at most 39 rounds). |

### Run it

Needs the .NET 10 SDK, Linux 5.15 or newer, and root (or `CAP_BPF`, `CAP_PERFMON` and `CAP_NET_ADMIN`):

```bash
cd examples/Playground/Host
dotnet build -c Release          # builds Kernel/ first; the objects are inside Playground.dll
sudo dotnet bin/Release/net10.0/Playground.dll
```

```text
Playground [--watch SECONDS]     self-test Loops and Wire, then watch Sched and Hypervisor (default 5 s)
Playground --xdp INTERFACE       attach Wire's Observe to an interface and print UDP datagrams until Ctrl-C
```

On a Mac, `./run-linux.sh` does the same in a privileged Linux container (Apple's `container`, docker otherwise) and
passes its arguments on. Apple's default kernel has no tracing and no kernel BTF, so there `Loops` and `Wire` run and
`Sched` and `Hypervisor` say why they were skipped. `CONTAINER_KERNEL=<vmlinux> ./run-linux.sh` boots a kernel with tracing
(the one `eng/build-kernel.sh` builds; see `eng/container-runtime.sh`).

What has been run: `Loops` and `Wire` on Apple's kernel and on 6.18; `Sched` on 6.18 (it loads, attaches the tracepoint and both
probes, and reads the right fields: the pids, the command name `true` and the mapping count of every process the host started,
and a clone event, with the time `kernel_clone` took, for each new process and thread). `Hypervisor` loads on 6.18, so
the verifier accepts it, but that kernel has no KVM, so its tracepoints do not exist there and the program has not yet counted a
real guest exit. A host that runs virtual machines is where it shows numbers.
