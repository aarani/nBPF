---
title: Errors and classes in your editor
sidebar_position: 4
---

# Errors and classes in your editor

nBPF's compiler errors and the skeleton classes follow what you type. Nothing has to be built: restoring the packages, which editors do by themselves, is
enough.

## Which editors

Editors that run C# through Roslyn on .NET 10: VS Code with the C# extension (with or without C# Dev Kit), Rider, and other editors that use
`roslyn-language-server`. Visual Studio is not supported ([#258](https://github.com/aarani/nBPF/issues/258)).

## What you see

- **In the project with the programs**, the compiler's errors and warnings (`NBPF1001` and the rest) are underlined as you type, with the code and text
  `dotnet build` gives, and go away when the mistake does.
- **In an application that references it**, each `<Type>Skeleton` follows the program as it is written: a map, a global or a program you add is a member of the
  class, one you remove is gone, and the class is there before the first build.

## When

The errors follow as you type. The classes follow when your editor runs source generators:

| Editor | When the classes change |
|---|---|
| VS Code's C# extension | When you save, by default. Set `dotnet.server.sourceGeneratorExecution` to `Automatic` and restart the extension to have them change as you type |
| Others | When the editor runs source generators, which is its setting |

## While the program is half written

A class needs only what a program declares: its maps, globals, programs and their types. While the body of a program does not compile, or does something the
compiler refuses, the class still follows the declarations. While a declaration itself does not compile (a map of a type that is not there), the class stays as
the last build left it, and before the first build there is none for that program.

## What the editor does not do

- It writes no object file and nothing else into your project. `dotnet build` is what produces your program, and what counts: if the two ever disagree (an
  editor can have another version of the C# compiler than your SDK), the build is right.
- The kernel's verifier does not run in the editor. See [See what the compiler made](inspect.md) for `verify`.
- A program that reaches you in a package has no source to follow: its classes are made from the objects in the package.

The properties that change what is checked (`NbpfTargetKernel`, `NbpfCheckLoopBounds`, `NbpfCheckHelpers`, `NbpfCheckPacketBounds`, `NbpfEnabled`) apply in
the editor as in a build.

## If nothing shows

- Make sure the packages are restored (`dotnet restore`), and restart the C# language server after adding or updating them.
- The errors come from an analyzer, for the files you have open. VS Code's `dotnet.backgroundAnalysis.analyzerDiagnosticsScope` must not be `none`; set it to
  `fullSolution` to see them for files you have not opened.
- Start the editor with the environment variable `NBPF_LIVE_LOG` set to a file: nBPF writes there what it compiles and how long it took.
