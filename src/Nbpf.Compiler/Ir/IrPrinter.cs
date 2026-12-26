using System.Globalization;
using System.Text;
using Nbpf.Compiler.Frontend;

namespace Nbpf.Compiler.Ir;

/// <summary>Writes IR as text, with values numbered densely in block order and the C# line of each group of operations.</summary>
public static class IrPrinter
{
    public static string Print(IrFunction function)
    {
        var writer = new StringWriter();
        Print(function, writer);
        return writer.ToString();
    }

    /// <summary>An object's declarations, then each of its functions.</summary>
    public static void Print(IrModule module, TextWriter output)
    {
        var obj = module.Object;
        output.WriteLine($"object {obj.Name}  license {obj.License}");
        foreach (var map in obj.Maps)
            output.WriteLine($"  map {map.Name}: {map.Kind.ToString().ToLowerInvariant()}<{map.Key}, {map.Value}>, max_entries {map.MaxEntries}");
        foreach (var global in obj.Globals)
        {
            output.WriteLine($"  global {global.Name}: {global.Type}{(global.ReadOnly ? " (readonly)" : "")}" +
                             (global.Initial is { } initial ? $" = {initial}" : ""));
        }

        foreach (var function in module.Functions)
        {
            output.WriteLine();
            Print(function, output);
        }
    }

    public static void Print(IrFunction function, TextWriter output)
    {
        var names = Number(function);
        var parameters = string.Join(", ", function.ParamShapes.Select((s, i) => $"%{i}: {ShapeName(s)}"));
        var section = function.Program is { } p ? $"  [{p.Describe()}]" : "";
        output.WriteLine($"func {function.Name}({parameters}) -> {ShapeName(function.ReturnShape)}{section}");

        var zeroed = Backend.SlotInitialization.SlotsNeedingZero(function);
        foreach (var slot in function.Slots)
        {
            output.WriteLine($"  slot s{slot.Index} {slot.Name}: {slot.Size} bytes, align {slot.Align}" +
                             (zeroed.Contains(slot) ? ", zeroed" : "") + (slot.Type is { } t ? $"  ; {t}" : ""));
        }

        if (function.FrameBytes >= 0)
        {
            output.WriteLine($"  ; stack: {function.FrameBytes} bytes ({function.FrameBytes - function.TemporaryBytes} in slots, {function.TemporaryBytes} map scratch)" +
                             (function.ChainBytes > function.FrameBytes ? $", {function.ChainBytes} with its callees" : "") + "; spills not counted");
        }

        foreach (var block in function.Blocks)
        {
            var preds = block.Preds.Count == 0 ? "" : $"  ; preds: {string.Join(", ", block.Preds.Select(b => b.Name))}";
            output.WriteLine($"{block.Name}:{preds}");
            SourceLocation? lastLoc = null;
            foreach (var inst in block.Insts)
            {
                var loc = inst.Loc is { } l ? Path.GetFileName(l.File) + ":" + l.Line : null;
                var lastText = lastLoc is { } ll ? Path.GetFileName(ll.File) + ":" + ll.Line : null;
                if (loc is not null && loc != lastText)
                    output.WriteLine($"  ; {loc}");
                if (inst.Loc is not null)
                    lastLoc = inst.Loc;
                output.WriteLine("  " + Format(inst, names));
            }
        }
    }

    private static Dictionary<IrInst, string> Number(IrFunction function)
    {
        var names = new Dictionary<IrInst, string>();
        var next = function.ParamShapes.Count;
        foreach (var inst in function.Instructions)
        {
            if (inst.Op == Op.Param)
                names[inst] = "%" + inst.Imm;
            else if (inst.Shape != IrShape.Void)
                names[inst] = "%" + next++;
        }

        return names;
    }

    private static string Name(IrInst value, Dictionary<IrInst, string> names) =>
        names.TryGetValue(value, out var name) ? name : "%?";

