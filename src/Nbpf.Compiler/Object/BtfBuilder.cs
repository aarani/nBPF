using System.Buffers.Binary;
using System.Text;

namespace Nbpf.Compiler.Object;

/// <summary>One member of a BTF struct: its name, type, and where it starts, in bits.</summary>
internal readonly record struct BtfMemberSpec(string Name, int Type, int BitOffset, int BitfieldSize = 0);

/// <summary>One variable of a BTF datasec: the VAR type, and where in the section it is.</summary>
internal readonly record struct BtfSectionVar(int Var, int Offset, int Size);

/// <summary>
/// Builds a <c>.BTF</c> section: a list of types and the string table they name things from. Type ids
/// start at 1; 0 is void. The encoding is the kernel's (include/uapi/linux/btf.h): a 12-byte header
/// per type (name offset, an info word of kind and length, and a size or a type id) followed by a
/// kind-specific tail. Types that are identical by construction are shared.
/// </summary>
internal sealed class BtfBuilder
{
    private const ushort Magic = 0xEB9F;

    private const int KindInt = 1, KindPtr = 2, KindArray = 3, KindStruct = 4, KindUnion = 5, KindEnum = 6, KindConst = 10,
        KindFunc = 12, KindFuncProto = 13, KindVar = 14, KindDatasec = 15, KindDeclTag = 17, KindTypeTag = 18, KindEnum64 = 19;

    private readonly List<uint> _types = [];
    private readonly Dictionary<string, uint> _strings = new() { [""] = 0 };
    private readonly List<byte> _stringBytes = [0];
    private readonly Dictionary<(string, int, bool, bool), int> _ints = [];
    private readonly Dictionary<(int, int), int> _pointers = [];
    private readonly Dictionary<int, int> _consts = [];
    private readonly Dictionary<(int, int, int), int> _arrays = [];
    private readonly Dictionary<(string, int), int> _enums = [];
    private readonly Dictionary<int, int> _structAt = []; // where in _types each struct's record starts
    private int _count;

    /// <summary>The offset of <paramref name="text"/> in the string table, adding it if it is new.</summary>
    internal uint String(string text)
    {
        if (_strings.TryGetValue(text, out var existing))
            return existing;

        var offset = (uint)_stringBytes.Count;
        _stringBytes.AddRange(Encoding.UTF8.GetBytes(text));
        _stringBytes.Add(0);
        _strings[text] = offset;
        return offset;
    }

    /// <summary>
    /// A name as the kernel takes one for a type, member, function or parameter: a C identifier (dots allowed), short enough for the oldest kernel. C# writes others
    /// (<c>&lt;Entry&gt;g__Twice|0_0</c> for a local function, <c>&lt;Value&gt;k__BackingField</c>), and one of them has the kernel refuse the whole BTF.
    /// </summary>
    internal static string Identifier(string name)
    {
        const int longest = 127; // KSYM_NAME_LEN - 1, before 6.1
        var chars = name.Length > longest ? name.ToCharArray(0, longest) : name.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (!(char.IsAsciiLetter(chars[i]) || chars[i] is '_' or '.' || (i > 0 && char.IsAsciiDigit(chars[i]))))
                chars[i] = '_';
        return new string(chars);
    }

    private int Add(uint name, int kind, int vlen, uint sizeOrType, bool kindFlag = false, params uint[] tail)
    {
        _types.Add(name);
        _types.Add((kindFlag ? 1u << 31 : 0) | ((uint)kind << 24) | (uint)vlen);
        _types.Add(sizeOrType);
        _types.AddRange(tail);
        return ++_count;
    }

    /// <summary>An integer type. <paramref name="isBool"/> is the C <c>_Bool</c> encoding.</summary>
    internal int Int(string name, int bytes, bool signed, bool isBool = false)
    {
        if (_ints.TryGetValue((name, bytes, signed, isBool), out var known))
            return known;

        var encoding = isBool ? 4u : signed ? 1u : 0u;
        var id = Add(String(name), KindInt, 0, (uint)bytes, tail: (encoding << 24) | (uint)(bytes * 8));
        _ints[(name, bytes, signed, isBool)] = id;
        return id;
    }

    internal int Pointer(int target)
    {
        if (_pointers.TryGetValue((target, 0), out var known))
            return known;
        return _pointers[(target, 0)] = Add(0, KindPtr, 0, (uint)target);
    }

    internal int Const(int target)
    {
        if (_consts.TryGetValue(target, out var known))
            return known;
        return _consts[target] = Add(0, KindConst, 0, (uint)target);
    }

    /// <summary>An array of <paramref name="length"/> elements, indexed by <paramref name="indexType"/>.</summary>
    internal int Array(int element, int indexType, int length)
    {
        if (_arrays.TryGetValue((element, indexType, length), out var known))
            return known;
        var id = Add(0, KindArray, 0, 0, tail: [(uint)element, (uint)indexType, (uint)length]);
        _arrays[(element, indexType, length)] = id;
        return id;
    }

