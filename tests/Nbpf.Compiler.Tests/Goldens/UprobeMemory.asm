object Nbpf.Compiler.Fixtures.UprobeMemory

UprobeMemory.Arguments:  ; 201 slots, stack 112 bytes (8 spilled)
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
   12: if w1 != 0x0 goto +0xa
   13: r1 = r6
   14: r1 += 0x0
   15: r3 = r1
   16: r1 = r10
   17: r1 += -0x20
   18: r2 = 0x8
   19: call 0x71
   20: r1 = *(u64 *)(r10 - 0x20)
   21: r7 = r1
   22: goto +0x9
   23: r1 = r6
   24: r1 += 0x70
   25: r3 = r1
   26: r1 = r10
   27: r1 += -0x28
   28: r2 = 0x8
   29: call 0x71
   30: r1 = *(u64 *)(r10 - 0x28)
   31: r7 = r1
   32: w7 = w7
   33: r1 = 0x1
   34: if w1 != 0x0 goto +0x9
   35: r1 = r6
   36: r1 += 0x0
   37: r1 += 0x8
   38: r3 = r1
   39: r1 = r10
   40: r1 += -0x30
   41: r2 = 0x8
   42: call 0x71
   43: goto +0x7
   44: r1 = r6
   45: r1 += 0x68
   46: r3 = r1
   47: r1 = r10
   48: r1 += -0x38
   49: r2 = 0x8
   50: call 0x71
   51: r1 = 0x1
   52: if w1 != 0x0 goto +0xb
   53: r1 = r6
   54: r1 += 0x0
   55: r1 += 0x10
   56: r3 = r1
   57: r1 = r10
   58: r1 += -0x40
   59: r2 = 0x8
   60: call 0x71
   61: r1 = *(u64 *)(r10 - 0x40)
   62: r8 = r1
   63: goto +0x9
   64: r1 = r6
   65: r1 += 0x60
   66: r3 = r1
   67: r1 = r10
   68: r1 += -0x48
   69: r2 = 0x8
   70: call 0x71
   71: r1 = *(u64 *)(r10 - 0x48)
   72: r8 = r1
   73: r1 = 0x1
   74: if w1 != 0x0 goto +0xc
   75: r1 = r6
   76: r1 += 0x0
   77: r1 += 0x18
   78: r3 = r1
   79: r1 = r10
   80: r1 += -0x50
   81: r2 = 0x8
   82: call 0x71
   83: r1 = *(u64 *)(r10 - 0x50)
   84: r0 = r1
   85: *(u64 *)(r10 - 0x70) = r0
   86: goto +0xa
   87: r1 = r6
   88: r1 += 0x58
   89: r3 = r1
   90: r1 = r10
   91: r1 += -0x58
   92: r2 = 0x8
   93: call 0x71
   94: r1 = *(u64 *)(r10 - 0x58)
   95: r0 = r1
   96: *(u64 *)(r10 - 0x70) = r0
   97: r1 = 0x1
   98: if w1 != 0x0 goto +0xb
   99: r1 = r6
  100: r1 += 0x0
  101: r1 += 0x20
  102: r3 = r1
  103: r1 = r10
  104: r1 += -0x60
  105: r2 = 0x8
  106: call 0x71
  107: r1 = *(u64 *)(r10 - 0x60)
  108: r9 = r1
  109: goto +0x9
  110: r1 = r6
  111: r1 += 0x48
  112: r3 = r1
  113: r1 = r10
  114: r1 += -0x68
  115: r2 = 0x8
  116: call 0x71
  117: r1 = *(u64 *)(r10 - 0x68)
  118: r9 = r1
  119: r1 = global[Number] ll
  121: *(u32 *)(r1 + 0x0) = w7
  122: *(u16 *)(r10 - 0x8) = 0x0
  123: r1 = 0x8
  124: r2 = r8
  125: r2 += r1
  126: r3 = r2
  127: r1 = r10
  128: r1 += -0x8
  129: r2 = 0x2
  130: call 0x70
  131: r1 = r0
  132: if r1 != 0x0 goto +0x7
  133: w1 = *(u16 *)(r10 - 0x8)
  134: w1 <<= 0x10
  135: w1 s>>= 0x10
  136: r2 = global[Second] ll
  138: *(u16 *)(r2 + 0x0) = w1
  139: goto +0x7
  140: r1 = global[Failures] ll
  142: w1 = *(u32 *)(r1 + 0x0)
  143: w1 += 0x1
  144: r2 = global[Failures] ll
  146: *(u32 *)(r2 + 0x0) = w1
  147: *(u8 *)(r10 - 0x10) = 0x0
  148: r1 = 0xa
  149: r2 = r8
  150: r2 += r1
  151: r3 = r2
  152: r1 = r10
  153: r1 += -0x10
  154: r2 = 0x1
  155: call 0x70
  156: r1 = r0
  157: if r1 != 0x0 goto +0x7
  158: w1 = *(u8 *)(r10 - 0x10)
  159: w1 <<= 0x18
  160: w1 s>>= 0x18
  161: r2 = global[Third] ll
  163: *(u8 *)(r2 + 0x0) = w1
  164: goto +0x7
  165: r1 = global[Failures] ll
  167: w1 = *(u32 *)(r1 + 0x0)
  168: w1 += 0x1
  169: r2 = global[Failures] ll
  171: *(u32 *)(r2 + 0x0) = w1
  172: r1 = 0x0
  173: *(u64 *)(r10 - 0x18) = r1
  174: r1 = 0x8
  175: r2 = r9
  176: r2 *= r1
  177: r0 = *(u64 *)(r10 - 0x70)
  178: r1 = r0
  179: r1 += r2
  180: r3 = r1
  181: r1 = r10
  182: r1 += -0x18
  183: r2 = 0x8
  184: call 0x70
  185: r1 = r0
  186: if r1 != 0x0 goto +0x5
  187: r1 = *(u64 *)(r10 - 0x18)
  188: r2 = global[Element] ll
  190: *(u64 *)(r2 + 0x0) = r1
  191: goto +0x7
  192: r1 = global[Failures] ll
  194: w1 = *(u32 *)(r1 + 0x0)
  195: w1 += 0x1
  196: r2 = global[Failures] ll
  198: *(u32 *)(r2 + 0x0) = w1
  199: w0 = 0x0
  200: exit
        ; insn 11: CoreFieldExists pt_regs.di
        ; insn 14: CoreFieldOffset pt_regs___arm64.regs
        ; insn 24: CoreFieldOffset pt_regs.di
        ; insn 33: CoreFieldExists pt_regs.di
        ; insn 36: CoreFieldOffset pt_regs___arm64.regs
        ; insn 45: CoreFieldOffset pt_regs.si
        ; insn 51: CoreFieldExists pt_regs.di
        ; insn 54: CoreFieldOffset pt_regs___arm64.regs
        ; insn 65: CoreFieldOffset pt_regs.dx
        ; insn 73: CoreFieldExists pt_regs.di
        ; insn 76: CoreFieldOffset pt_regs___arm64.regs
        ; insn 88: CoreFieldOffset pt_regs.cx
        ; insn 97: CoreFieldExists pt_regs.di
        ; insn 100: CoreFieldOffset pt_regs___arm64.regs
        ; insn 111: CoreFieldOffset pt_regs.r8
        ; insn 119: GlobalData Number
        ; insn 136: GlobalData Second
        ; insn 140: GlobalData Failures
        ; insn 144: GlobalData Failures
        ; insn 161: GlobalData Third
        ; insn 165: GlobalData Failures
        ; insn 169: GlobalData Failures
        ; insn 188: GlobalData Element
        ; insn 192: GlobalData Failures
        ; insn 196: GlobalData Failures
