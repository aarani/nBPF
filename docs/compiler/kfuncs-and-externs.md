# Kernel functions (kfuncs) and externs

## The loader's side: externs

The loader resolves what an object declares with `__ksym` and `__kconfig` (libbpf's externs): kernel functions by name
in the running kernel's BTF, or else a loaded module's (without a `___flavour` suffix, as libbpf; a module's kfunc is
called through the program's fd array, 5.16), typed variables likewise, untyped symbols from `/proc/kallsyms`, and
configuration values into a read-only map (weak ones the kernel lacks are zero). Tested on real kernels (`ExternTests`,
`KernelKfuncTests`, `KernelKfuncProgramTests`).

## Stubs

`Nbpf.Kernel.Types` has `Kfuncs.*`: conntrack, task, cgroup and cpumask references, RCU locks, dynptrs, packet slices,
open-coded iterators, crypto, work queues, casts, allocated objects, arena pages and more, 302 in the pinned kernel and
its modules.

`eng/gen-kfuncs.cs` writes a `[KfuncStub]` for each function of the pinned BTF tagged `bpf_kfunc`, the kernel's own and
its modules', from its prototype: a struct pointer is a `KPtr<T>`, a pointer before an `__sz`/`__szk` argument and it
are one `ref T`, `__str` is a literal, `__map` a map, `__ign` an address, and the iterator and work structures are
opaque value types (of the structure's size and alignment in the BTF: the kernel finds a lock or a work queue in a map
value by its name and exact size), and a `rdwr_buf_size` or `rdonly_buf_size` argument is the size of the type the
caller asks for (`HidBpfGetData<T>`).

It fails on a function it cannot generate. Casts, callbacks, `vprintk`, sched_ext's message functions (`ScxBpfError`,
`ScxBpfDump`, `ScxBpfExit`) and the two session functions are written by hand (`KfuncsByHand.cs`), so every kfunc of the
pinned kernel has a form.

The message functions and `vprintk` take their arguments as an array on the stack, which a kfunc takes no null pointer
for: without arguments they are given an array of one zero, as scx's `scx_bpf_bstr_preamble` gives it (a helper such as
`bpf_snprintf` takes null).

The kfuncs of struct_ops interfaces (sched_ext, the congestion controls, HID-BPF, qdiscs) are called from the members of a `[StructOps]` class; which of them a
kernel has depends on its release and configuration. A qdisc's `enqueue` takes its drop list as `KPtr<Vmlinux.BpfSkBuffPtr>`, which is how the verifier types the
`struct sk_buff **` of the kernel's prototype.

**Structure pointers: a kernel object or the program's memory.**

The verifier decides this from the register first (`get_kfunc_ptr_arg_type`): a pointer to a kernel object is taken as
that object, whatever the structure is, and anything else (the stack, a map value) is taken as memory, which it allows
only for a structure of scalars (`__btf_type_is_scalar_struct`: integers, 32-bit enums, arrays of them, and structures
and unions of those, three deep).

The generator computes the same from the BTF, for every kfunc. A structure that is not scalars only is a
`KPtr<Vmlinux.X>`. One that is has both, as overloads: the `KPtr`, and `ref TX` (`ref readonly` where the kernel's
parameter is `const`) of any unmanaged type laid out as the structure, so a `cpumask` kfunc takes `task.CpusPtr` or a
mask in a map value, and `BpfSkbSetFouEncap` takes a `bpf_fou_encap` on the stack.

`TX` is whatever C# is given, so a `KPtr` of another structure (or one a map value keeps) fits it too, with no more than
a warning from C#, and none where the parameter is `in` (`BpfCryptoCtxCreate`): the compiler refuses it (NBPF2006),
since the kfunc would be given the address of the pointer for the address of the structure.

A kfunc's flags are not in BTF, so the generator cannot leave out an overload that they rule out: `BpfCpumaskRelease`
has a memory overload, which the verifier refuses, since only a reference it handed out can be released. (Dynptrs,
iterators, `bpf_wq`, `bpf_res_spin_lock` and `bpf_task_work` have their own types, as the verifier has rules of their
own for them.)

**Kfuncs of modules.** The kfuncs of the pinned release's modules (conntrack's and NAT's, flow tables', FOU's, XFRM
interfaces', BBR's and DCTCP's) are generated from their pinned split BTF, and each stub says its module, which has to
be loaded.

[Which modules are pinned](../design-time/kernel-type-generation.md) is computed from the release, not listed.

Conntrack is the usual one, `nf_conntrack` being a module on common distributions: a tc or XDP program looks a flow up
and reads its `struct nf_conn` (`Nbpf.Kernel.Types.Net`), rather than keep an LRU map of its own.

