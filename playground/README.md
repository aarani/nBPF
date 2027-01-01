# The playground

C# nBPF programs in VS Code for the Web: completion, hover, signature help and errors, the C# compiler's and nBPF's own, with no server. It opens the
tutorial's chapters, each with its kernel project and its application, and the deliberate mistakes of `examples/Mistakes`.

| Folder | What it is |
|---|---|
| `Session/` | The language service: Roslyn, `Nbpf.Live` (the compiler as a desktop editor runs it) and `Nbpf.SourceGen` over an in-memory workspace. Plain .NET, tested natively. |
| `Wasm/` | The same, compiled to WebAssembly, with the calls the extension makes. |
| `extension/` | The VS Code extension: it serves the sample workspaces and passes the editor's questions to a worker. JavaScript, because VS Code requires it; no logic beyond that. |
| `Tests/` | Every tutorial chapter builds with its application, completion works across the two projects, and each mistake raises exactly the errors it is marked with. |

The application's `counter.` completes because the session does what `Nbpf.Core.targets` does in a build: it compiles the kernel project to objects and hands
them to the skeleton generator. Loading a program needs a kernel, so nothing here runs one.

A browser's first visit opens with a dialog that says what the page is: VS Code built from source, with this extension running Roslyn and the nBPF compiler
as WebAssembly. The status bar item, or the command `nBPF: About this playground`, shows it again.

## Build and try

```bash
eng/build-playground.sh                 # artifacts/playground/extension; add --aot for the faster, slower-to-build form
npx @vscode/test-web --quality stable --extensionDevelopmentPath artifacts/playground/extension --folder-uri nbpf:/Counter
dotnet test playground/Tests            # needs eng/build-kernel-types.sh to have run
```

`?sample=<name>` chooses the sample on the site (`?folder=nbpf:/<name>` with `@vscode/test-web`): a tutorial chapter (`Hello`, `Counter`, …) or a mistake (`UnboundedLoop`, …).

## The site

`site/` is the page that boots VS Code for the Web with the extension, `vscode-version.txt` the version built from source (`eng/build-vscode-web.sh`, moved
monthly by the VS Code bump workflow), and
`eng/build-playground-site.sh` puts them together; `eng/serve-static.cs` serves the result. nbpf.io frames it on `/playground`.

VS Code's build, the kernel types and the AOT-compiled extension are cached in CI on exactly what they are made from (`.github/actions/playground`), so a run
rebuilds only what changed. Pull requests use the interpreted extension; the Website workflow compiles it ahead of time on `main`.
