# nBPF

Write eBPF programs in C#, compile them without clang, and load them from .NET: a managed eBPF loader and a C# to BPF compiler.

- **`Nbpf.Kernel.All`**: the kernel side, the code that runs in the kernel. The authoring surface, the `Nbpf.Compiler` build tool (it compiles your program on `dotnet build`) and the generated kernel types (structures, and a context type for each tracepoint).
- **`Nbpf.Userspace.All`**: the userspace side, the code that runs in your program. `Nbpf.Core` loads and attaches the compiled objects, with `Nbpf.Btf` and `Nbpf.Elf` as the parsers it uses, and `Nbpf.SourceGen` writes a typed class for each program your project embeds.

- **`Nbpf.Testing`**: for a program's tests. Builds packets (Ethernet to VXLAN and Geneve) with correct lengths and checksums, runs a loaded program on them (`BPF_PROG_TEST_RUN`), reads the packet it sends out, and says why a test must be skipped on a machine that cannot run it. It works with any test framework.

- **`Nbpf.Extensions.Hosting`**: for a service of a .NET host. Beside `Nbpf.Userspace.All`, it loads, attaches and unloads a program with the host, reads its events in a background service, logs what the loader does, exports metrics and has a health check that asks the kernel.

The other packages are the parts of the first two and can be referenced alone. Project page, quick start and what does not work yet: <https://github.com/aarani/nBPF>.

Licensed GPL-2.0-only.
