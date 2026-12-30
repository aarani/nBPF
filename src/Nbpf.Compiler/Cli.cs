using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;

namespace Nbpf.Compiler;

/// <summary>The command line, separated from <c>Main</c> so tests can drive it.</summary>
internal static class Cli
{
    internal const string Usage = """
        usage: nbpf-compiler <command> [options]

        commands:
          ir <assembly> [--ref <dir>]... [--type <text>] [--method <text>] [--target-kernel <x.y>] [--no-loop-check] [--no-helper-check] [--no-packet-check]
              Compile every [BpfObject] class in the assembly to IR and print it, with the
              pointer kind of every pointer. Errors are reported as file(line,col): error
              NBPFnnnn: message, and the exit code is 1 if there were any.
          asm <assembly> [--ref <dir>]... [--type <text>] [--method <text>] [--lines] [--target-kernel <x.y>] [--no-loop-check] [--no-helper-check] [--no-packet-check]
              Compile every [BpfObject] class all the way to BPF instructions and print them in
              llvm-objdump style, with --lines the C# line of each. Errors as for ir.
          obj <assembly> [--out <dir>] [--list <file>] [--ref <dir>]... [--type <text>] [--target-kernel <x.y>] [--no-loop-check] [--no-helper-check] [--no-packet-check] [--shirudo-xdp-devices <mask>]
              Compile every [BpfObject] class to a BPF object file, <Type>.bpf.o in the output directory
              (the current one by default): what a loader such as Nbpf.Core, libbpf or cilium/ebpf opens.
              --list writes the paths of the files it wrote, one per line, for a build to keep track of.
              --target-kernel is the oldest kernel the object must load on (default 5.15, the floor): a helper
              that kernel does not have, or does not let the program type call, is a compile error, and a
              structure size larger than that kernel's given to a helper is a warning.
              A loop the compiler cannot prove bounded, or whose iterations are more than the verifier's
              budget, is a compile error too; --no-loop-check turns that check off, to see what the verifier says.
              So is an access to packet memory that is not proved to be inside the packet; --no-packet-check turns that off.
              --shirudo-xdp-devices names the XDP sections xdp/<mask>, as Shirudo takes them and no other loader does (for sign --format shirudo).
          sign <file.bpf.o>... --format kernel|shirudo --key <pem> --cert <x509> [--tool <path>] [--target-kernel <x.y>] [--out <dir>] [--list <file>]
              Sign object files for a kernel that verifies BPF signatures. --format kernel has bpftool (--tool, default "bpftool") generate each object's
              loader program and sign it, and writes <Type>.bpf.signed, which Nbpf.Core's BpfObject.LoadSigned loads (Linux 6.18; --target-kernel says on
              which side of 7.3, where what is signed changed). --format shirudo has Shirudo's shirudo-build (--tool) write <Type>.upatch (Linux 7.4).
              The key is read by the tool; the signature is checked against the certificate before the file is written.
          verify <assembly | file.bpf.o...> [--ref <dir>]... [--type <text>] [--target-kernel <x.y>] [--no-loop-check] [--no-helper-check] [--no-packet-check]
              Compile every [BpfObject] class (or take the given object files) and load it into the running kernel
              (Linux, with BPF privileges), so the kernel's verifier reads it. A program the verifier refuses is reported as file(line,col): error
              NBPF7nnn: advice, at the C# line the refusal points to; the exit code is 1 if any was refused.
          dump <assembly> [--ref <dir>]... [--type <text>] [--method <text>] [--no-il]
              Print the assembly's types, members and attributes, and each method's IL
              with its source lines. Referenced assemblies are looked for next to the
              assembly and in each --ref directory; references that are not found (the
              framework, typically) stay symbolic.
        """;

