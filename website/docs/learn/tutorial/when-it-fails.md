---
title: "8. When something fails"
sidebar_label: "8. When something fails"
sidebar_position: 8
---

# 8. When something fails

[Open this chapter in VS Code, in your browser](/playground?sample=Debugging)

There are three moments at which things go wrong, and each has its own kind of message.

| When | Who says no | What you see |
|---|---|---|
| `dotnet build` | The nBPF compiler | A build error `NBPF....` at a line of your C# |
| `Load()` | The kernel | An exception: the verifier refused a line of your C#, or you lack permission |
| `Attach()` | The kernel | An exception: the hook is not there |

## At build time: NBPF errors

The compiler checks what it can before the kernel ever sees the program. The errors are ordinary build errors, so your editor
underlines them. The first digit of the number tells you the kind:

| Code | Kind | Typical cause |
|---|---|---|
| `NBPF1...` | Something the verifier would refuse | A map value used without `IsNull`; a packet read with no bounds check |
| `NBPF2...` | C# that has no meaning in a program | `new`, a string, a call into the .NET class library, `try`, recursion |
| `NBPF3...` | A problem with a declaration | A map with no `[MaxEntries]`; a `[BpfObject]` class that is not `static` |
| `NBPF4...` | Something the compiler cannot translate yet | |
| `NBPF5...` | A helper your target does not have | A helper newer than the target kernel, or not allowed for this program type |
| `NBPF6...` | A loop with no visible end | `for (i = 0; i < n; i++)` where nothing limits `n` |

The messages say what to do. For example:

```text
Counter.cs(12,27): error NBPF6001: this loop has no bound the compiler can prove, so the verifier would have to walk it until it
gave up. Count with a variable that moves by a constant and stop at a value that is bounded: a constant (`i < 64`), a clamped value
(`i < (n & 63)`), a value checked before the loop (`if (n > 64) return ...;`), or add a counter to the condition
(`while (cond && steps < 64)`).
```

The helper checks are made against Linux 5.15 unless you name another kernel: `dotnet build -p:NbpfTargetKernel=6.1`.

To see them without installing anything, open a program that makes the mistake, fix it, and watch the error go:

- [a loop with no visible end](/playground?sample=UnboundedLoop)
- [a map value used without `IsNull`](/playground?sample=MissingNullCheck)
- [a packet read with no bounds check](/playground?sample=UncheckedPacket)
- [an object created in a program](/playground?sample=Allocation)
- [more than the stack holds](/playground?sample=TooMuchStack)

## At load time: the verifier

A program that builds can still be refused by the kernel, because the real verifier checks more than the compiler can predict, and
the machine you deploy to can run another kernel than yours. `Load()` then throws a `BpfVerifierException` whose message begins with
the line of your C# where the kernel stopped and what to change there. The other exception you will meet early is
`BpfPermissionException`: you are not root.

<!-- sample: examples/Tutorial/Host.Debugging/Program.cs -->
```csharp title="Host/Program.cs"
using Host;
using Nbpf.Core.Native;

try
{
    using var debugging = DebuggingSkeleton.Load();
    using var attachment = debugging.OnExec.Attach();

    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    Console.WriteLine("Attached. In another terminal: sudo cat /sys/kernel/tracing/trace_pipe");
    stop.Token.WaitHandle.WaitOne();
}
catch (BpfVerifierException e)
{
    // The kernel refused the program. The message begins with the line of your C# and what to change there;
    // the kernel's own log follows it.
    Console.WriteLine($"The verifier refused {e.ProgramName}:");
    Console.WriteLine(e.Message);
}
catch (BpfPermissionException)
{
    Console.WriteLine("Not allowed to load BPF programs. Run as root.");
}
```

To see one, change `License = "GPL"` to `License = "Proprietary"` in `Kernel/Debugging.cs` (shown below) and run again:
`Bpf.TracePrintk` is only for GPL programs, which the compiler does not check and the kernel does.

```text
The verifier refused OnExec:
/home/you/nbpf-tutorial/Kernel/Debugging.cs(12,9): 'bpf_trace_printk' may only be called from a GPL-licensed program, and this
object's license is 'Proprietary'. Declare [BpfObject(License = "GPL")] on the class, or avoid the helper (the kernel said: cannot
call GPL-restricted function from non-GPL compatible program).
The BPF verifier rejected the program.
--- verifier log ---
...
```

The first line is what to read. The verifier's log under it is a listing of BPF instructions with the state of every register, and it
is there for when the first line is not enough. The exception has the parts on their own too: `SourceFile`, `SourceLine`,
`SourceColumn`, `Explanation` and `VerifierLog`. A kernel that lacks something a program uses throws
`BpfFeatureUnsupportedException`, and a program too large to verify `BpfProgramTooLargeException`; their messages begin the same
way. The line and the advice come with the release after `0.1.0-preview.6`: with that one, the message has the log alone.

The same check can run before your application does: build with verification turned on, on a Linux machine as root, and the build
itself loads each program into the kernel and reports a refusal as an `NBPF7...` error at the C# line it came from.

```bash
sudo dotnet build Kernel -p:NbpfVerify=true
```

If you find a program that builds without errors and is then refused, the compiler missed something it should have caught.
Please [report it](https://github.com/aarani/nBPF/issues).

## At attach time

`Attach()` throws when the hook does not exist on this machine:

- a tracepoint or a kernel function with that name is not in this kernel;
- the tracing file system is not mounted (it should be at `/sys/kernel/tracing`);
- the network interface name is wrong.

The exceptions derive from `BpfException`, so an application that can live without one of its programs catches that and
continues.

## Seeing inside a running program

You cannot put a breakpoint in the kernel. The simplest tool is a print. `Bpf.TracePrintk` writes a line to the kernel's trace
log:

<!-- sample: examples/Tutorial/Kernel/Debugging.cs -->
```csharp title="Kernel/Debugging.cs"
using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Debugging
{
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        var uid = (uint)Bpf.GetCurrentUidGid();

        // A line in the kernel's trace log, in the style of C's printf.
        Bpf.TracePrintk("exec by user %d\n", uid);
        return 0;
    }
}
```

Run the application above, and read the log in another terminal:

```bash
sudo cat /sys/kernel/tracing/trace_pipe
```

```text
            bash-42310   [003] ...21  5120.403118: bpf_trace_printk: exec by user 1000
```

The format string must be a literal, with C's conversions (`%d`, `%u`, `%x`, `%llu`, `%s`) and up to a few integer arguments. It
is slow and shared by everything on the machine, so use it while developing and take it out afterwards.

Other things that help:

- **Count.** A global that you bump on each branch tells you which way the program went.
- **`TestRun`**, for packet programs: feed the program an exact packet and look at what it returns
  ([chapter 6](firewall.md)).
- **Look at the bytecode.** See [what the compiler made](../how-to/inspect.md).

## Where to go next

You have now used every main idea of eBPF: hooks, the verifier, maps, helpers, events, kernel data, packets and probes.

- [`examples/Playground`](/guide/examples) in the repository has larger programs: bounded loops of every shape, a packet
  observer, and tracing of the scheduler and of virtual machines.
- The [API reference](/api) documents every map type, helper and attribute. Start with
  [`Nbpf.Kernel`](/api/Nbpf.Kernel) for programs and [`Nbpf.Core`](/api/Nbpf.Core) for applications.
- [What does not work yet](/guide/overview#what-does-not-work-yet) lists what the compiler cannot do.
- [docs.ebpf.io](https://docs.ebpf.io) is the reference for eBPF itself: every program type, map type and helper.
