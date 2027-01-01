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
5. **Adds the `.bpf.o`** as an `EmbeddedResource`, and its text form as an `AdditionalFiles`
   entry ([generator constraints](verifier-analyzer-and-pinned-btf.md#generator-constraints)).

The incremental source generator then reads the object from that text, parses its BTF,
and emits the class. Generator rather than a plain task **because IDEs re-run generators
when an additional file changes** — the object is built again and the C# type follows.

This pipeline is for programs written in C. Programs written in C# will take the
compiler route of [Roadmap and phases](../roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf), which emits the
object itself with no clang.

## 7.2 `dotnet nbpf` global tool

| Command | Purpose |
|---|---|
| `verify` | load every program, close the fds, report verifier output. Works in CI with `CAP_BPF`. |
| `dump btf` | human-readable BTF type graph |
| `dump asm` | managed BPF disassembler — a weekend of work, pays for itself the first time someone asks "what did the verifier actually see?" |
| `explain` | pattern-match common verifier errors to explanations and fixes |
| `pin-kernel` | write a BTF blob into the repo |
| `new` | templates: `nbpf-tracepoint`, `nbpf-xdp`, `nbpf-tc` |

`explain` deserves emphasis. Verifier messages are the single biggest source of eBPF
frustration; mapping `"invalid mem access 'scalar'"` or
`"R1 type=inv expected=fp"` to a plain-English cause and fix is a genuine
differentiator.