    /// <summary>
    /// An unsigned enum of <paramref name="bytes"/> bytes with one value. A matcher that compares kinds needs the member to be an
    /// enum, not an integer; the value stands in for the kernel's own, which nothing here reads.
    /// </summary>
    internal int Enum(string name, int bytes)
    {
        if (_enums.TryGetValue((name, bytes), out var known))
            return known;
        return _enums[(name, bytes)] = Add(String(Identifier(name)), KindEnum, 1, (uint)bytes, tail: [String(Identifier(name + "_none")), 0u]);
    }

    /// <summary>A named 64-bit enum with one value, for one a kernel structure holds: a matcher compares its name and size.</summary>
    internal int NamedEnum64(string name, int bytes) => Add(String(Identifier(name)), KindEnum64, 1, (uint)bytes, tail: [String(Identifier(name + "_none")), 0u, 0u]);

    /// <summary>An anonymous unsigned 64-bit enum with one value, which is libbpf's <c>__ulong</c>: how a map definition says a number wider than 32 bits.</summary>
    internal int Enum64(string valueName, ulong value) => Add(0, KindEnum64, 1, 8, tail: [String(valueName), (uint)value, (uint)(value >> 32)]);

    /// <summary>A struct. Members must be listed in order of offset.</summary>
    internal int Struct(string name, int sizeBytes, IReadOnlyList<BtfMemberSpec> members) => Aggregate(KindStruct, name, sizeBytes, members);

    /// <summary>A union.</summary>
    internal int Union(string name, int sizeBytes, IReadOnlyList<BtfMemberSpec> members) => Aggregate(KindUnion, name, sizeBytes, members);

    private int Aggregate(int kind, string name, int sizeBytes, IReadOnlyList<BtfMemberSpec> members)
    {
        // With a bit-field in it a struct is written with the kind flag: every member's offset word carries its bit-field size in the top byte.
        var kindFlag = members.Any(m => m.BitfieldSize > 0);
        var tail = new List<uint>();
        foreach (var member in members)
        {
            tail.Add(String(Identifier(member.Name)));
            tail.Add((uint)member.Type);
            tail.Add(kindFlag ? ((uint)member.BitfieldSize << 24) | (uint)member.BitOffset : (uint)member.BitOffset);
        }

        var start = _types.Count;
        var id = Add(name.Length == 0 ? 0 : String(Identifier(name)), kind, members.Count, (uint)sizeBytes, kindFlag, tail: [.. tail]);
        _structAt[id] = start;
        return id;
    }

    /// <summary>Gives a member its type after the struct has its id, for a type that leads back to the struct.</summary>
    internal void SetMemberType(int structId, int member, int type) => _types[_structAt[structId] + 3 + member * 3 + 1] = (uint)type;

    /// <summary>A function prototype: a return type and named parameters.</summary>
    internal int FuncProto(int returnType, IReadOnlyList<(string Name, int Type)> parameters)
    {
        var tail = new List<uint>();
        foreach (var (name, type) in parameters)
        {
            tail.Add(String(Identifier(name)));
            tail.Add((uint)type);
        }

        return Add(0, KindFuncProto, parameters.Count, (uint)returnType, tail: [.. tail]);
    }

    /// <summary>A function of a prototype. A global one (a program, an entry point) is linkage 1; a static one 0.</summary>
    /// <summary>A function of the kernel the program calls (extern linkage).</summary>
    internal int ExternFunc(string name, int proto) => Add(String(Identifier(name)), KindFunc, 2, (uint)proto);

    /// <summary>A union of no members, for a name a prototype refers to.</summary>
    internal int Union(string name) => Add(String(Identifier(name)), KindUnion, 0, 0);

    internal int Func(string name, int proto, bool global) =>
        Add(String(Identifier(name)), KindFunc, global ? 1 : 0, (uint)proto);

    /// <summary>A variable of a type, with global (1) or static (0) linkage.</summary>
    internal int Var(string name, int type, bool global) =>
        Add(String(name), KindVar, 0, (uint)type, tail: global ? 1u : 0u);

    /// <summary>A variable the object only declares (<c>extern</c>, linkage 2).</summary>
    internal int ExternVar(string name, int type) => Add(String(name), KindVar, 0, (uint)type, tail: 2u);

    /// <summary>A data section: its variables, with the section's size.</summary>
    internal int Datasec(string name, int sizeBytes, IReadOnlyList<BtfSectionVar> variables)
    {
        var tail = new List<uint>();
        foreach (var v in variables)
        {
            tail.Add((uint)v.Var);
            tail.Add((uint)v.Offset);
            tail.Add((uint)v.Size);
        }

        return Add(String(name), KindDatasec, variables.Count, (uint)sizeBytes, tail: [.. tail]);
    }

    /// <summary>
    /// A tag on a type (<c>BTF_KIND_DECL_TAG</c>, which is what clang's <c>btf_decl_tag("text")</c> writes): text that says something about the type itself and not about one of its members. libbpf
    /// and the kernel from 5.16 read it; libbpf takes it out for an older kernel, and readers that do not know it skip it.
    /// </summary>
    /// <summary>A type with a tag, which a pointer to it then carries (<c>__kptr</c>).</summary>
    internal int TypeTag(string text, int target) => Add(String(text), KindTypeTag, 0, (uint)target);