```csharp
BpfSockTuple.Ipv4Struct flow = default;   // Nbpf.Kernel.Structs; filled from the packet
BpfCtOpts opts = default;                  // from the Nbpf.Kernel.Types.Bpf package
opts.NetnsId = -1;                        // the current network namespace
opts.L4proto = 17;                        // UDP
var ct = Kfuncs.BpfSkbCtLookup(skb, ref flow, ref opts);   // BpfXdpCtLookup in XDP
if (ct.IsNull)
    return TcAction.Ok;                   // opts.Error says why
var status = ct.Status;
Kfuncs.BpfCtRelease(ct);
```

The generated `bpf_ct_opts` is 16 bytes, which the kfuncs take from Linux 6.11; older kernels take only its first 12: declare a struct of those for them.

A call is a `call` with `BPF_PSEUDO_KFUNC_CALL` relocated against an undefined symbol; the object's BTF declares the function `extern` with the pinned
prototype, in `.ksyms`, which is what libbpf and nBPF's loader resolve by name against the running kernel and its modules. The verifier enforces the rest: trusted arguments,
references released, the program types and the release that have the function.

**Names with a suffix.** libbpf takes an extern's last `___flavour` suffix off before it looks the name up, and nBPF's
loader does the same. Two sched_ext kfuncs have such a suffix in their own names (`scx_bpf_dsq_insert___v2`,
`scx_bpf_reenqueue_local___v2`), so the object declares each with one more (`scx_bpf_dsq_insert___v2___compat`), as
scx's `compat.bpf.h` does.

That is the form for libbpf's releases up to 1.8, which compare the name that is left. libbpf's development branch after
1.8 chooses among a name's flavours in the kernel by prototype instead: it would find these two declared with their one
suffix, and does not find them with two. No one name suits both, so the released libbpf is what the object is written
for.

**The session kfuncs' prototype.** `bpf_session_is_return` and `bpf_session_cookie` take no argument in Linux 6.12 to 6.19 and the context from 7.0, and libbpf
refuses an extern whose parameters are not the kernel's in number. The object declares the pinned kernel's prototype, the one with the context, unless the target
kernel (`--target-kernel`, `NbpfTargetKernel`) is 6.12 or newer and older than 7.0. The call passes the context either way, and nBPF's loader resolves by name
alone:

| Built for | nBPF's loader | libbpf (bpftool) |
|---|---|---|
| the default target, or 7.0 and newer | 6.12 and newer (uprobe sessions 6.13) | 7.0 and newer |
| a target from 6.12 to 6.19 | 6.12 and newer (uprobe sessions 6.13) | 6.12 to 6.19 |

**Allocated objects** (6.2 and later). The C# types carry what C says with annotations, and the compiler writes it in BTF:

| C# | C | In the object |
|---|---|---|
| `Kfuncs.BpfObjNew<T>()` | `bpf_obj_new(T)` | `T`'s id in the program's own BTF (a `TYPE_ID_LOCAL` relocation) |
| `BpfListHead<T>`, `BpfRbRoot<T>` in a map value | `__contains(T, node)` | `bpf_list_head` / `bpf_rb_root`, and a decl tag on the member naming `T` and its one node field |
| `Kptr<T>`, `PercpuKptr<T>` | `__kptr`, `__percpu_kptr` | a pointer with a `kptr` or `percpu_kptr` type tag |
| `Bpf.KptrXchg`, `KptrTake`, `KptrTakeKernel`, `KptrRead` | `bpf_kptr_xchg`, a load of the field | `KptrTakeKernel` and `KptrXchg` of a `KPtr<T>` are for referenced kernel objects, a task for one |
| `PercpuPtr<T>`, `Bpf.ThisCpuPtr`, `PerCpuPtr` | `bpf_percpu_obj_new`, `bpf_this_cpu_ptr` | only an object a map value keeps can be reached |

Lists and trees link objects by a `BpfListNode` or `BpfRbNode` field, and the kernel takes and gives pointers to that field. The stubs take and give the whole
object: the compiler adds the field's offset going in, and subtracts it from a result it has checked for null (C's `container_of`). The same goes for the
comparison `BpfRbtreeAdd` calls (`RbLess<T>`), which is written over two objects. The spin lock that guards a list or a tree is in the same map value.

**Kernel variables.** A per-CPU variable of the running kernel is a static field of the object, `[Ksym] static PercpuPtr<Vmlinux.Rq> runqueues;`, named as
the variable is (C's `extern ... __ksym`). Its address is an `ld_imm64` against an undefined symbol, and the object's BTF declares the variable `extern` in
`.ksyms`; the loader finds it in the running kernel. A structure's type is written there from the pinned BTF, which
[static linking](backend-and-object-writer.md#static-linking) compares. `Bpf.ThisCpuPtr` and `PerCpuPtr` reach an integer one, `ThisCpuStruct` and `PerCpuStruct` a
structure. Kernel variables that are not per CPU, and `__kconfig` values, have no C# declaration yet.
