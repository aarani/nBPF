# Contributing to nBPF

Pull requests are welcome. nBPF is a preview and its API still changes, so for anything larger than a fix, an issue
first saves you work.

## Build and test

You need the .NET 10 SDK. [README.md](README.md#building-and-testing) has the commands, and [running the tests](docs/testing/running-tests.md) says
more about each kind of test.

```bash
dotnet build
for t in Btf Elf Testing Compiler Tool; do dotnet test "tests/Nbpf.$t.Tests"; done   # these need no kernel
eng/test-linux.sh                                  # the loader tests, in a privileged Linux container
```

CI runs everything on your pull request, on the [supported kernels](KERNELS.md) booted in QEMU, so a
pull request does not need a kernel of your own. To run a test project on one of them yourself, from Linux, macOS or
Windows, use `dotnet nbpf` from the checkout ([test kernels](docs/testing/test-kernels.md#older-kernels-in-qemu)).

Maintainers: the pins of `dotnet nbpf`'s guest are moved by a monthly workflow, which someone has to merge and release
([docs/guest-image-and-test-runner-pins.md](docs/guest-image-and-test-runner-pins.md)).

## What a pull request needs

- One change, small and focused, with a test that fails without it.
- The documents kept true: [AGENTS.md](AGENTS.md) says which to update with a change, and its
  rules bind people as they do AI agents (C# for code, C for fixtures, shell for glue, no Python).
- No AI attribution trailers in commits or in the pull request text (`Co-Authored-By: Claude …` and the like): the
  disclosure in README.md covers it.
- Every check green, the contributor agreement's among them (below).

## The contributor agreement

Before a pull request from someone new can be merged, its authors agree to the [Contributor License Agreement](CLA.md),
once. A bot asks on the pull request, and the answer is one comment:

> I have read the Contributor License Agreement and I agree to it

There is no form. Nothing is asked of you beyond that comment from your GitHub account: no name, address, email or
employer.

What it is for: you keep the copyright of your contribution, and you allow the maintainer to license it under other terms
too. nBPF is GPL-2.0-only, which a program under GPL-3.0 or AGPL-3.0 cannot link without an exception, and without the
agreement one contributor who cannot be reached would be enough to make granting one impossible, forever. What you get in
return is a promise in the agreement itself: your contribution always stays available under the license it was contributed
under.

## License

nBPF is GPL-2.0-only ([LICENSE](LICENSE)), and what you contribute is under the same license. [REUSE.toml](REUSE.toml)
states it for every file, so a new file needs no header, and there is no sign-off line. A dependency of anything under
`src/` must have a license compatible with GPL-2.0-only (Apache-2.0 is not).

## Security

A vulnerability is reported privately: see [SECURITY.md](SECURITY.md).
