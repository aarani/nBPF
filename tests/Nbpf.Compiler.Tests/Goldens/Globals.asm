object Nbpf.Compiler.Fixtures.Globals

Globals.Count:  ; 53 slots, stack 0 bytes (0 spilled)
    0: r1 = global[counter] ll
    2: w1 = *(u32 *)(r1 + 0x0)
    3: w1 += 0x1
    4: r2 = global[counter] ll
    6: *(u32 *)(r2 + 0x0) = w1
    7: r1 = global[mixed] ll
    9: w1 = *(u16 *)(r1 + 0x0)
   10: r2 = global[Flag] ll
   12: w2 = *(u8 *)(r2 + 0x0)
   13: w1 += w2
   14: r2 = global[mixed] ll
   16: *(u16 *)(r2 + 0x0) = w1
   17: r1 = global[total] ll
   19: r1 = *(u64 *)(r1 + 0x0)
   20: r2 = global[Threshold] ll
   22: w2 = *(u32 *)(r2 + 0x0)
   23: r3 = global[Seed] ll
   25: r3 = *(u64 *)(r3 + 0x0)
   26: r2 += r3
   27: r3 = global[Flag] ll
   29: w3 = *(u8 *)(r3 + 0x0)
   30: r2 += r3
   31: r1 += r2
   32: r2 = global[total] ll
   34: *(u64 *)(r2 + 0x0) = r1
   35: r1 = global[spare] ll
   37: w1 = *(u8 *)(r1 + 0x0)
   38: w1 += 0x1
   39: r2 = global[spare] ll
   41: *(u8 *)(r2 + 0x0) = w1
   42: r1 = global[counter] ll
   44: w1 = *(u32 *)(r1 + 0x0)
   45: r2 = global[Threshold] ll
   47: w2 = *(u32 *)(r2 + 0x0)
   48: if w1 > w2 goto +0x2
   49: w0 = 0x2
   50: exit
   51: w0 = 0x1
   52: exit
        ; insn 0: GlobalData counter
        ; insn 4: GlobalData counter
        ; insn 7: GlobalData mixed
        ; insn 10: GlobalData Flag
        ; insn 14: GlobalData mixed
        ; insn 17: GlobalData total
        ; insn 20: GlobalData Threshold
        ; insn 23: GlobalData Seed
        ; insn 27: GlobalData Flag
        ; insn 32: GlobalData total
        ; insn 35: GlobalData spare
        ; insn 39: GlobalData spare
        ; insn 42: GlobalData counter
        ; insn 45: GlobalData Threshold
