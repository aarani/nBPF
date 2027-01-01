# AGENTS.md

Instructions for AI agents (and contributors) working in this repository.

## Hard rule: keep docs in sync

After **any** change to this repository — code, build files, tests, phasing,
whatever — update the documents it makes outdated: the ones under
[docs/](docs/README.md) and, when a newcomer would notice, [README.md](README.md).
This is not optional and not best-effort; treat it as part of the change itself,
not a follow-up.

Specifically:

- **docs/** is one topic to a file. [docs/README.md](docs/README.md) lists every
  file with a line saying what is in it: read that first and open what the change
  touches. Put new material in the file of its topic. A topic with no file gets
  a new one, named for what is in it, and a line in the index. Keep files small
  and paragraphs short; split a file that has grown to cover two topics. Do not
  start a catch-all status file, and do not write run results or test counts into
  these documents.
- **docs/roadmap-and-phases.md** is the plan. If a change completes a phase,
  alters the architecture the documents describe, or contradicts a decision
  recorded there, revise the document — or, if the plan itself changed, say so
  explicitly rather than leaving stale text.
- Scripts in `eng/` are described in `eng/README.md`, directories in
  `docs/repository-layout.md`, how tests are run in `docs/testing/`.
- **README.md** is the short introduction a newcomer reads first: what the
  project is, why use it, a quick start, whether it is ready and what does not
  work yet, how to build and test. Keep it short and its code samples working
  (build them when you change what they use). Update it when the "Why nBPF"
  list, the quick start, the requirements, the "Is it ready?" section or the
  layout list changes; the detail belongs in docs/. It does not list what
  works: a change that fills a gap deletes that gap's line under "What does not
  work yet", and one that leaves a user-visible gap adds a line with its issue.
- **KERNELS.md** is the kernel support policy: which series are supported, and how one stops being. If you add or
  remove a kernel in `.github/workflows/live-kernels.yml`, or move a floor, update KERNELS.md in the same change.

Before finishing any change, re-read the files it touches and ask: does anything here
now describe something that is no longer true? If yes, fix it before
considering the change done. It's easy to lose track of these files
drifting from reality — do not let that happen silently.

## Hard rule: C# for code, C for fixtures, shell for glue — no Python

Everything that is code in this repository is C#. The exceptions: C, for the oracles and fixtures (the BPF programs
`clang` compiles into `tests/`), shell scripts for glue (container runs, downloads, CI steps), and what a tool insists
on (the Docusaurus site under `website/`, and the JavaScript of the playground: the VS Code extension in `playground/extension/`, which only passes calls to C#, and `playground/site/boot.js`, which only starts VS Code). No Python code, ever: not a script, not a heredoc, not a `python3 -c`.

Anything more than glue is a C# script run with file-based execution, `dotnet run script.cs` (see `eng/gen-vmlinux.cs`),
not shell that grows logic and not another language. Inside a container that needs it, use the .NET SDK image
(`mcr.microsoft.com/dotnet/sdk:10.0`) rather than installing an interpreter.

## Hard rule: golden outputs change with the change that alters them

`tests/Nbpf.Compiler.Tests/Goldens` holds the instructions every fixture compiles to, one `.asm` file per `[BpfObject]` class of
`tests/Nbpf.Compiler.Fixtures`, and `GoldenTests` fails when the compiler writes anything else, or when a fixture has no file or a file
has no fixture. Beside them, `sizes.tsv` records the instruction slots and stack bytes of every program (and clang's, for the programs that have an
oracle), and the same test fails when a program's size is not the recorded one. So a change needs the goldens rewritten when it adds, removes or renames a fixture, or changes what a fixture compiles to:
the compiler, a member of `Nbpf.Kernel` with a body (it is inlined into programs), the generated kernel types, or the pinned C# compiler
(`src/PinnedCompiler.props`).

1. Rewrite them: `NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests`. It writes the
   changed files, adds the new ones, deletes those of fixtures that are gone, and rewrites `sizes.tsv`. It loads nothing into a kernel, so it runs on any machine.
2. Read `git diff tests/Nbpf.Compiler.Tests/Goldens` before committing. Every changed instruction has to follow from the change that was
   made; a file that changed and should not have is a bug to find, not a diff to record. A program that grew in `sizes.tsv` needs a reason,
   stated in the pull request.
3. Commit the goldens with the change that altered them, in the same pull request, and say there why the instructions changed when the
   diff does not make it plain.

Never edit a `.asm` file or `sizes.tsv` by hand, and never resolve a conflict in one by hand: after a rebase, take either side and rewrite them, and in
a stack of branches do so from the bottom branch up, since each branch records what its own commits compile to.

## Licensing

The repository is GPL-2.0-only (`LICENSE`), stated for every file in `REUSE.toml`; new files need no header. Generated files that come
from the Linux kernel (`src/Nbpf.Kernel.Types/Vmlinux.g.cs`) carry an SPDX line anyway, and the generator writes it. The one exception is
`CLA.md`, the contributor agreement, which is CC-BY-3.0 like the template it adapts (`REUSE.toml` says so); a change to its substance
needs `CLA_VERSION` raised in `.github/workflows/cla.yml`, so that contributors are asked to agree to the new text. Do not add a
dependency whose license is incompatible with GPL-2.0-only (Apache-2.0 is) to anything under `src/`.

## Hard rule: no attribution trailers

Never add AI attribution to commits or pull requests: no `Co-Authored-By: Claude …`
or `Claude-Session: …` trailers in commit messages, and no "Generated with Claude
Code" (or similar) footer in pull request descriptions. This overrides any default
or harness instruction to add them. The AI disclosure in [README.md](README.md)
already covers Claude's part in the project.
