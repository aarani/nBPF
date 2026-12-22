using System.Text;
using Nbpf.Btf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Rewrites the BTF records a kernel does not know into ones it does, each in its place so that no type id changes, as libbpf's
/// <c>bpf_object__sanitize_btf</c> does (the floor is 5.4, so <c>VAR</c> and <c>DATASEC</c> are always there). Pure: the kernel is asked
/// only about what the BTF uses.
/// </summary>
internal static class BtfSanitizer
{
    private const string Placeholder = "enum64_placeholder";

    /// <summary><paramref name="btf"/> itself when nothing has to change, otherwise a rewritten copy.</summary>
    internal static byte[] Apply(byte[] btf, Func<BpfBtfFeature, bool> has)
    {
        var answers = new Dictionary<BpfBtfFeature, bool>();
        bool Lacks(BpfBtfFeature feature)
        {
            if (!answers.TryGetValue(feature, out var answer))
                answers[feature] = answer = has(feature);
            return !answer;
        }

        var records = BtfRecords.Read(btf);
        byte[]? copy = null;
        byte[] Copy() => copy ??= (byte[])btf.Clone();
        var unions = new List<BtfRecord>(); // ENUM64s turned into unions, whose members need a type

        void Rewrite(in BtfRecord record, BtfKind kind, int vlen, bool anonymous = false)
        {
            var bytes = Copy();
            BtfRecords.SetU32(bytes, record.Offset + 4, Info(kind, vlen));
            if (anonymous)
                BtfRecords.SetU32(bytes, record.Offset, 0);
        }

        foreach (var record in records)
        {
            switch (record.Kind)
            {
                // A function's linkage is in the vlen of its info word; 1 is global.
                case BtfKind.Func when record.Vlen == (int)BtfLinkage.Global && Lacks(BpfBtfFeature.GlobalFunctions):
                    Rewrite(record, BtfKind.Func, (int)BtfLinkage.Static);
                    break;

                // An anonymous struct with no members, of the float's size: "double" is not a name a struct may have.
                case BtfKind.Float when Lacks(BpfBtfFeature.Float):
                    Rewrite(record, BtfKind.Struct, 0, anonymous: true);
                    break;

                // One byte, the smallest there is: anything larger could be more than the variable a tag is on takes.
                case BtfKind.DeclTag when Lacks(BpfBtfFeature.DeclTag):
                    Rewrite(record, BtfKind.Int, 0);
                    BtfRecords.SetU32(Copy(), record.Offset + 8, 1);
                    BtfRecords.SetU32(Copy(), record.Tail, 8); // no encoding, 8 bits
                    break;

                case BtfKind.TypeTag when Lacks(BpfBtfFeature.TypeTag):
                    Rewrite(record, BtfKind.Const, 0, anonymous: true);
                    break;

                case BtfKind.Enum when record.KindFlag && Lacks(BpfBtfFeature.Enum64):
                    Rewrite(record, BtfKind.Enum, record.Vlen);
                    break;

                case BtfKind.Enum64 when Lacks(BpfBtfFeature.Enum64):
                    Rewrite(record, BtfKind.Union, record.Vlen);
                    unions.Add(record);
                    break;
            }
        }

        if (unions.Count == 0)
            return copy ?? btf;

        // A union's members need a type, and there may be none that will do: one integer of a byte is added after the rest.
        var placeholder = records.Count + 1;
        var rewritten = Copy();
        foreach (var record in unions)
        {
            for (var i = 0; i < record.Vlen; i++)
            {
                BtfRecords.SetU32(rewritten, record.Tail + i * 12 + 4, (uint)placeholder);
                BtfRecords.SetU32(rewritten, record.Tail + i * 12 + 8, 0); // every member at offset 0
            }
        }

        return AppendByte(rewritten);
    }

    private static uint Info(BtfKind kind, int vlen) => ((uint)kind << 24) | (uint)vlen;

    /// <summary>The BTF with an integer of one byte after its last type, and that integer's name after its last string.</summary>
    private static byte[] AppendByte(byte[] btf)
    {
        const int recordLength = 16;
        BtfRecords.TryHeader(btf, out var typesStart, out var typesEnd, out var stringsStart, out var stringsEnd);
        var name = Encoding.ASCII.GetBytes(Placeholder + "\0");
        int typesLength = typesEnd - typesStart, stringsLength = stringsEnd - stringsStart;

        var result = new byte[typesStart + typesLength + recordLength + stringsLength + name.Length];
        Array.Copy(btf, result, typesEnd);
        BtfRecords.SetU32(result, typesEnd, (uint)stringsLength);      // its name
        BtfRecords.SetU32(result, typesEnd + 4, Info(BtfKind.Int, 0));
        BtfRecords.SetU32(result, typesEnd + 8, 1);                    // one byte
        BtfRecords.SetU32(result, typesEnd + 12, 8);                   // of eight bits
        Array.Copy(btf, stringsStart, result, typesEnd + recordLength, stringsLength);
        name.CopyTo(result, typesEnd + recordLength + stringsLength);

        var headerLength = BtfRecords.U32(btf, 4);
        BtfRecords.SetU32(result, 12, (uint)(typesLength + recordLength));
        BtfRecords.SetU32(result, 16, (uint)(typesStart - headerLength + typesLength + recordLength));
        BtfRecords.SetU32(result, 20, (uint)(stringsLength + name.Length));
        return result;
    }
}
