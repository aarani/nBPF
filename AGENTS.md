# AGENTS.md

Instructions for AI agents (and contributors) working in this repository.

## Hard rule: keep docs in sync

After **any** change to this repository — code, build files, tests, phasing,
whatever — update [STATUS.md](STATUS.md), [DESIGN.md](DESIGN.md) and, when a
newcomer would notice, [README.md](README.md) if the change makes anything in them outdated. This is not optional and not
best-effort; treat it as part of the change itself, not a follow-up.

Specifically:

- **STATUS.md** describes what exists and works *today*: build/test
  instructions, repo layout, requirements, and the "Current status" section.
  If you add, remove, or move a project/directory, change how tests are run,
  change the target framework, or complete/start a phase, update STATUS.md
  in the same change.
- **README.md** is the short introduction a newcomer reads first: what the
  project is, why use it, a quick start, whether it is ready and what does not
  work yet, how to build and test. Keep it short and its code samples working
  (build them when you change what they use). Update it when the "Why nBPF"
  list, the quick start, the requirements, the "Is it ready?" section or the
  layout list changes; the detail belongs in STATUS.md. It does not list what
  works: a change that fills a gap deletes that gap's line under "What does not
  work yet", and one that leaves a user-visible gap adds a line with its issue.
- **DESIGN.md** is the plan: goals, architecture, phasing, and the
  `Status`/`Target` line at the top. If a change completes a phase, alters
  the architecture it describes, or contradicts a decision recorded there,
  update DESIGN.md — either revise the section or, if the plan itself
  changed, say so explicitly rather than leaving stale text.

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
has no fixture. So a change needs the goldens rewritten when it adds, removes or renames a fixture, or changes what a fixture compiles to:
the compiler, a member of `Nbpf.Kernel` with a body (it is inlined into programs), the generated kernel types, or the pinned C# compiler
(`src/PinnedCompiler.props`).

1. Rewrite them: `NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests`. It writes the
   changed files, adds the new ones and deletes those of fixtures that are gone. It loads nothing into a kernel, so it runs on any machine.
2. Read `git diff tests/Nbpf.Compiler.Tests/Goldens` before committing. Every changed instruction has to follow from the change that was
   made; a file that changed and should not have is a bug to find, not a diff to record.
3. Commit the goldens with the change that altered them, in the same pull request, and say there why the instructions changed when the
   diff does not make it plain.

Never edit a `.asm` file by hand, and never resolve a conflict in one by hand: after a rebase, take either side and rewrite them, and in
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