    /// <returns>0 on success, 1 when the input could not be read, 2 for a usage error.</returns>
    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            (args.Length == 0 ? error : output).WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        return args[0] switch
        {
            "dump" => Dump(args[1..], output, error),
            "ir" => Ir(args[1..], output, error),
            "asm" => Ir(args[1..], output, error, assembly: true),
            "obj" => Obj(args[1..], output, error),
            "verify" => Verify(args[1..], output, error),
            "sign" => Signing.SignCommand.Run(args[1..], output, error),
            _ => Fail(error, $"unknown command '{args[0]}'"),
        };
    }

    private static int Dump(string[] args, TextWriter output, TextWriter error)
    {
        string? assemblyPath = null;
        string? typeFilter = null;
        string? methodFilter = null;
        var showIL = true;
        var references = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--ref" or "--type" or "--method":
                    if (i + 1 >= args.Length)
                        return Fail(error, $"{args[i]} needs a value");
                    var value = args[++i];
                    if (args[i - 1] == "--ref")
                        references.Add(value);
                    else if (args[i - 1] == "--type")
                        typeFilter = value;
                    else
                        methodFilter = value;
                    break;
                case "--no-il":
                    showIL = false;
                    break;
                case var flag when flag.StartsWith('-'):
                    return Fail(error, $"unknown option '{flag}'");
                default:
                    if (assemblyPath is not null)
                        return Fail(error, "dump takes one assembly");
                    assemblyPath = args[i];
                    break;
            }
        }

        if (assemblyPath is null)
            return Fail(error, "dump needs an assembly");

        try
        {
            using var set = new AssemblySet();
            foreach (var directory in references)
                set.AddSearchDirectory(directory);

            var assembly = set.Open(assemblyPath);
            IlDumper.Dump(assembly, output, new DumpOptions { TypeFilter = typeFilter, MethodFilter = methodFilter, ShowIL = showIL });
            return 0;
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"nbpf-compiler: {assemblyPath}: {e.Message}");
            return 1;
        }
    }

    private static int Ir(string[] args, TextWriter output, TextWriter error, bool assembly = false)
    {
        string? assemblyPath = null;
        string? typeFilter = null;
        string? methodFilter = null;
        var references = new List<string>();
        var withLines = false;
        var options = CompilerOptions.Default;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--target-kernel":
                    if (i + 1 >= args.Length || !KernelVersion.TryParse(args[++i], out var target))
                        return Fail(error, "--target-kernel needs a kernel version such as 5.15");
                    options = options with { TargetKernel = target };
                    break;
                case "--no-loop-check":
                    options = options with { CheckLoopBounds = false };
                    break;
                case "--no-packet-check":
                    options = options with { CheckPacketBounds = false };
                    break;
                case "--no-helper-check":
                    options = options with { CheckHelpers = false };
                    break;
                case "--ref" or "--type" or "--method":
                    if (i + 1 >= args.Length)
                        return Fail(error, $"{args[i]} needs a value");
                    var value = args[++i];
                    if (args[i - 1] == "--ref")
                        references.Add(value);
                    else if (args[i - 1] == "--type")
                        typeFilter = value;
                    else
                        methodFilter = value;
                    break;
                case "--lines" when assembly:
                    withLines = true;
                    break;
                case var flag when flag.StartsWith('-'):
                    return Fail(error, $"unknown option '{flag}'");
                default:
                    if (assemblyPath is not null)
                        return Fail(error, "ir and asm take one assembly");
                    assemblyPath = args[i];
                    break;
            }
        }

        if (assemblyPath is null)
            return Fail(error, "ir needs an assembly");

        try
        {
            using var set = new AssemblySet();
            foreach (var directory in references)
                set.AddSearchDirectory(directory);

            var loaded = set.Open(assemblyPath);
            var diagnostics = new DiagnosticBag();
            var wanted = typeFilter is null ? null : new Func<ClrType, bool>(t => t.FullName.Contains(typeFilter, StringComparison.OrdinalIgnoreCase));
            foreach (var model in ObjectModelReader.Read(loaded, diagnostics, wanted))
            {
                if (assembly)
                {
                    // Only objects the front end accepted are lowered: its errors are reported as they are. After an error of the backend's the listing is
                    // of the functions it could lower, which is what there is to read beside the error.
                    output.WriteLine($"object {model.Name}");
                    BpfCompiler.Compile(model, diagnostics, options, CompileStage.Code, onCode: code => Disassembler.Write(code, output, withLines,
                        f => methodFilter is null || f.Source.Method.Name.Contains(methodFilter, StringComparison.OrdinalIgnoreCase)));
                    continue;
                }

                BpfCompiler.Compile(model, diagnostics, options, CompileStage.Ir, module =>
                {
                    if (methodFilter is not null)
                        module.Functions.RemoveAll(fn => !fn.Method.Name.Contains(methodFilter, StringComparison.OrdinalIgnoreCase));
                    IrPrinter.Print(module, output);
                });
            }

            foreach (var diagnostic in diagnostics)
                error.WriteLine(diagnostic);
            return diagnostics.HasErrors ? 1 : 0;
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"nbpf-compiler: {assemblyPath}: {e.Message}");
            return 1;
        }
    }

    private static int Verify(string[] args, TextWriter output, TextWriter error)
    {
        string? typeFilter = null;
        var inputs = new List<string>();
        var references = new List<string>();
        var options = CompilerOptions.Default;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--target-kernel":
                    if (i + 1 >= args.Length || !KernelVersion.TryParse(args[++i], out var target))
                        return Fail(error, "--target-kernel needs a kernel version such as 5.15");
                    options = options with { TargetKernel = target };
                    break;
                case "--no-loop-check":
                    options = options with { CheckLoopBounds = false };
                    break;
                case "--no-packet-check":
                    options = options with { CheckPacketBounds = false };
                    break;
                case "--no-helper-check":
                    options = options with { CheckHelpers = false };
                    break;
                case "--ref" or "--type":
                    if (i + 1 >= args.Length)
                        return Fail(error, $"{args[i]} needs a value");
                    var value = args[++i];
                    if (args[i - 1] == "--ref")
                        references.Add(value);
                    else
                        typeFilter = value;
                    break;
                case var flag when flag.StartsWith('-'):
                    return Fail(error, $"unknown option '{flag}'");
                default:
                    inputs.Add(args[i]);
                    break;
            }
        }

        if (inputs.Count == 0)
            return Fail(error, "verify needs an assembly, or object files");
        var objectFiles = inputs.All(p => p.EndsWith(".o", StringComparison.Ordinal));
        if (!objectFiles && inputs.Count > 1)
            return Fail(error, "verify takes one assembly, or any number of .bpf.o object files, not both");
        if (!OperatingSystem.IsLinux())
            return Fail(error, "verify loads programs into the running kernel, which needs Linux: run it in the Linux container (eng/verify-linux.sh, or eng/test-linux.sh).");

        var release = Nbpf.Compiler.Verify.VerifierDiagnostics.RunningRelease();
        var refused = false;

        // One object, as the kernel will see it: loaded, and a refusal translated to the C# line.
        void Load(string label, byte[] bytes)
        {
            try
            {
                using var obj = Nbpf.Core.ObjectFile.BpfObject.Load(bytes);
                output.WriteLine($"verified {label}: {obj.Programs.Count} program(s) accepted by kernel {release}");
            }
            catch (Exception e) when (Nbpf.Compiler.Verify.VerifierDiagnostics.Translate(e, bytes, release) is { } translated)
            {
                error.WriteLine(translated);
                refused = true;
            }
            catch (Nbpf.Core.Native.BpfException e)
            {
                error.WriteLine($"nbpf-compiler: {label}: {e.Message}");
                refused = true;
            }
        }

        try
        {
            if (objectFiles)
            {
                foreach (var path in inputs)
                    Load(Path.GetFileName(path), File.ReadAllBytes(path));
                return refused ? 1 : 0;
            }

            using var set = new AssemblySet();
            foreach (var directory in references)
                set.AddSearchDirectory(directory);

            var loaded = set.Open(inputs[0]);
            var diagnostics = new DiagnosticBag();
            var wanted = typeFilter is null ? null : new Func<ClrType, bool>(t => t.FullName.Contains(typeFilter, StringComparison.OrdinalIgnoreCase));
            foreach (var model in ObjectModelReader.Read(loaded, diagnostics, wanted))
            {
                if (BpfCompiler.Compile(model, diagnostics, options).ObjectFile is { } bytes)
                    Load(model.Type.FullName.Split('.', '+')[^1], bytes);
            }

            foreach (var diagnostic in diagnostics)
                error.WriteLine(diagnostic);
            return diagnostics.HasErrors || refused ? 1 : 0;
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"nbpf-compiler: {e.Message}");
            return 1;
        }
    }

    private static int Obj(string[] args, TextWriter output, TextWriter error)
    {
        string? assemblyPath = null, typeFilter = null, outDirectory = ".", listPath = null;
        var references = new List<string>();
        var options = CompilerOptions.Default;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--target-kernel":
                    if (i + 1 >= args.Length || !KernelVersion.TryParse(args[++i], out var target))
                        return Fail(error, "--target-kernel needs a kernel version such as 5.15");
                    options = options with { TargetKernel = target };
                    break;
                case "--shirudo-xdp-devices":
                    // Bit 4 is not a class of Shirudo's, and it refuses a mask with it.
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], System.Globalization.CultureInfo.InvariantCulture, out var devices) || devices <= 0 || (devices & ~27) != 0)
                        return Fail(error, "--shirudo-xdp-devices needs a mask of 1 (network-facing), 2 (virtual), 8 (VM) and 16 (unknown)");
                    options = options with { ShirudoXdpDevices = devices };
                    break;
                case "--no-loop-check":
                    options = options with { CheckLoopBounds = false };
                    break;
                case "--no-packet-check":
                    options = options with { CheckPacketBounds = false };
                    break;
                case "--no-helper-check":
                    options = options with { CheckHelpers = false };
                    break;
                case "--ref" or "--type" or "--out" or "--list":
                    if (i + 1 >= args.Length)
                        return Fail(error, $"{args[i]} needs a value");
                    var value = args[++i];
                    if (args[i - 1] == "--ref")
                        references.Add(value);
                    else if (args[i - 1] == "--type")
                        typeFilter = value;
                    else if (args[i - 1] == "--list")
                        listPath = value;
                    else
                        outDirectory = value;
                    break;
                case var flag when flag.StartsWith('-'):
                    return Fail(error, $"unknown option '{flag}'");
                default:
                    if (assemblyPath is not null)
                        return Fail(error, "obj takes one assembly");
                    assemblyPath = args[i];
                    break;
            }
        }

        if (assemblyPath is null)
            return Fail(error, "obj needs an assembly");

        try
        {
            using var set = new AssemblySet();
            foreach (var directory in references)
                set.AddSearchDirectory(directory);

            var loaded = set.Open(assemblyPath);
            var diagnostics = new DiagnosticBag();
            var wanted = typeFilter is null ? null : new Func<ClrType, bool>(t => t.FullName.Contains(typeFilter, StringComparison.OrdinalIgnoreCase));
            var produced = new List<string>();
            var models = ObjectModelReader.Read(loaded, diagnostics, wanted);

            BpfCompiler.CheckObjectNames(models, diagnostics);

            foreach (var model in models)
            {
                var compiled = BpfCompiler.Compile(model, diagnostics, options);
                if (compiled.ObjectFile is not { } bytes)
                    continue;

                Directory.CreateDirectory(outDirectory);
                var path = Path.Combine(outDirectory, BpfCompiler.FileName(model));
                File.WriteAllBytes(path, bytes);
                produced.Add(Path.GetFullPath(path));
                output.WriteLine($"wrote {path} ({bytes.Length} bytes, {compiled.Code!.Functions.Count} functions)");
            }

            foreach (var diagnostic in diagnostics)
                error.WriteLine(diagnostic);

            // The objects this run wrote, one path per line, for a build to track (and to clean up).
            if (listPath is not null && !diagnostics.HasErrors)
            {
                if (Path.GetDirectoryName(Path.GetFullPath(listPath)) is { Length: > 0 } listDirectory)
                    Directory.CreateDirectory(listDirectory);
                File.WriteAllLines(listPath, produced);
            }

            return diagnostics.HasErrors ? 1 : 0;
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"nbpf-compiler: {assemblyPath}: {e.Message}");
            return 1;
        }
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine($"nbpf-compiler: {message}");
        error.WriteLine(Usage);
        return 2;
    }
}
