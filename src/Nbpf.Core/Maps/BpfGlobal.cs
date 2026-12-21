namespace Nbpf.Core.Maps;

/// <summary>
/// One global variable of a loaded object, read and written while the program runs: a <c>static</c> field of a C# program that is not <c>readonly</c> (<c>.data</c> if it starts
/// as something other than zero, <c>.bss</c> otherwise). From <see cref="ObjectFile.BpfObject.Global{T}(string)"/>, or as a property of a generated skeleton.
/// On a kernel with <c>BPF_F_MMAPABLE</c> (5.5) it is the memory the program itself uses, so a read sees what the program last wrote and a write is seen by the program's next run. On an older kernel
/// every access reads or writes the whole section through the map syscalls, and a write can then undo what the program wrote to another global of the section in between.
/// A <c>static readonly</c> field is <c>.rodata</c>, which is frozen when the object loads: it can be read here, and is set with <see cref="ObjectFile.BpfLoadOptions.Constants"/> before.
/// </summary>
public sealed class BpfGlobal<T> where T : unmanaged
{
    private readonly GlobalSection _section;
    private readonly int _offset;

    internal BpfGlobal(GlobalSection section, int offset)
    {
        _section = section;
        _offset = offset;
    }

    /// <summary>The variable's value now. Setting it throws for a read-only global (<c>.rodata</c>).</summary>
    public T Value
    {
        get => _section.Read<T>(_offset);
        set => _section.Write(_offset, value);
    }

    /// <summary>True when reads and writes go to the memory the program uses; false when they go through the map syscalls (a kernel before 5.5).</summary>
    public bool IsMapped => _section.IsMapped;
}
