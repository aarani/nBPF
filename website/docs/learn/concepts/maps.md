---
title: "Maps: memory and conversation"
sidebar_label: Maps
sidebar_position: 5
---

# Maps: memory and conversation

A program runs, returns, and forgets. Its local variables are gone when it ends, and it has no heap to keep anything in. A **map**
is where it keeps things.

A map is a data structure that lives in the kernel. It does two jobs:

- **Memory.** What one run of the program writes, the next run can read. A counter, a table of blocked addresses, the time an
  operation started.
- **Conversation.** Your application can read and write the same map. That is how the program reports what it saw, and how the
  application gives it settings.

Maps are shared by everything that has them: several programs can use one map, and the program runs on many CPUs at once, so two
copies of your program can touch the same entry at the same moment. Use `Atomic.Add` to add to a shared number.

## Declaring a map

In nBPF a map is a `static` field of the `[BpfObject]` class. Its type says what kind of map it is and what it holds, and
`[MaxEntries]` says how large it is. The kernel sets aside the memory when the program is loaded, so every map has a fixed size.

```csharp
[MaxEntries(1024)] static HashMap<uint, ulong> byUser;
```

The field has no initializer. The compiler turns it into a map; it is never a .NET object.

Keys and values are plain data: integers, or structs made of integers and other such structs. Not strings, not classes.

## The kinds of map

| Type | What it is | Good for |
|---|---|---|
| `ArrayMap<uint, TValue>` | A fixed number of slots, numbered from 0. Every slot always exists | A few counters; a table indexed by a small number |
| `HashMap<TKey, TValue>` | Keys to values. Entries are added and deleted | Per-user, per-process or per-address state |
| `LruHashMap<TKey, TValue>` | A hash map that drops the entry used longest ago when it is full | Caches that must never refuse a new entry |
| `PerCpuArrayMap`, `PerCpuHashMap` | Each CPU has its own copy of every value | Very hot counters, with no contention between CPUs |
| `LpmTrieMap<TKey, TValue>` | Finds the longest prefix that matches a key | IP address ranges, such as `10.0.0.0/8` |
| `QueueMap<T>`, `StackMap<T>` | First in first out, last in first out | Handing work from one program to another |
| `RingBuffer<TEvent>` | A stream of records from the program to the application | Events: "this just happened" |
| `ProgramArray` | A table of programs to jump to | Splitting a large program into several |

## Using a map in a program

```csharp
var count = byUser.Lookup(uid);        // a reference to the value in the map, or nothing
if (count.IsNull)
{
    byUser.Update(uid, 1);             // add or replace
}
else
{
    Atomic.Add(ref count.Value, 1);    // change the value where it is
}

byUser.Delete(uid);
```

`Lookup` does not copy the value. It gives a reference into the map, so writing to `count.Value` changes the map.

## Using the same map from the application

The generated class has the map as a property with the same key and value types:

```csharp
ulong n = counter.ByUser[1000];                    // throws if the key is not there
if (counter.ByUser.TryGetValue(1000, out var m)) { }
counter.ByUser.Update(1000, 0);
counter.ByUser.Delete(1000);
foreach (var (uid, count) in counter.ByUser.Enumerate()) { }
```

`Enumerate()` asks the kernel for one entry at a time. For a large map, or many changes at once, there are methods that move
many entries in each call:

```csharp
var all = counter.ByUser.ReadAll();                 // every entry
var taken = counter.ByUser.ReadAndClear();          // every entry, removing it: for counters read every so often
counter.ByUser.UpdateMany(new Dictionary<uint, ulong> { [1000] = 0, [1001] = 0 });
counter.ByUser.DeleteMany([1000, 1001]);
```

They use the kernel's batch commands (from Linux 5.6) and, on an older kernel, do the same one entry at a time.

## Global variables

For a single number you do not need to declare a map. A `static` field of the class is a *global variable*. Behind the scenes the
compiler puts the globals in a map of their own, and the application reads and writes them as properties:

```csharp
static ulong execs;                       // in the program
```

```csharp
Console.WriteLine(hello.Execs);           // in the application
```

A `static readonly` field is a *setting*: the application may give it a value before the program is loaded, and after that it is
a constant. [Chapter 6](../tutorial/firewall.md) uses one.

## Ring buffers

A counter says how many. To say *what* happened, each time, a program writes a record into a ring buffer and the application
reads the records as they arrive:

```csharp
[MaxEntries(1 << 16)] static RingBuffer<ExecEvent> execs;   // in the program; the size is in bytes
...
execs.Output(e);
```

```csharp
events.Execs.Consume((scoped ref readonly ExecEvent e) => Console.WriteLine(e.Pid), stop.Token);   // in the application
```

If the application reads too slowly and the buffer fills, new records are dropped: the program never waits.
[Chapter 3](../tutorial/events.md) builds this.

Next: [helpers](helpers.md).

:::note Further reading
[Maps](https://docs.ebpf.io/linux/concepts/maps/) and every [map type](https://docs.ebpf.io/linux/map-type/) on docs.ebpf.io.
:::
