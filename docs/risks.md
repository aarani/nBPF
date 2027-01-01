# Risks

## CO-RE is the schedule risk

It is the one component where "mostly working" is indistinguishable from "silently
corrupting field reads on some kernels."

*Mitigation:* the libbpf differential oracle from day one
([Testing strategy](testing/testing-strategy.md#the-libbpf-differential-oracle)) — relocate the same object with both
engines and assert identical instruction streams across the whole kernel matrix of
[Testing strategy](testing/testing-strategy.md#co-re-portability-matrix-in-ci).

*Fallback if it slips badly:* ship phases 1, 3, and 4 with build-time-pinned kernel
targets. Still useful for fleets running one kernel version.

## Kernel API surface is a treadmill

*Mitigation:* feature probes plus explicit minimum-version errors, and a standing policy
of preferring `bpf_link` over legacy attach everywhere.

## Verifier UX

*Mitigation:* BTF `line_info` maps a rejection back to a line of C. **Do this early.**
It changes the experience from "cryptic register dump" to
`line 42: possible NULL dereference, add a null check after bpf_map_lookup_elem`.
The loader's exception [says it that way](compiler/verifier-messages.md).

## Generator performance

A slow generator is a slow IDE, and it will be blamed on the whole library.
*Mitigation:* the equatable-intermediate caching discipline in
[the verifier analyzer, pinned BTF and generator rules](design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints), plus a benchmark in CI that fails on
regression.

## Windows

eBPF for Windows exposes a libbpf-compatible API. Not in scope, but **keep the loader
behind an interface** so a second backend is possible later — it is a meaningful
strategic option given where C# developers actually live.

## Risks of the compiler

| Risk | Why it matters | Mitigation |
|---|---|---|
| Verifier shape problems without clang's tuning | Correct programs get rejected | Rules in [Design rules of the compiler](compiler/design-rules.md), selftest-derived shape tests, every rejection becomes a regression test |
| BTF writer fiddliness | Gates M5 onward | Build against the reader's round trip first; compare with clang output on fixtures |
| Allocator and the 512-byte stack | Spills plus call chains can overflow | Frame accounting (slots and scratch in M3, spills in M4), breakdown diagnostics |
| Scope growth | Breadth milestones are open-ended | Fixed milestone list, each with an observable exit criterion |
| IL variance (Debug vs Release, Roslyn versions) | Fragile pattern recognition | **Release is enforced** (NBPF3005, and an MSBuild guard); the compiler version is pinned (`src/PinnedCompiler.props`); golden outputs cover the relied-on IL shapes |
| Kernel-version drift | Helper and verifier behavior changes | Generated tables with version metadata; CI matrix |
| 5.15 kernel not yet in CI | Floor would be untested | Pinned in `eng/build-kernel.sh` and run by `live-kernels.yml` as of M6; built and passing |
| CI's clang differs from the checked-in oracles' | Oracles are built per run, so shapes can drift between machines | Compare structure and behavior, never bytes; tolerate known differences ([the authoring surface](compiler/authoring-surface.md), [on the host, and against clang](compiler/authoring-surface.md#on-the-host-and-against-clang)) |
| P3 not ready by M10 | CO-RE in C# has no kernel types to work on | P3 moved up to phase 5; M11–M14 don't depend on M10 |
