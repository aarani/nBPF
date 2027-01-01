# Building and running the tests

## Building

```bash
dotnet build
```

## The test projects

```
tests/Nbpf.Core.Tests/ xUnit tests (require a Linux kernel with BPF support)
tests/Nbpf.Btf.Tests/  xUnit tests for the BTF parser (run on any host)
tests/Nbpf.Elf.Tests/  xUnit tests for the ELF reader (run on any host)
tests/Nbpf.Extensions.Hosting.Tests/ xUnit tests of the hosting package: binding and event handling on any host, hosts that load programs on Linux
tests/Nbpf.Testing.Tests/ xUnit tests for the packet builders and reader, against bytes tcpdump reads (run on any host; the test runs are tested in
                      Nbpf.Core.Tests)
tests/Nbpf.Compiler.Fixtures/  Programs written in C# for the compiler, each with a
                      clang-built C twin (its oracle) in Oracles/
tests/Nbpf.Compiler.NegativeFixtures/  C# programs that are wrong on purpose (an unchecked map lookup, a
                      float), with the expected error lines marked in comments
tests/Nbpf.Compiler.Tests/     xUnit tests for the authoring surface, the IL reader, the fixtures and the oracles (run on any host)
```

## Tests that need no kernel

The BTF and ELF tests are pure parsing with no syscalls, and the packet builder tests are pure bytes, so they run anywhere:

```bash
for t in Btf Elf Testing; do dotnet test "tests/Nbpf.$t.Tests"; done
```

The hosting package's tests of configuration binding and event handling need no kernel either; those that load programs
are skipped without one:

```bash
dotnet test tests/Nbpf.Extensions.Hosting.Tests
```

The CO-RE portability matrix is among them and is skipped until the kernels' BTF is there:
`eng/fetch-btf-matrix.sh` downloads it (a few hundred megabytes of kernel packages, once; it needs
`dpkg-deb`, `bsdtar`, `zstd`, `xz` and `lz4`, so Linux). CI's `build` job fetches it and requires it.
A new relocation that some kernel cannot satisfy goes in `eng/btf-matrix-expected-failures.txt`.

The C# compiler track's tests also run anywhere:

```bash
dotnet test tests/Nbpf.Compiler.Tests
```

The instructions every fixture compiles to are checked in (`tests/Nbpf.Compiler.Tests/Goldens`); after a change that is meant to alter them,
`NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests` rewrites them.
`IrFuzzTests` compiles random IR and compares what it computes; `NBPF_FUZZ_SEEDS=<seed or first-last>` replays a failure or runs more seeds.

Its oracles (`tests/Nbpf.Compiler.Fixtures/Oracles/*.bpf.o`) are checked in too.
After changing a `.bpf.c` there, run `eng/gen-oracles.sh` (needs clang with a BPF
target) and commit the result. CI's `build` job rebuilds them with its own clang before it runs
those tests, so the tests that need no kernel see fresh oracles there. The jobs that load
programs into a kernel (`linux-tests` and Live kernels) use the checked-in oracles as they are.

Their fixtures are checked in, so clang is not needed to run them. If you
change any of the `*.bpf.c` sources, regenerate them with `eng/gen-fixtures.sh` (needs
clang with a BPF target and `llvm-objcopy`) and commit the result. After a change
to `core-kernels.bpf.c`, also rerun `eng/gen-kernel-btf.sh`. It downloads the
pinned 5.4 (BTFHub) and 6.8 (Ubuntu kernel package) BTF, checks their sha256,
and minimizes them against the new object in a Debian container. Set
`DOWNLOAD_CACHE=<dir>` to avoid re-downloading.
