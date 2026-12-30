object Nbpf.Compiler.Fixtures.Globals

Globals.Count:  ; 59 slots, stack 0 bytes (0 spilled)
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
   14: w1 = w1
   15: w1 &= 0xffff
   16: r2 = global[mixed] ll
   18: *(u16 *)(r2 + 0x0) = w1
   19: r1 = global[total] ll
   21: r1 = *(u64 *)(r1 + 0x0)
   22: r2 = global[Threshold] ll
   24: w2 = *(u32 *)(r2 + 0x0)
   25: w2 = w2
   26: r3 = global[Seed] ll
   28: r3 = *(u64 *)(r3 + 0x0)
   29: r2 += r3
   30: r3 = global[Flag] ll
   32: w3 = *(u8 *)(r3 + 0x0)
   33: w3 = w3
   34: r2 += r3
   35: r1 += r2
   36: r2 = global[total] ll
   38: *(u64 *)(r2 + 0x0) = r1
   39: r1 = global[spare] ll
   41: w1 = *(u8 *)(r1 + 0x0)
   42: w1 += 0x1
   43: w1 = w1
   44: w1 &= 0xff
   45: r2 = global[spare] ll
   47: *(u8 *)(r2 + 0x0) = w1
   48: r1 = global[counter] ll
   50: w1 = *(u32 *)(r1 + 0x0)
   51: r2 = global[Threshold] ll
   53: w2 = *(u32 *)(r2 + 0x0)
   54: if w1 > w2 goto +0x2
   55: w0 = 0x2
   56: exit
   57: w0 = 0x1
   58: exit
        ; insn 0: GlobalData counter
        ; insn 4: GlobalData counter
        ; insn 7: GlobalData mixed
        ; insn 10: GlobalData Flag
        ; insn 16: GlobalData mixed
        ; insn 19: GlobalData total
        ; insn 22: GlobalData Threshold
        ; insn 26: GlobalData Seed
        ; insn 30: GlobalData Flag
        ; insn 36: GlobalData total
        ; insn 39: GlobalData spare
        ; insn 45: GlobalData spare
        ; insn 48: GlobalData counter
        ; insn 51: GlobalData Threshold
