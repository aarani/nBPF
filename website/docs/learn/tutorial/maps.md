---
title: "2. Remember things in a map"
sidebar_label: "2. Remember things in a map"
sidebar_position: 2
---

# 2. Remember things in a map

[Open this chapter in VS Code, in your browser](/playground?sample=Counter)

One number is not much. In this chapter the program counts new programs *for each user*, which needs a table: a
[map](../concepts/maps.md).

## Step 1: write the program

Create `Kernel/Counter.cs`. Leave `Hello.cs` where it is: a project can hold many `[BpfObject]` classes, and each is compiled to
its own object file.

<!-- sample: examples/Tutorial/Kernel/Counter.cs -->
```csharp title="Kernel/Counter.cs"
using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Counter
{
    // User id -> how many programs that user has started.
    [MaxEntries(1024)] static HashMap<uint, ulong> byUser;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        // The helper returns the group id in the high 32 bits and the user id in the low 32.
        var uid = (uint)Bpf.GetCurrentUidGid();

        var count = byUser.Lookup(uid);
        if (count.IsNull)
        {
            // The first program this user starts: there is no entry yet, so make one.
            byUser.Update(uid, 1);
        }
        else
        {
            Atomic.Add(ref count.Value, 1);
        }

        return 0;
    }
}
```

What is new:

- **`HashMap<uint, ulong> byUser`** declares a hash map from a user id to a count. **`[MaxEntries(1024)]`** is its capacity: the
  kernel reserves the memory when the program is loaded, so every map needs one. The field has no initializer; the compiler makes
  the map.
- **`Bpf.GetCurrentUidGid()`** is a [helper](../concepts/helpers.md): a function the kernel offers to programs. It returns two
  numbers packed into one, and the cast to `uint` keeps the low half, the user id.
- **`byUser.Lookup(uid)`** looks the key up. It gives a reference to the value *inside the map*, or nothing if the key is not there.
- **`count.IsNull`** is the check you must make before touching `count.Value`. Without it the build fails with `NBPF1001`, because the
  kernel's verifier would refuse the program.
- **`byUser.Update(uid, 1)`** adds the entry, or replaces it if it is there.
- **`Atomic.Add(ref count.Value, 1)`** changes the value in place. There is nothing to write back.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Counter/Program.cs -->
```csharp title="Host/Program.cs"
using Host;

using var counter = CounterSkeleton.Load();
using var attachment = counter.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Counting new programs by user. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
{
    Console.WriteLine("user id   programs started");
    foreach (var (uid, count) in counter.ByUser.Enumerate())
        Console.WriteLine($"{uid,7}   {count}");
}
```

`counter.ByUser` is the same map, as a `BpfMap<uint, ulong>`: the build read the key and value types from the object file.
`Enumerate()` walks every entry.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

Run commands in another terminal, some as yourself and some with `sudo`:

```text
user id   programs started
      0   12
   1000   5
```

User 0 is root. Your own id is what `id -u` prints.

## The map from the application's side

The application can do more than read everything:

```csharp
if (counter.ByUser.TryGetValue(1000, out var mine))
    Console.WriteLine($"I started {mine}");

counter.ByUser.Update(1000, 0);   // reset my count
counter.ByUser.Delete(0);         // forget root
```

The program sees these changes at once: it is the same memory.

## Try it

- Reset every count after printing it, so each line shows the last two seconds only.
- Count by process id instead: `(uint)(Bpf.GetCurrentPidTgid() >> 32)`.
- Remove the `if (count.IsNull)` branch and read the error the build gives you.

Next: [send events to your application](events.md).
