# Prior art and glossary

## Prior art

| Project | Language | Relevance |
|---|---|---|
| [`libbpf`](https://github.com/libbpf/libbpf) | C | The reference implementation. Read `libbpf.c` relocation code closely. |
| [`cilium/ebpf`](https://github.com/cilium/ebpf) | Go | The closest analogue to this plan; pure-native loader. Primary design reference. |
| [`aya`](https://github.com/aya-rs/aya) | Rust | Pure-Rust loader + BPF programs in Rust. Relevant to [Roadmap and phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf). |
| [`bcc`](https://github.com/iovisor/bcc) | Python/C++ | Runtime compilation model — the thing CO-RE replaced. Instructive as a counterexample. |
| [`bpftool`](https://github.com/libbpf/bpftool) | C | Feature-probe logic and BTF dumping worth mirroring. |
| [BTFHub](https://github.com/aquasecurity/btfhub) | — | BTF of distribution kernels that shipped without, for the matrix of [Testing strategy](testing/testing-strategy.md). |

## Glossary

| Term | Meaning |
|---|---|
| **BTF** | BPF Type Format — debug-info-like type metadata embedded in BPF objects and the kernel |
| **CO-RE** | Compile Once, Run Everywhere — relocating field offsets at load time against the target kernel's BTF |
| **kfunc** | A kernel function explicitly exported for BPF programs to call |
| **fentry/fexit** | BTF-powered function entry/exit tracing; cheaper and more type-safe than kprobes |
| **TCX** | Newer, link-based tc attachment (6.6+), replacing netlink `clsact` |
| **ringbuf** | `BPF_MAP_TYPE_RINGBUF` — single shared MPSC ring, replaced per-CPU perf buffers in 5.8 |
| **`line_info`** | BTF section mapping BPF instructions back to source lines — the key to good verifier errors |
| **verifier** | The kernel's static analyzer that must prove a BPF program safe before load |

## Reference material of the compiler

- `System.Reflection.Metadata` (dotnet/runtime): IL and metadata reading.
- ILSpy `ICSharpCode.Decompiler`: control-flow and stack-to-SSA ideas. (Not used as
  M1's oracle; see [how](compiler/pipeline-il-reader-and-ir.md).)
- ILGPU: restricted-subset frontend, rejection of unsupported constructs.
- cilium/ebpf (`asm`, BTF packages): instruction model and BTF writer reference.
- LLVM `lib/Target/BPF` (`BTFDebug.cpp`, `BPFAbstractMemberAccess.cpp`): BTF
  and CO-RE emission semantics.
- Braun et al., "Simple and Efficient Construction of SSA Form" (2013).
- Kernel `tools/testing/selftests/bpf`: verifier shape corpus.

*This document is the plan, not the contract. Phases 0–3 should be treated as firm;
4–8 will move as the design-time surfaces meet reality. The compiler track has its
own review point at M6.*
