using System.Buffers.Binary;
using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.Insns;
using Xunit;
using Xunit.Abstractions;

namespace Nbpf.Compiler.Tests.Fuzz;

/// <summary>
/// Random IR, run two ways: as it is, by <see cref="IrInterpreter"/>, and after instruction selection, register allocation and encoding, as BPF
/// instructions by <see cref="BpfInterpreter"/>. What the two return, and what they leave in the packet and the map, must be the same. The instructions
/// are also checked for what the kernel's verifier requires of their encoding.
/// <para><see cref="IrGenerator"/> makes a program from a seed, so a failure names the seed, which replays it:
/// <c>NBPF_FUZZ_SEEDS=1234 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~IrFuzzTests</c>. A range (<c>1000000-1100000</c>) runs more
/// than CI does.</para>
/// </summary>
public class IrFuzzTests(ITestOutputHelper log)
{
    private const string SeedsVariable = "NBPF_FUZZ_SEEDS";
    private const int Seeds = 4000, Inputs = 3;

    // Where things are on each side. The IR interpreter's memory is 64 KiB; the machine's addresses are its own.
    private const int IrMap = 0x8000, IrPacket = 0x9000, IrContext = 0xA000;
    private const long PacketBase = 0x1000_0000, ContextBase = 0x2000_0000, MapBase = 0x3000_0000;
    private const int MaxPacket = 96;

    /// <summary>The opcodes the fixed seeds must reach between them, or the generator no longer tries what it is for.</summary>
    private static readonly string[] Expected =
    [
        "w += k", "w += r", "w -= r", "w *= r", "w /= r", "w %= r", "w |= r", "w &= k", "w ^= r", "w <<= r", "w >>= r", "w s>>= r", "w = -w",
        "r += r", "r -= r", "r *= r", "r /= r", "r %= r", "r |= r", "r &= r", "r ^= r", "r <<= r", "r >>= r", "r s>>= r", "r = -r", "be16", "be32", "be64",
        "ld_imm64", "ldx8", "ldx16", "ldx32", "ldx64", "st8", "st16", "st32", "st64", "stx8", "stx16", "stx32", "stx64", "add32", "add64", "fetch_add32", "fetch_add64",
        "call helper", "call function", "exit", "ja",
        "jeq", "jne", "jgt", "jge", "jlt", "jle", "jsgt", "jsge", "jslt", "jsle", "jmp32 reg", "jmp32 imm", "jmp64 reg", "jmp64 imm",
    ];

    [Fact]
    public void Random_functions_compile_to_instructions_that_compute_what_the_ir_computes()
    {
        var (first, last, fixedSeeds) = Range();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int functions = 0, instructions = 0, spilled = 0;
        for (var seed = first; seed <= last; seed++)
        {
            foreach (var compiled in Check(seed))
            {
                functions++;
                instructions += compiled.Instructions.Length;
                spilled += compiled.SpillBytes > 0 ? 1 : 0;
                for (var i = 0; i < compiled.Instructions.Length; i++)
                {
                    seen.UnionWith(Names(compiled.Instructions[i]));
                    if (compiled.Instructions[i].OpCode == Isa.LdImm64)
                        i++;
                }
            }
        }

        log.WriteLine($"seeds {first}-{last}: {functions} functions ({spilled} with spills), {instructions} instructions");
        if (!fixedSeeds)
            return;
        Assert.Empty(Expected.Except(seen));
        Assert.True(spilled > functions / 4, $"only {spilled} of {functions} functions spill");
    }

    private static (int First, int Last, bool Fixed) Range()
    {
        var text = Environment.GetEnvironmentVariable(SeedsVariable);
        if (string.IsNullOrEmpty(text))
            return (1, Seeds, true);
        var parts = text.Split('-');
        return (int.Parse(parts[0]), int.Parse(parts[^1]), false);
    }