    /// <summary>A tag on member <paramref name="component"/> of a structure (<c>__contains</c> on a list head or tree root).</summary>
    internal int DeclTag(string text, int target, int component) => Add(String(text), KindDeclTag, 0, (uint)target, tail: (uint)component);

    internal int DeclTag(string text, int target) =>
        Add(String(text), KindDeclTag, 0, (uint)target, tail: uint.MaxValue); // component_idx -1: the type itself

    internal int TypeCount => _count;

    /// <summary>The finished <c>.BTF</c> section: header, types, strings.</summary>
    internal byte[] Build()
    {
        var typeBytes = _types.Count * 4;
        var data = new byte[24 + typeBytes + _stringBytes.Count];
        BinaryPrimitives.WriteUInt16LittleEndian(data, Magic);
        data[2] = 1; // version
        data[3] = 0; // flags
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 24); // hdr_len
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8), 0); // type_off
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(12), (uint)typeBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16), (uint)typeBytes); // str_off
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(20), (uint)_stringBytes.Count);
        for (var i = 0; i < _types.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(24 + i * 4), _types[i]);
        _stringBytes.CopyTo(data, 24 + typeBytes);
        return data;
    }
}

/// <summary>
/// Builds <c>.BTF.ext</c>: which BTF function each function of a code section is, and which C# line each
/// instruction came from. Offsets are in bytes from the start of the section. The strings it names (section
/// names, files, source lines) live in the companion <c>.BTF</c>'s string table.
/// </summary>
internal sealed class BtfExtBuilder(BtfBuilder btf)
{
    private readonly List<(string Section, List<(uint Offset, int Type)> Records)> _funcs = [];
    private readonly List<(string Section, List<(uint Offset, string File, string Text, int Line, int Column)> Records)> _lines = [];
    private readonly List<(string Section, List<(uint Offset, int Type, string Access, uint Kind)> Records)> _core = [];

    internal void AddFunctions(string section, List<(uint Offset, int Type)> records)
    {
        if (records.Count > 0)
            _funcs.Add((section, records));
    }

    internal void AddLines(string section, List<(uint Offset, string File, string Text, int Line, int Column)> records)
    {
        if (records.Count > 0)
            _lines.Add((section, records));
    }

    /// <summary>CO-RE relocation records: the instruction's byte offset in the section, the local type, an access string, and the kind.</summary>
    internal void AddCoreRelocations(string section, List<(uint Offset, int Type, string Access, uint Kind)> records)
    {
        if (records.Count > 0)
            _core.Add((section, records));
    }

    internal byte[] Build()
    {
        var funcBlock = new List<byte>();
        if (_funcs.Count > 0)
        {
            Append(funcBlock, 8u); // record size
            foreach (var (section, records) in _funcs)
            {
                Append(funcBlock, btf.String(section));
                Append(funcBlock, (uint)records.Count);
                foreach (var (offset, type) in records)
                {
                    Append(funcBlock, offset);
                    Append(funcBlock, (uint)type);
                }
            }
        }

        var lineBlock = new List<byte>();
        if (_lines.Count > 0)
        {
            Append(lineBlock, 16u);
            foreach (var (section, records) in _lines)
            {
                Append(lineBlock, btf.String(section));
                Append(lineBlock, (uint)records.Count);
                foreach (var (offset, file, text, line, column) in records)
                {
                    Append(lineBlock, offset);
                    Append(lineBlock, btf.String(file));
                    Append(lineBlock, btf.String(text));
                    Append(lineBlock, ((uint)line << 10) | (uint)(column & 0x3FF));
                }
            }
        }

        var coreBlock = new List<byte>();
        if (_core.Count > 0)
        {
            Append(coreBlock, 16u);
            foreach (var (section, records) in _core)
            {
                Append(coreBlock, btf.String(section));
                Append(coreBlock, (uint)records.Count);
                foreach (var (offset, type, access, kind) in records)
                {
                    Append(coreBlock, offset);
                    Append(coreBlock, (uint)type);
                    Append(coreBlock, btf.String(access));
                    Append(coreBlock, kind);
                }
            }
        }

        // Header: magic, version, flags, hdr_len, then (offset, length) of func_info, line_info, core_relo.
        const int headerSize = 32;
        var data = new byte[headerSize + funcBlock.Count + lineBlock.Count + coreBlock.Count];
        BinaryPrimitives.WriteUInt16LittleEndian(data, 0xEB9F);
        data[2] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), headerSize);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(12), (uint)funcBlock.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16), (uint)funcBlock.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(20), (uint)lineBlock.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(24), (uint)(funcBlock.Count + lineBlock.Count));
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(28), (uint)coreBlock.Count);
        funcBlock.CopyTo(data, headerSize);
        lineBlock.CopyTo(data, headerSize + funcBlock.Count);
        coreBlock.CopyTo(data, headerSize + funcBlock.Count + lineBlock.Count);
        return data;
    }

    private static void Append(List<byte> bytes, uint value)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(word, value);
        bytes.AddRange(word.ToArray());
    }
}
