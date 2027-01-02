# Build pipeline and command-line tool

## 7.1 The pipeline

```xml
<ItemGroup>
  <BpfProgram Include="probes/execsnoop.bpf.c" ClassName="ExecSnoop" />
</ItemGroup>
```

An MSBuild task then:

1. **Locates clang** (≥12); errors helpfully if absent.
2. **Resolves `vmlinux.h`** from the pinned BTF blob in the repo (see
   [the verifier analyzer, pinned BTF and generator rules](verifier-analyzer-and-pinned-btf.md#the-pinned-btf)). `--from-running-kernel` is an
   explicit opt-in.
3. **Compiles:** `clang -target bpf -O2 -g -D__TARGET_ARCH_x86 -c`.
   The `-g` is **mandatory** — no debug info means no BTF means no CO-RE and no codegen.
4. **Emits `compile_commands.json`** so clangd / VS Code gives IntelliSense *inside the
   `.bpf.c` files*. Small effort, disproportionate delight.
5. **Adds the `.bpf.o`** as both an `EmbeddedResource` and an `AdditionalFiles` entry.

The incremental source generator then reads the `.bpf.o` from `AdditionalFiles`, parses
its BTF, and emits the partial class. Generator rather than a plain task **because IDEs
re-run generators on file change** — you edit a struct in C and the C# type updates
without a rebuild.

This pipeline is for programs written in C. Programs written in C# will take the
compiler route of [Roadmap and phases](../roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf), which emits the
object itself with no clang.

## 7.2 `dotnet nbpf` global tool

`Nbpf.Tool` (`src/Nbpf.Tool`), a .NET tool that works on any project or object:

| Command | Purpose | State |
|---|---|---|
| `test` | build a project, verify its programs and run its tests on every supported kernel, the target alone or the ones named, booted in QEMU; a report for each | **built** |
| `verify` | load object files into those kernels and report refusals at the C# line | **built** (QEMU only: on the machine's own kernel `nbpf-compiler verify` does it) |
| `kernels` | list the supported kernels, or download them for use without a network | **built** |
| `dump btf` | human-readable BTF type graph | [#51](https://github.com/aarani/nBPF/issues/51) |
| `dump asm` | managed BPF disassembler, which pays for itself the first time someone asks "what did the verifier actually see?" | #51 |
| `explain` | pattern-match common verifier errors to explanations and fixes | #51 (a refusal of a compiled program is explained already, by the compiler's `verify`) |
| `pin-kernel` | write a BTF blob into the repo | #51 |
| `new` | templates: `nbpf-tracepoint`, `nbpf-xdp`, `nbpf-tc` | #51 |

How `test` and `verify` work is in [running on other kernels](running-on-other-kernels.md).

`explain` deserves emphasis. Verifier messages are the single biggest source of eBPF
frustration; mapping `"invalid mem access 'scalar'"` or
`"R1 type=inv expected=fp"` to a plain-English cause and fix is a genuine
differentiator.