    /// <summary>Generates the seed's program, compiles it and compares the two runs on a few inputs.</summary>
    private static List<CompiledFunction> Check(int seed)
    {
        FuzzProgram? program = null;
        var compiled = new List<CompiledFunction>();
        try
        {
            program = new IrGenerator(seed).Generate();
            var diagnostics = new DiagnosticBag();
            foreach (var function in program.Functions)
            {
                // The generator's own promises: a failure of one of these is a bug of the fuzzer's.
                Assert.Empty(IrVerifier.Verify(function));
                KindAnalysis.Run(function, diagnostics);
                Assert.Empty(diagnostics);

                var code = BackendCompiler.Compile(function, diagnostics);
                Assert.True(code is not null, string.Join('\n', diagnostics));
                compiled.Add(code);
                Assert.Empty(Encoding(code));
            }

            for (var input = 0; input < Inputs; input++)
                Compare(program, compiled, new Random(HashCode(seed, input)));
            return compiled;
        }
        catch (Exception e)
        {
            var listing = new StringWriter();
            listing.WriteLine($"seed {seed} fails. Replay it with {SeedsVariable}={seed}.");
            listing.WriteLine(e.Message);
            foreach (var function in program?.Functions ?? [])
            {
                listing.WriteLine();
                listing.WriteLine($"params from R{1 + function.FirstParameterRegister}");
                IrPrinter.Print(function, listing);
            }

            foreach (var code in compiled)
                listing.Write(Disassembler.Format(code));
            throw new Xunit.Sdk.XunitException(listing.ToString());
        }
    }

    private static int HashCode(int seed, int input) => unchecked(seed * 31 + input);

    private static void Compare(FuzzProgram program, List<CompiledFunction> compiled, Random random)
    {
        var root = program.Root;
        var packet = new byte[random.Next(4) == 0 ? random.Next(16) : random.Next(MaxPacket + 1)];
        random.NextBytes(packet);
        var table = new byte[IrGenerator.MapEntries * IrGenerator.MapValueBytes];
        random.NextBytes(table);
        var arguments = root.ParamShapes.Skip(1).Select(shape => shape == IrShape.I32 ? (long)(int)random.NextInt64() : random.Next(3) == 0 ? random.Next(-4, 70) : random.NextInt64()).ToList();

        // The IR, as it is.
        IrInterpreter interpreter = null!;
        interpreter = new IrInterpreter
        {
            Helper = (call, values) => RunHelper((string)call.Aux!, values, (address, bytes) => interpreter.Poke((int)address, bytes)),
            Lookup = (_, key) => (uint)key < IrGenerator.MapEntries ? IrMap + (uint)key * IrGenerator.MapValueBytes : 0,
        };
        interpreter.Poke(IrPacket, packet);
        interpreter.Poke(IrMap, table);
        var context = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(context, IrPacket);
        BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(4), (uint)(IrPacket + packet.Length));
        interpreter.Poke(IrContext, context);
        var expected = interpreter.Run(root, [IrContext, .. arguments]);

        // The instructions.
        var codes = compiled.ToDictionary(c => c.Name, Programs.FromCompiled);
        var machine = new BpfInterpreter(MachineHelper, _ => 0x7000_0000, name => throw new BpfFault(name), name => codes[name]);
        var packetRegion = new Region("packet", PacketBase, packet.Length, writable: true, strictAlignment: false);
        packet.CopyTo(packetRegion.Data, 0);
        var contextRegion = new Region("ctx", ContextBase, 8, writable: false, strictAlignment: false);
        BinaryPrimitives.WriteUInt32LittleEndian(contextRegion.Data, (uint)PacketBase);
        BinaryPrimitives.WriteUInt32LittleEndian(contextRegion.Data.AsSpan(4), (uint)(PacketBase + packet.Length));
        var values = Enumerable.Range(0, IrGenerator.MapEntries).Select(i =>
        {
            var region = new Region($"table[{i}]", MapBase + i * 0x1000, IrGenerator.MapValueBytes, writable: true, strictAlignment: false);
            table.AsSpan(i * IrGenerator.MapValueBytes, IrGenerator.MapValueBytes).CopyTo(region.Data);
            return region;
        }).ToList();
        foreach (var region in new[] { packetRegion, contextRegion }.Concat(values))
            machine.Map(region);

        // A 32-bit argument has whatever it has above it.
        var registers = new List<ulong>();
        if (root.FirstParameterRegister == 1)
            registers.Add((ulong)random.NextInt64());
        registers.Add((ulong)ContextBase);
        registers.AddRange(arguments.Select((a, i) => root.ParamShapes[i + 1] == IrShape.I32 ? (uint)a | (ulong)random.NextInt64() << 32 : (ulong)a));