    private static string Format(IrInst inst, Dictionary<IrInst, string> names)
    {
        string Operands() => string.Join(", ", inst.Operands.Select(o => Name(o, names)));
        var result = inst.Shape == IrShape.Void ? "" : $"{Name(inst, names)} = ";
        var kind = inst.Shape == IrShape.Ptr && inst.Kind != PtrKind.None ? $"ptr<{KindName(inst.Kind)}>" : ShapeName(inst.Shape);
        var type = inst.Shape == IrShape.Void ? "" : $"   : {kind}";

        var body = inst.Op switch
        {
            Op.Const => inst.Shape == IrShape.Ptr ? "null" : $"const {inst.Imm.ToString(CultureInfo.InvariantCulture)}",
            Op.Undef => "undef",
            Op.Param => $"param {inst.Imm}",
            Op.Phi => "phi " + string.Join(", ", inst.Operands.Select((o, i) => $"[{inst.Block.Preds[i].Name}: {Name(o, names)}]")),
            Op.Binary => $"{inst.BinOp.ToString().ToLowerInvariant()} {Operands()}",
            Op.Unary => $"{inst.UnOp.ToString().ToLowerInvariant()} {Operands()}",
            Op.Convert => $"{inst.ConvKind.ToString().ToLowerInvariant()} {Operands()}",
            Op.Compare => $"cmp.{inst.CmpOp.ToString().ToLowerInvariant()} {Operands()}",
            Op.Bswap => $"bswap{inst.Imm} {Operands()}",
            Op.StackAddr => $"stackaddr s{((IrSlot)inst.Aux!).Index}" + Offset(inst),
            Op.GlobalAddr => $"globaladdr {((GlobalInfo)inst.Aux!).Name}",
            Op.FuncAddr => $"funcaddr {((IrFunction)inst.Aux!).Name}",
            Op.Load => $"load.{inst.MemType.ToString().ToLowerInvariant()} [{Operands()}{Offset(inst)}]",
            Op.Store => $"store.{inst.MemType.ToString().ToLowerInvariant()} [{Name(inst.Operands[0], names)}{Offset(inst)}], {Name(inst.Operands[1], names)}",
            Op.MemZero => $"memzero {Operands()}, {inst.Imm}",
            Op.Refine => $"refine.nonnull {Operands()}",
            Op.PacketData when inst.Reuses is { } earlier => $"packetdata reuses {Name(earlier, names)}",
            Op.PacketOf when inst.Reuses is { } earlier => $"packet.of {Operands()}, reuses {Name(earlier, names)}",
            Op.PacketOf => $"packet.of {Operands()}",
            Op.PacketHas => $"packet.has {Operands()}, size {inst.Imm}",
            Op.PacketRefAt => $"packet.refat {Operands()}, size {inst.Imm}",
            Op.PacketTryRead => $"packet.tryread {Operands()}, size {inst.Imm}  ; {inst.Aux}",
            Op.KsymAddr => $"ksym {((KernelVariable)inst.Aux!).Name}",
            Op.MapRef => $"mapref {((MapInfo)inst.Aux!).Name}",
            Op.MapLookup => $"map.lookup {Operands()}",
            Op.RingbufReserve => $"ringbuf.reserve {Operands()}, size {inst.Imm}",
            Op.MapUpdate => $"map.update {Operands()}",
            Op.MapDelete => $"map.delete {Operands()}",
            Op.MapValueRef => $"mapvalue.ref {Operands()}",
            Op.InnerMap => $"map.inner {Operands()}",
            Op.ArenaCast => $"arena.cast {Operands()}",
            Op.KernelFieldValue => $"kernel.fieldvalue kind {inst.Sub}, {inst.Imm}  ; {((Frontend.KernelFieldRead)inst.Aux!).Field.Struct}.{((Frontend.KernelFieldRead)inst.Aux!).Field.Member}",
            Op.KernelFieldAddr => $"kernel.fieldaddr {Operands()}, +{inst.Imm}  ; {((Frontend.KernelFieldRead)inst.Aux!).Field.Struct}.{((Frontend.KernelFieldRead)inst.Aux!).Field.Member}",
            Op.AtomicAdd => $"{(inst.Imm == 1 ? "atomic.fetchadd" : "atomic.add")}.{inst.MemType.ToString().ToLowerInvariant()} {Operands()}",
            Op.CallHelper => $"call.helper {inst.Aux}({Operands()})",
            Op.CallKfunc => $"call.kfunc {((Frontend.KfuncCall)inst.Aux!).Name}({Operands()})",
            Op.Call => $"call {((IrFunction)inst.Aux!).Name}({Operands()})",
            Op.Jump => $"jmp {inst.Targets[0].Name}",
            Op.Branch => $"br {Operands()}, {inst.Targets[0].Name}, {inst.Targets[1].Name}",
            Op.Switch => $"switch {Operands()}, [{string.Join(", ", inst.Targets.Take(inst.Targets.Count - 1).Select(t => t.Name))}], default {inst.Targets[^1].Name}",
            Op.Return => inst.Operands.Count == 0 ? "ret" : $"ret {Operands()}",
            Op.Unreachable => "unreachable",
            _ => inst.Op.ToString().ToLowerInvariant(),
        };
        return result + body + type;
    }

    private static string Offset(IrInst inst) => inst.Imm == 0 ? "" : (inst.Imm > 0 ? $" + {inst.Imm}" : $" - {-inst.Imm}");

    internal static string ShapeName(IrShape shape) => shape switch
    {
        IrShape.Void => "void",
        IrShape.I32 => "i32",
        IrShape.I64 => "i64",
        IrShape.Ptr => "ptr",
        IrShape.Packet => "packet",
        IrShape.Map => "map",
        _ => shape.ToString(),
    };

    internal static string KindName(PtrKind kind) => kind switch
    {
        PtrKind.MapValueOrNull => "mapvalue?",
        PtrKind.MapValue => "mapvalue",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
