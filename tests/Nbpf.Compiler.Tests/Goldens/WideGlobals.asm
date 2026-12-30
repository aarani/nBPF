object Nbpf.Compiler.Fixtures.WideGlobals

WideGlobals.Sum:  ; 101 slots, stack 0 bytes (0 spilled)
    0: r1 = global[aboveInt] ll
    2: r1 = *(u64 *)(r1 + 0x0)
    3: r2 = global[AboveInt] ll
    5: r2 = *(u64 *)(r2 + 0x0)
    6: r1 += r2
    7: r2 = global[aboveInt] ll
    9: *(u64 *)(r2 + 0x0) = r1
   10: r1 = global[uintMax] ll
   12: r1 = *(u64 *)(r1 + 0x0)
   13: r2 = global[UIntMax] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: r1 += r2
   17: r2 = global[uintMax] ll
   19: *(u64 *)(r2 + 0x0) = r1
   20: r1 = global[negative] ll
   22: r1 = *(u64 *)(r1 + 0x0)
   23: r2 = global[Negative] ll
   25: r2 = *(u64 *)(r2 + 0x0)
   26: r1 += r2
   27: r2 = global[negative] ll
   29: *(u64 *)(r2 + 0x0) = r1
   30: r1 = global[negativeInt] ll
   32: r1 = *(u64 *)(r1 + 0x0)
   33: r2 = global[NegativeInt] ll
   35: r2 = *(u64 *)(r2 + 0x0)
   36: r1 += r2
   37: r2 = global[negativeInt] ll
   39: *(u64 *)(r2 + 0x0) = r1
   40: r1 = global[longMin] ll
   42: r1 = *(u64 *)(r1 + 0x0)
   43: r2 = global[LongMin] ll
   45: r2 = *(u64 *)(r2 + 0x0)
   46: r1 += r2
   47: r2 = global[longMin] ll
   49: *(u64 *)(r2 + 0x0) = r1
   50: r1 = global[aboveLong] ll
   52: r1 = *(u64 *)(r1 + 0x0)
   53: r2 = global[AboveLong] ll
   55: r2 = *(u64 *)(r2 + 0x0)
   56: r1 += r2
   57: r2 = global[aboveLong] ll
   59: *(u64 *)(r2 + 0x0) = r1
   60: r1 = global[ulongMax] ll
   62: r1 = *(u64 *)(r1 + 0x0)
   63: r2 = global[ULongMax] ll
   65: r2 = *(u64 *)(r2 + 0x0)
   66: r1 += r2
   67: r2 = global[ulongMax] ll
   69: *(u64 *)(r2 + 0x0) = r1
   70: r1 = global[narrow] ll
   72: w1 = *(u16 *)(r1 + 0x0)
   73: r2 = global[Narrow] ll
   75: w2 = *(u32 *)(r2 + 0x0)
   76: r3 = global[Tiny] ll
   78: w3 = *(u8 *)(r3 + 0x0)
   79: w3 <<= 0x18
   80: w3 s>>= 0x18
   81: w2 += w3
   82: w2 = w2
   83: w2 &= 0xffff
   84: w1 += w2
   85: w1 = w1
   86: w1 &= 0xffff
   87: r2 = global[narrow] ll
   89: *(u16 *)(r2 + 0x0) = w1
   90: r1 = global[truth] ll
   92: w1 = *(u8 *)(r1 + 0x0)
   93: w2 = 0x1
   94: if w1 == 0x0 goto +0x1
   95: w2 = 0x0
   96: r1 = global[truth] ll
   98: *(u8 *)(r1 + 0x0) = w2
   99: w0 = 0x2
  100: exit
        ; insn 0: GlobalData aboveInt
        ; insn 3: GlobalData AboveInt
        ; insn 7: GlobalData aboveInt
        ; insn 10: GlobalData uintMax
        ; insn 13: GlobalData UIntMax
        ; insn 17: GlobalData uintMax
        ; insn 20: GlobalData negative
        ; insn 23: GlobalData Negative
        ; insn 27: GlobalData negative
        ; insn 30: GlobalData negativeInt
        ; insn 33: GlobalData NegativeInt
        ; insn 37: GlobalData negativeInt
        ; insn 40: GlobalData longMin
        ; insn 43: GlobalData LongMin
        ; insn 47: GlobalData longMin
        ; insn 50: GlobalData aboveLong
        ; insn 53: GlobalData AboveLong
        ; insn 57: GlobalData aboveLong
        ; insn 60: GlobalData ulongMax
        ; insn 63: GlobalData ULongMax
        ; insn 67: GlobalData ulongMax
        ; insn 70: GlobalData narrow
        ; insn 73: GlobalData Narrow
        ; insn 76: GlobalData Tiny
        ; insn 87: GlobalData narrow
        ; insn 90: GlobalData truth
        ; insn 96: GlobalData truth
