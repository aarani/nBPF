# In an editor: diagnostics and live skeleton classes

What an editor shows follows the source, with no build ([#249](https://github.com/aarani/nBPF/issues/249)): the
compiler's diagnostics in a program project, and the skeleton classes in a project that references one.

## Where it runs

Inside the editor's Roslyn host, as net10.0 analyzers that call the compiler in-process. `dotnet build`'s compiler
server, the C# extension's language server (`roslyn-language-server`) and Rider's engine all run .NET 10 and load a
net10.0 analyzer. The two editor hosts report `DesignTimeBuild` as `True` and hand a project reference over as a live
compilation. So the analyzers need no netstandard2.0 build.

A process beside the editor could not give the host's C# its members, and an analyzer may start none. The playground's
session as an editor extension would serve VS Code alone.

## Which editors

Those with a .NET 10 Roslyn host: VS Code with the C# extension (and C# Dev Kit, which runs the same server), Rider, and
other clients of `roslyn-language-server`. Visual Studio is excluded by
[decision 6](goal-scope-and-decisions.md) ([#258](https://github.com/aarani/nBPF/issues/258)).

## How the generator sees the program

In an editor a project reference is a live compilation, which the generator compiles in memory. In a build it is a built
assembly, and the objects come as additional files. A package reference has objects only. The generator needs no flag,
since only an editor hands it a live compilation.

## What the class is made from

An object the compiler itself writes in memory from the live compilation, read by the same `ObjectDescription` and
written by the same writer as in a build, so there is one source of the shapes. Only shapes are wanted, so the checks
are off.

When the programs' bodies do not compile (half a statement, a mistake the checks catch), the declarations are compiled
with the bodies stubbed. When even that fails (a mistake in a declaration), the object of the last build is used; with
neither there is no class.

How soon it follows is the host's setting for generators: as you type with `Automatic`, and on save with `Balanced`,
which the C# extension defaults to. Diagnostics follow typing either way.

## Diagnostics

They come from an analyzer that a build removes from the C# compiler's command line, so a build reports each problem
once, from the compiler, as before, and writes the same objects.

## What is read from disk

The analyzer and the generator alike read one kind of file: the assemblies the compilation references as files (those of
packages and of plain assembly references: `Nbpf.Kernel`, the kernel types, a library a program calls into), each with
the PDB beside it. The compiler inlines what a program calls, and Roslyn gives a reference's metadata and not the bodies
of its methods, so those cannot come through the compilation. Only the files the compilation names are opened, no folder
is searched, and each is closed after the compile.

Nothing else of a program is read from disk. Its project, and each one it references as a project, is a live
compilation, emitted in memory, and the source lines an object quotes are that compilation's text, which the file may
not be yet.

What keeps the files from going stale: what is kept is keyed on each one's module version id as Roslyn read it. A
package's assembly does not change (a new version is another file), and for a file that does, the host makes a new
reference, with a new id.

## Cost

An object is compiled again only when a declaration it uses, directly or through others, changed, and the project is
emitted only when an object is to be compiled.

With `NBPF_LIVE_LOG` set to a file, what is compiled is appended to it: the one access to a file that is opt-in.

## One implementation

`Nbpf.Live` is that compile, used by the analyzer, the generator and the playground. It runs `BpfCompiler.CompileAll`,
which the [command line](command-line.md) runs too. Each object's diagnostics are kept apart and merged as one shared
bag would report them, which [tests](../testing/compiler-tests.md#in-an-editor) hold to the build's.
