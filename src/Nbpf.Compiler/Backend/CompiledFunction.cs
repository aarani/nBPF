using Nbpf.Compiler.Ir;
using Nbpf.Core.Insns;

namespace Nbpf.Compiler.Backend;

/// <summary>One function as BPF instructions, with the relocations a loader will need and the source line of each instruction.</summary>
public sealed class CompiledFunction
{
    internal CompiledFunction(IrFunction source, BpfInsn[] instructions, List<Relocation> relocations, SourceLocation?[] lines, int frameBytes, int spillBytes)
    {
        Source = source;
        Instructions = instructions;
        Relocations = relocations;
        Lines = lines;
        FrameBytes = frameBytes;
        SpillBytes = spillBytes;
    }

    public IrFunction Source { get; }
    public string Name => Source.Name;

    /// <summary>The instructions, one 8-byte slot each; an LD_IMM64 takes two.</summary>
    public BpfInsn[] Instructions { get; }

    /// <summary>What the object file has to patch: map and global addresses, and the targets of calls.</summary>
    public IReadOnlyList<Relocation> Relocations { get; }

    /// <summary>The C# position of every slot of <see cref="Instructions"/>, or null.</summary>
    public SourceLocation?[] Lines { get; }

    /// <summary>The stack this function uses by itself, in bytes: struct slots, map scratch and spills.</summary>
    public int FrameBytes { get; }

    /// <summary>The part of <see cref="FrameBytes"/> that is register spills.</summary>
    public int SpillBytes { get; }

    public override string ToString() => $"{Name}: {Instructions.Length} instructions, {FrameBytes} bytes of stack";
}

/// <summary>Every function of one BPF object, compiled: the programs first, then what they call.</summary>
public sealed class CompiledModule
{
    internal CompiledModule(IrModule source, List<CompiledFunction> functions)
    {
        Source = source;
        Functions = functions;
    }

    public IrModule Source { get; }
    public IReadOnlyList<CompiledFunction> Functions { get; }
}