        var returned = machine.Run(codes[root.Name], [.. registers]);
        var actual = root.ReturnShape == IrShape.I32 ? (int)(uint)returned : (long)returned;

        var on = $"with arguments [{string.Join(", ", arguments)}], a packet of {packet.Length} bytes";
        Assert.True(expected == actual, $"{on}: the IR returns {expected}, the instructions {actual}");
        Assert.True(interpreter.Peek(IrPacket, packet.Length).SequenceEqual(packetRegion.Data), $"{on}: the two leave different packets");
        Assert.True(interpreter.Peek(IrMap, table.Length).SequenceEqual(values.SelectMany(v => v.Data)), $"{on}: the two leave different map values");

        ulong MachineHelper(int id, ulong[] args, BpfInterpreter memory)
        {
            if (id == 1)
            {
                var key = BinaryPrimitives.ReadUInt32LittleEndian(memory.ReadBytes(args[1], 4));
                return key < IrGenerator.MapEntries ? (ulong)(MapBase + key * 0x1000) : 0;
            }

            var name = HelperTable.All.Single(h => h.Id == id).KernelName;
            var passed = args.Select(a => (long)a).ToArray();
            return (ulong)RunHelper(name, passed, (address, bytes) =>
            {
                for (var i = 0; i < bytes.Length; i++)
                    memory.Write(address + i, 1, bytes[i]);
            });
        }
    }

    /// <summary>What the helpers of generated programs do, on either side: the arguments are as registers hold them.</summary>
    private static long RunHelper(string name, long[] args, Action<long, byte[]> write)
    {
        if (name == IrGenerator.FillHelper)
        {
            var size = (int)args[1];
            write(args[0], [.. Enumerable.Range(0, size).Select(i => (byte)(size * 31 + i * 7))]);
            return 0;
        }

        var (_, parameters) = IrGenerator.ScalarHelpers.Single(h => h.Name == name);
        var mixed = 0x9E3779B97F4A7C15UL + (ulong)name.Length * 31 + (ulong)parameters.Length;
        for (var i = 0; i < parameters.Length; i++)
            mixed = (mixed ^ (parameters[i] == IrShape.I32 ? (uint)args[i] : (ulong)args[i])) * 0x100000001B3UL;
        return (long)mixed;
    }

    // ------------------------------------------------------------------ the encoding

    /// <summary>
    /// What the kernel refuses in an instruction whatever it computes: a field the operation does not use that is not zero, R10 written, an immediate
    /// division by zero or shift past the width, a jump out of the function or into the middle of an instruction.
    /// </summary>
    private static List<string> Encoding(CompiledFunction function)
    {
        var problems = new List<string>();
        var code = function.Instructions;
        var second = new HashSet<int>();
        for (var i = 0; i < code.Length; i++)
        {
            if (code[i].OpCode == Isa.LdImm64)
                second.Add(++i);
        }

        for (var i = 0; i < code.Length; i++)
        {
            var insn = code[i];
            var (op, dst, src, off, imm) = (insn.OpCode, (int)insn.Dst, (int)insn.Src, (int)insn.Offset, insn.Imm);
            void Require(bool holds, string what)
            {
                if (!holds)
                    problems.Add($"{function.Name}@{i}: {Disassembler.Format(insn, i, default)}: {what}");
            }

            Require(dst <= 10 && src <= 10, "no such register");
            var cls = Isa.Class(op);
            var register = (op & Isa.X) != 0;
            var operation = op & 0xF0;
            switch (cls)
            {
                case Isa.ALU or Isa.ALU64:
                    Require(dst != 10, "R10 is written");
                    Require(off == 0, "an offset on an arithmetic instruction");
                    if (operation == Isa.END)
                        Require(src == 0 && imm is 16 or 32 or 64, "a byte swap takes a width and no source");
                    else if (operation == Isa.NEG)
                        Require(!register && src == 0 && imm == 0, "a negation takes no operand");
                    else if (register)
                        Require(imm == 0, "an immediate beside a source register");
                    else
                    {
                        Require(src == 0, "a source register beside an immediate");
                        Require(operation is not (Isa.DIV or Isa.MOD) || imm != 0, "a division by zero");
                        Require(operation is not (Isa.LSH or Isa.RSH or Isa.ARSH) || (uint)imm < (cls == Isa.ALU ? 32u : 64u), "a shift past the width");
                    }

                    break;
                case Isa.LD:
                    Require(op == Isa.LdImm64 && off == 0 && dst != 10, "not a 64-bit immediate load");
                    Require(i + 1 < code.Length && code[i + 1] is { OpCode: 0, Offset: 0 } next && (int)next.Dst == 0 && (int)next.Src == 0, "no second half");
                    i++;
                    break;
                case Isa.LDX:
                    Require(dst != 10 && imm == 0, "a load writes R10 or has an immediate");
                    break;
                case Isa.ST:
                    Require(src == 0, "a store of an immediate with a source register");
                    break;
                case Isa.STX:
                    Require((op & 0xE0) == Isa.ATOMIC ? (op & 0x18) is Isa.W or Isa.DW : imm == 0, "a store with an immediate, or an atomic of an odd size");
                    break;
                default:
                    if (operation == Isa.EXIT)
                        Require(dst == 0 && src == 0 && off == 0 && imm == 0 && !register, "an exit with operands");
                    else if (operation == Isa.CALL)
                        Require(dst == 0 && off == 0 && !register, "a call with operands");
                    else
                    {
                        var target = i + 1 + off;
                        Require(target >= 0 && target < code.Length && !second.Contains(target), "a jump to nowhere");
                        if (operation == Isa.JA)
                            Require(dst == 0 && src == 0 && imm == 0 && !register, "a jump with operands");
                        else
                            Require(register ? imm == 0 : src == 0, "a conditional jump with both a register and an immediate");
                    }

                    break;
            }
        }

        return problems;
    }

    /// <summary>What an instruction is, in the words of <see cref="Expected"/>.</summary>
    private static IEnumerable<string> Names(BpfInsn insn)
    {
        var op = insn.OpCode;
        var cls = Isa.Class(op);
        var register = (op & Isa.X) != 0;
        var operation = op & 0xF0;
        var size = (op & 0x18) switch { Isa.B => 8, Isa.H => 16, Isa.W => 32, _ => 64 };
        switch (cls)
        {
            case Isa.ALU or Isa.ALU64:
                var w = cls == Isa.ALU ? "w" : "r";
                if (operation == Isa.END)
                    yield return $"be{insn.Imm}";
                else if (operation == Isa.NEG)
                    yield return $"{w} = -{w}";
                else
                {
                    var symbol = operation switch
                    {
                        Isa.ADD => "+=", Isa.SUB => "-=", Isa.MUL => "*=", Isa.DIV => "/=", Isa.MOD => "%=", Isa.OR => "|=", Isa.AND => "&=", Isa.XOR => "^=",
                        Isa.LSH => "<<=", Isa.RSH => ">>=", Isa.ARSH => "s>>=", _ => "=",
                    };
                    yield return $"{w} {symbol} {(register ? "r" : "k")}";
                }

                break;
            case Isa.LD:
                yield return "ld_imm64";
                break;
            case Isa.LDX:
                yield return $"ldx{size}";
                break;
            case Isa.ST:
                yield return $"st{size}";
                break;
            case Isa.STX:
                if ((op & 0xE0) == Isa.ATOMIC)
                    yield return (insn.Imm & Isa.AtomicFetch) != 0 ? $"fetch_add{size}" : $"add{size}";
                else
                    yield return $"stx{size}";
                break;
            default:
                if (operation == Isa.EXIT)
                    yield return "exit";
                else if (operation == Isa.CALL)
                    yield return (byte)insn.Src == Isa.PseudoCall ? "call function" : "call helper";
                else if (operation == Isa.JA)
                    yield return "ja";
                else
                {
                    yield return operation switch
                    {
                        Isa.JEQ => "jeq", Isa.JNE => "jne", Isa.JGT => "jgt", Isa.JGE => "jge", Isa.JLT => "jlt", Isa.JLE => "jle",
                        Isa.JSGT => "jsgt", Isa.JSGE => "jsge", Isa.JSLT => "jslt", Isa.JSLE => "jsle", _ => "jset",
                    };
                    yield return $"jmp{(cls == Isa.JMP32 ? 32 : 64)} {(register ? "reg" : "imm")}";
                }

                break;
        }
    }
}
