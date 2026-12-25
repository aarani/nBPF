object Nbpf.Compiler.Fixtures.ConnectProbe

ConnectProbe.Enter:  ; 105 slots, stack 64 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x28) = 0x0
    6: *(u64 *)(r10 - 0x30) = 0x0
    7: *(u64 *)(r10 - 0x38) = 0x0
    8: r1 = 0x1
    9: if w1 != 0x0 goto +0xa
   10: r1 = r6
   11: r1 += 0x0
   12: r3 = r1
   13: r1 = r10
   14: r1 += -0x8
   15: r2 = 0x8
   16: call 0x71
   17: r1 = *(u64 *)(r10 - 0x8)
   18: r7 = r1
   19: goto +0x9
   20: r1 = r6
   21: r1 += 0x70
   22: r3 = r1
   23: r1 = r10
   24: r1 += -0x10
   25: r2 = 0x8
   26: call 0x71
   27: r1 = *(u64 *)(r10 - 0x10)
   28: r7 = r1
   29: r1 = 0x1
   30: if w1 != 0x0 goto +0xb
   31: r1 = r6
   32: r1 += 0x0
   33: r1 += 0x8
   34: r3 = r1
   35: r1 = r10
   36: r1 += -0x18
   37: r2 = 0x8
   38: call 0x71
   39: r1 = *(u64 *)(r10 - 0x18)
   40: r8 = r1
   41: goto +0x9
   42: r1 = r6
   43: r1 += 0x68
   44: r3 = r1
   45: r1 = r10
   46: r1 += -0x20
   47: r2 = 0x8
   48: call 0x71
   49: r1 = *(u64 *)(r10 - 0x20)
   50: r8 = r1
   51: r1 = 0x1
   52: if w1 != 0x0 goto +0xb
   53: r1 = r6
   54: r1 += 0x0
   55: r1 += 0x10
   56: r3 = r1
   57: r1 = r10
   58: r1 += -0x28
   59: r2 = 0x8
   60: call 0x71
   61: r1 = *(u64 *)(r10 - 0x28)
   62: r9 = r1
   63: goto +0x9
   64: r1 = r6
   65: r1 += 0x60
   66: r3 = r1
   67: r1 = r10
   68: r1 += -0x30
   69: r2 = 0x8
   70: call 0x71
   71: r1 = *(u64 *)(r10 - 0x30)
   72: r9 = r1
   73: w6 = w9
   74: call ConnectProbe.IsTheTest
   75: r1 = r0
   76: if w1 == 0x0 goto +0x1a
   77: if w6 != 0x10 goto +0x19
   78: if r7 == 0x0 goto +0x18
   79: if r8 == 0x0 goto +0x17
   80: r1 = 0x0
   81: call ConnectProbe.Count
   82: *(u32 *)(r10 - 0x40) = 0x2
   83: r1 = map[seen] ll
   85: r2 = r10
   86: r2 += -0x40
   87: call 0x1
   88: r6 = r0
   89: if r6 == 0x0 goto +0xb
   90: r1 = r7
   91: r1 += 0x0
   92: r1 += 0x10
   93: r3 = r1
   94: r1 = r10
   95: r1 += -0x38
   96: r2 = 0x2
   97: call 0x71
   98: w1 = *(u16 *)(r10 - 0x38)
   99: w1 = w1
  100: *(u64 *)(r6 + 0x0) = r1
  101: w0 = 0x0
  102: exit
  103: w0 = 0x0
  104: exit
        ; insn 8: CoreFieldExists pt_regs.di
        ; insn 11: CoreFieldOffset pt_regs___arm64.regs
        ; insn 21: CoreFieldOffset pt_regs.di
        ; insn 29: CoreFieldExists pt_regs.di
        ; insn 32: CoreFieldOffset pt_regs___arm64.regs
        ; insn 43: CoreFieldOffset pt_regs.si
        ; insn 51: CoreFieldExists pt_regs.di
        ; insn 54: CoreFieldOffset pt_regs___arm64.regs
        ; insn 65: CoreFieldOffset pt_regs.dx
        ; insn 74: Call ConnectProbe.IsTheTest
        ; insn 81: Call ConnectProbe.Count
        ; insn 83: MapFd seen
        ; insn 91: CoreFieldOffset sock.__sk_common
        ; insn 92: CoreFieldOffset sock_common.skc_family

ConnectProbe.Return:  ; 33 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r1 = 0x1
    4: if w1 != 0x0 goto +0xa
    5: r1 = r6
    6: r1 += 0x0
    7: r3 = r1
    8: r1 = r10
    9: r1 += -0x8
   10: r2 = 0x8
   11: call 0x71
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r7 = r1
   14: goto +0x9
   15: r1 = r6
   16: r1 += 0x50
   17: r3 = r1
   18: r1 = r10
   19: r1 += -0x10
   20: r2 = 0x8
   21: call 0x71
   22: r1 = *(u64 *)(r10 - 0x10)
   23: r7 = r1
   24: w6 = w7
   25: call ConnectProbe.IsTheTest
   26: r1 = r0
   27: if w1 == 0x0 goto +0x3
   28: if w6 != 0x0 goto +0x2
   29: r1 = 0x1
   30: call ConnectProbe.Count
   31: w0 = 0x0
   32: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.ax
        ; insn 25: Call ConnectProbe.IsTheTest
        ; insn 30: Call ConnectProbe.Count

ConnectProbe.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

ConnectProbe.Count:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd seen
