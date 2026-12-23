---
title: "The verifier: why programs have rules"
sidebar_label: The verifier
sidebar_position: 4
---

# The verifier: why programs have rules

Your program runs inside the kernel, with the kernel's power. If it could read any memory, loop forever or crash, eBPF would be as
dangerous as a kernel module. So before the kernel accepts a program, a component called the **verifier** reads it and decides
whether it is safe. If the verifier cannot *prove* that it is, the program is refused and never runs.

This happens once, when the program is loaded. After that there are no checks while it runs, which is why eBPF programs are fast.

## What it checks

The verifier follows every path through the program and keeps track of what each value can be. Among its rules:

- **The program ends.** Every loop needs a limit the verifier can see.
- **Memory is only read where the program may read it.** Before reading a packet, the program must have checked that the bytes
  are inside the packet.
- **A pointer that may be null is tested first.** Looking up a key in a map gives nothing when the key is not there, and the
  program must check before it uses the result.
- **Nothing is read before it is written.**
- **Only allowed calls.** A program may call the [helpers](helpers.md) its program type allows, and nothing else.
- **What is taken is given back.** If the program reserves space in a ring buffer, every path must submit or discard it.

A program can be correct and still be refused, because the verifier could not follow the reasoning. Learning eBPF is in good part
learning to write code the verifier can follow.

## What nBPF does about it

The verifier works on bytecode and reports what it dislikes in terms of registers and instruction numbers. That is hard to read
when the code you wrote was C#. nBPF moves as much of this as it can to **compile time**:

- The compiler checks the common rules itself and reports a broken one as an ordinary build error, at the line of your C#.
- The API is shaped so the right code is the natural code.

Take the null rule. A map lookup returns a `MapValue<T>`, and you must ask `IsNull` before you touch `Value`:

```csharp
var count = byUser.Lookup(uid);
if (!count.IsNull)
    Atomic.Add(ref count.Value, 1);
```

Leave the check out, and the build stops with this:

```text
Counter.cs(13,9): error NBPF1001: possible null dereference: reading Value of the result of byUser.Lookup() on a path where it
may be null; add a null check after the lookup (if (!value.IsNull) ...).
```

The same happens for packets. `packet.TryRead(out Ethhdr eth)` checks the bounds and reads in one step, so there is no unchecked
read to get wrong, and a raw read that is not covered by a check is `NBPF1004`.

And for loops. This one has a limit the compiler can see, so it is accepted:

```csharp
for (var i = 0; i < 16; i++) { ... }
```

A loop that runs up to a number nobody has bounded is `NBPF6001`, and the message lists the ways to give it a bound.

## What C# you can use

Because of these rules, and because BPF has no heap and no runtime, a program is written in a subset of C#:

| You can use | You cannot use |
|---|---|
| Integers, `bool`, enums, structs | `string`, `object`, classes, arrays, anything allocated with `new` |
| `if`, `switch`, `for` and `while` with a visible bound | Unbounded loops, recursion |
| `static` methods of your own | Virtual calls, interfaces, delegates, lambdas |
| Local variables, up to 512 bytes of stack in all | `try`, `throw`, `checked` |
| The members of `Nbpf.Kernel`: maps, `Bpf.*` helpers, `Atomic`, packet and kernel types | The .NET class library: `Console`, `Math`, LINQ, collections |

None of this applies to your application, which is ordinary .NET code.

The compiler cannot foresee everything, so a program that builds can still be refused by the real verifier when it is loaded.
[Chapter 8](../tutorial/when-it-fails.md) of the tutorial shows how to read that.

Next: [maps](maps.md).

:::note Further reading
[The verifier](https://docs.ebpf.io/linux/concepts/verifier/) and [loops](https://docs.ebpf.io/linux/concepts/loops/) on docs.ebpf.io.
:::
