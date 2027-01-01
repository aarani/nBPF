object Nbpf.Compiler.Fixtures.UprobeMemory

UprobeMemory.Arguments:  ; 167 slots, stack 112 bytes (8 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x20) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x38) = 0x0
    5: *(u64 *)(r10 - 0x40) = 0x0
    6: *(u64 *)(r10 - 0x48) = 0x0
    7: *(u64 *)(r10 - 0x50) = 0x0
    8: *(u64 *)(r10 - 0x58) = 0x0
    9: *(u64 *)(r10 - 0x60) = 0x0
   10: *(u64 *)(r10 - 0x68) = 0x0
   11: r1 = 0x1
   12: if w1 != 0x0 goto +0x9
   13: r3 = r6
   14: r3 += 0x0
   15: r1 = r10
   16: r1 += -0x20
   17: r2 = 0x8
   18: call 0x71
   19: r0 = *(u64 *)(r10 - 0x20)
   20: *(u64 *)(r10 - 0x70) = r0
   21: goto +0x8
   22: r3 = r6
   23: r3 += 0x70
   24: r1 = r10
   25: r1 += -0x28
   26: r2 = 0x8
   27: call 0x71
   28: r0 = *(u64 *)(r10 - 0x28)
   29: *(u64 *)(r10 - 0x70) = r0
   30: r1 = 0x1
   31: if w1 != 0x0 goto +0x8
   32: r3 = r6
   33: r3 += 0x0
   34: r3 += 0x8
   35: r1 = r10
   36: r1 += -0x30
   37: r2 = 0x8
   38: call 0x71
   39: goto +0x6
   40: r3 = r6
   41: r3 += 0x68
   42: r1 = r10
   43: r1 += -0x38
   44: r2 = 0x8
   45: call 0x71
   46: r1 = 0x1
   47: if w1 != 0x0 goto +0x9
   48: r3 = r6
   49: r3 += 0x0
   50: r3 += 0x10
   51: r1 = r10
   52: r1 += -0x40
   53: r2 = 0x8
   54: call 0x71
   55: r8 = *(u64 *)(r10 - 0x40)
   56: goto +0x7
   57: r3 = r6
   58: r3 += 0x60
   59: r1 = r10
   60: r1 += -0x48
   61: r2 = 0x8
   62: call 0x71
   63: r8 = *(u64 *)(r10 - 0x48)
   64: r1 = 0x1
   65: if w1 != 0x0 goto +0x9
   66: r3 = r6
   67: r3 += 0x0
   68: r3 += 0x18
   69: r1 = r10
   70: r1 += -0x50
   71: r2 = 0x8
   72: call 0x71
   73: r9 = *(u64 *)(r10 - 0x50)
   74: goto +0x7
   75: r3 = r6
   76: r3 += 0x58
   77: r1 = r10
   78: r1 += -0x58
   79: r2 = 0x8
   80: call 0x71
   81: r9 = *(u64 *)(r10 - 0x58)
   82: r1 = 0x1
   83: if w1 != 0x0 goto +0x9
   84: r6 += 0x0
   85: r6 += 0x20
   86: r3 = r6
   87: r1 = r10
   88: r1 += -0x60
   89: r2 = 0x8
   90: call 0x71
   91: r7 = *(u64 *)(r10 - 0x60)
   92: goto +0x7
   93: r6 += 0x48
   94: r3 = r6
   95: r1 = r10
   96: r1 += -0x68
   97: r2 = 0x8
   98: call 0x71
   99: r7 = *(u64 *)(r10 - 0x68)
  100: r1 = global[Number] ll
  102: r0 = *(u64 *)(r10 - 0x70)
  103: *(u32 *)(r1 + 0x0) = w0
  104: *(u16 *)(r10 - 0x8) = 0x0
  105: r3 = r8
  106: r3 += 0x8
  107: r1 = r10
  108: r1 += -0x8
  109: r2 = 0x2
  110: call 0x70
  111: if r0 != 0x0 goto +0x5
  112: w1 = *(u16 *)(r10 - 0x8)
  113: r2 = global[Second] ll
  115: *(u16 *)(r2 + 0x0) = w1
  116: goto +0x7
  117: r1 = global[Failures] ll
  119: w1 = *(u32 *)(r1 + 0x0)
  120: w1 += 0x1
  121: r2 = global[Failures] ll
  123: *(u32 *)(r2 + 0x0) = w1
  124: *(u8 *)(r10 - 0x10) = 0x0
  125: r8 += 0xa
  126: r3 = r8
  127: r1 = r10
  128: r1 += -0x10
  129: r2 = 0x1
  130: call 0x70
  131: if r0 != 0x0 goto +0x5
  132: w1 = *(u8 *)(r10 - 0x10)
  133: r2 = global[Third] ll
  135: *(u8 *)(r2 + 0x0) = w1
  136: goto +0x7
  137: r1 = global[Failures] ll
  139: w1 = *(u32 *)(r1 + 0x0)
  140: w1 += 0x1
  141: r2 = global[Failures] ll
  143: *(u32 *)(r2 + 0x0) = w1
  144: *(u64 *)(r10 - 0x18) = 0x0
  145: r7 *= 0x8
  146: r9 += r7
  147: r3 = r9
  148: r1 = r10
  149: r1 += -0x18
  150: r2 = 0x8
  151: call 0x70
  152: if r0 != 0x0 goto +0x5
  153: r1 = *(u64 *)(r10 - 0x18)
  154: r2 = global[Element] ll
  156: *(u64 *)(r2 + 0x0) = r1
  157: goto +0x7
  158: r1 = global[Failures] ll
  160: w1 = *(u32 *)(r1 + 0x0)
  161: w1 += 0x1
  162: r2 = global[Failures] ll
  164: *(u32 *)(r2 + 0x0) = w1
  165: w0 = 0x0
  166: exit
        ; insn 11: CoreFieldExists pt_regs.di
        ; insn 14: CoreFieldOffset pt_regs___arm64.regs
        ; insn 23: CoreFieldOffset pt_regs.di
        ; insn 30: CoreFieldExists pt_regs.di
        ; insn 33: CoreFieldOffset pt_regs___arm64.regs
        ; insn 41: CoreFieldOffset pt_regs.si
        ; insn 46: CoreFieldExists pt_regs.di
        ; insn 49: CoreFieldOffset pt_regs___arm64.regs
        ; insn 58: CoreFieldOffset pt_regs.dx
        ; insn 64: CoreFieldExists pt_regs.di
        ; insn 67: CoreFieldOffset pt_regs___arm64.regs
        ; insn 76: CoreFieldOffset pt_regs.cx
        ; insn 82: CoreFieldExists pt_regs.di
        ; insn 84: CoreFieldOffset pt_regs___arm64.regs
        ; insn 93: CoreFieldOffset pt_regs.r8
        ; insn 100: GlobalData Number
        ; insn 113: GlobalData Second
        ; insn 117: GlobalData Failures
        ; insn 121: GlobalData Failures
        ; insn 133: GlobalData Third
        ; insn 137: GlobalData Failures
        ; insn 141: GlobalData Failures
        ; insn 154: GlobalData Element
        ; insn 158: GlobalData Failures
        ; insn 162: GlobalData Failures
