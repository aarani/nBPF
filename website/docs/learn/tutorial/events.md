---
title: "3. Send events to your application"
sidebar_label: "3. Send events"
sidebar_position: 3
---

# 3. Send events to your application

[Open this chapter in VS Code, in your browser](/playground?sample=Events)

Counters tell you how many. Often you want each event itself, as it happens: *this* program was started, by *this* user. For that
the program writes records into a **ring buffer**, and the application reads them as they arrive.

## Step 1: write the program

Create `Kernel/Events.cs`:

<!-- sample: examples/Tutorial/Kernel/Events.cs -->
```csharp title="Kernel/Events.cs"
using System.Runtime.CompilerServices;
using Nbpf.Kernel;

/// <summary>Sixteen bytes, the size of a command name in the kernel.</summary>
[InlineArray(16)]
public struct Name16
{
    private byte first;
}

/// <summary>What the program sends for every exec. The application reads this very type.</summary>
public struct ExecEvent
{
    public uint Pid;
    public uint Uid;
    public Name16 Command;
}

[BpfObject(License = "GPL")]
public static partial class Events
{
    // 64 KiB of ring buffer. The size is in bytes and must be a power of two.
    [MaxEntries(1 << 16)] static RingBuffer<ExecEvent> execs;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        ExecEvent e = default;
        e.Pid = (uint)(Bpf.GetCurrentPidTgid() >> 32);
        e.Uid = (uint)Bpf.GetCurrentUidGid();
        Bpf.GetCurrentComm(ref e.Command);

        execs.Output(e);
        return 0;
    }
}
```

What is new:

- **`ExecEvent`** is the record. It is an ordinary struct of plain data, and it is `public` because the application will use this
  very type: the layout is declared once, for both sides.
- **`Name16`** is sixteen bytes in a row. A program has no strings and no arrays, so a piece of text is a fixed-size block of bytes
  inside a struct. `[InlineArray(16)]` is the C# way to declare one.
- **`RingBuffer<ExecEvent>`** is the ring buffer. For this kind of map `MaxEntries` is its size in bytes, and it must be a power
  of two that is a multiple of the memory page size: `1 << 16` is 64 KiB.
- **`ExecEvent e = default`** makes the record on the program's stack, zeroed. The verifier refuses to send memory that was never
  written.
- **`Bpf.GetCurrentComm(ref e.Command)`** is a helper that fills a buffer with the name of the running program. The size is taken
  from the type, so there is no length to get wrong.
- **`execs.Output(e)`** copies the record into the ring buffer. If the buffer is full the record is dropped: a program never waits.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Events/Program.cs -->
```csharp title="Host/Program.cs"
using System.Text;
using Host;

using var events = EventsSkeleton.Load();
using var attachment = events.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Watching new programs. Press Ctrl-C to stop.");

// Blocks, and calls the handler for every event, until Ctrl-C.
events.Execs.Consume(
    (scoped ref readonly ExecEvent e) => Console.WriteLine($"pid {e.Pid,-8} user {e.Uid,-6} {Text(e.Command)}"),
    stop.Token);

static string Text(in Name16 name) => Encoding.UTF8.GetString(name).TrimEnd('\0');
```

- **`events.Execs`** is the ring buffer, already typed: it delivers `ExecEvent`s.
- **`Consume`** blocks. It sleeps while there is nothing to read, calls your handler for each record, and returns when the token
  is cancelled. The record is handed over by reference, straight from the buffer's memory, with no copy: that is why the handler's
  parameter is `scoped ref readonly`.
- **`Text`** turns the sixteen bytes into a string. This is the application, so the whole of .NET is available again.

`ReadAllAsync` is the same thing as an `await foreach` stream, if you prefer that to a callback.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

Run commands in another terminal:

```text
Watching new programs. Press Ctrl-C to stop.
pid 41822    user 1000   ls
pid 41823    user 1000   date
pid 41830    user 0      sudo
```

## Counters or events?

Use a counter in a map when you only need totals: the kernel does the adding and the application reads when it likes. Use events
when each one matters. Events cost more, since each crosses from the kernel to your process, so for something that happens a
million times a second, count in the kernel and report the totals.

## Try it

- Report only one user: return early unless `e.Uid` is yours.
- Add the time to the event with `Bpf.KtimeGetNs()`, and print how long ago each exec was.

Next: [read the kernel's structures](kernel-structures.md).
