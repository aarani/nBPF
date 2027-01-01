# The compiler's command line

`nbpf-compiler` is the packaged form ([how to use it](../../website/docs/learn/how-to/inspect.md)). From a checkout:

```bash
dotnet run --project src/Nbpf.Compiler -c Release -- dump   <assembly.dll> [--ref <dir>]... [--type <text>] [--method <text>] [--no-il]
dotnet run --project src/Nbpf.Compiler -c Release -- ir     <assembly.dll> [--ref <dir>]... [--type <text>] [--method <text>]
dotnet run --project src/Nbpf.Compiler -c Release -- asm    <assembly.dll> [--type <text>] [--method <text>] [--lines]
dotnet run --project src/Nbpf.Compiler -c Release -- obj    <assembly.dll> [--out <dir>] [--type <text>] [--target-kernel <release>]
dotnet run --project src/Nbpf.Compiler -c Release -- verify <assembly.dll> [--type <text>]
```

`dump` prints the IL as the compiler reads it, `ir` its SSA form, `asm` the BPF instructions, `obj` writes the object
files, and `verify` loads them into the running kernel (Linux, with BPF privileges). `ir`, `asm`, `obj` and `verify` take
`--no-optimize`, which writes the plain translation without the [optimizer](optimization.md)'s passes.
