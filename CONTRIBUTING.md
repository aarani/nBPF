# Contributing to nBPF

Pull requests are welcome. nBPF is a preview and its API still changes, so for anything larger than a fix, an issue
first saves you work.

## Build and test

You need the .NET 10 SDK. [STATUS.md](STATUS.md#testing) has the details of each kind of test.

```bash
dotnet build
dotnet test tests/Nbpf.Btf.Tests tests/Nbpf.Elf.Tests tests/Nbpf.Compiler.Tests   # these need no kernel
eng/test-linux.sh                                                                 # the loader tests, in a privileged Linux container
```

CI runs everything on your pull request, on the [supported kernels](STATUS.md#supported-kernels) booted in QEMU, so a
pull request does not need a kernel of your own.

## What a pull request needs

- One change, small and focused, with a test that fails without it.
- The documents kept true: [AGENTS.md](AGENTS.md) says which of STATUS.md, DESIGN.md and README.md to update, and its
  rules bind people as they do AI agents (C# for code, C for fixtures, shell for glue, no Python).
- No AI attribution trailers in commits or in the pull request text (`Co-Authored-By: Claude …` and the like): the
  disclosure in README.md covers it.
- Every check green.

## License

nBPF is GPL-2.0-only ([LICENSE](LICENSE)), and what you contribute is under the same license. [REUSE.toml](REUSE.toml)
states it for every file, so a new file needs no header. There is no contributor agreement and no sign-off line. A
dependency of anything under `src/` must have a license compatible with GPL-2.0-only (Apache-2.0 is not).

## Security

A vulnerability is reported privately: see [SECURITY.md](SECURITY.md).
