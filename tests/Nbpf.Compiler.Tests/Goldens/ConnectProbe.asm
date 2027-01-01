object Nbpf.Compiler.Fixtures.ConnectProbe

ConnectProbe.Enter:  ; 87 slots, stack 64 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x28) = 0x0
    6: *(u64 *)(r10 - 0x30) = 0x0
    7: *(u64 *)(r10 - 0x38) = 0x0
    8: r1 = 0x1
    9: if w1 != 0x0 goto +0x8
   10: r3 = r6
   11: r3 += 0x0
   12: r1 = r10
   13: r1 += -0x8
   14: r2 = 0x8
   15: call 0x71
   16: r7 = *(u64 *)(r10 - 0x8)
   17: goto +0x7
   18: r3 = r6
   19: r3 += 0x70
   20: r1 = r10
   21: r1 += -0x10
   22: r2 = 0x8
   23: call 0x71
   24: r7 = *(u64 *)(r10 - 0x10)
   25: r1 = 0x1
   26: if w1 != 0x0 goto +0x9
   27: r3 = r6
   28: r3 += 0x0
   29: r3 += 0x8
   30: r1 = r10
   31: r1 += -0x18
   32: r2 = 0x8
   33: call 0x71
   34: r8 = *(u64 *)(r10 - 0x18)
   35: goto +0x7
   36: r3 = r6
   37: r3 += 0x68
   38: r1 = r10
   39: r1 += -0x20
   40: r2 = 0x8
   41: call 0x71
   42: r8 = *(u64 *)(r10 - 0x20)
   43: r1 = 0x1
   44: if w1 != 0x0 goto +0x9
   45: r6 += 0x0
   46: r6 += 0x10
   47: r3 = r6
   48: r1 = r10
   49: r1 += -0x28
   50: r2 = 0x8
   51: call 0x71
   52: r9 = *(u64 *)(r10 - 0x28)
   53: goto +0x7
   54: r6 += 0x60
   55: r3 = r6
   56: r1 = r10
   57: r1 += -0x30
   58: r2 = 0x8
   59: call 0x71
   60: r9 = *(u64 *)(r10 - 0x30)
   61: call ConnectProbe.IsTheTest
   62: if w0 == 0x0 goto +0x16
   63: if w9 != 0x10 goto +0x15
   64: if r7 == 0x0 goto +0x14
   65: if r8 == 0x0 goto +0x13
   66: r1 = 0x0
   67: call ConnectProbe.Count
   68: *(u32 *)(r10 - 0x40) = 0x2
   69: r1 = map[seen] ll
   71: r2 = r10
   72: r2 += -0x40
   73: call 0x1
   74: r6 = r0
   75: if r6 == 0x0 goto +0x9
   76: r7 += 0x0
   77: r7 += 0x10
   78: r3 = r7
   79: r1 = r10
   80: r1 += -0x38
   81: r2 = 0x2
   82: call 0x71
   83: w1 = *(u16 *)(r10 - 0x38)
   84: *(u64 *)(r6 + 0x0) = r1
   85: w0 = 0x0
   86: exit
        ; insn 8: CoreFieldExists pt_regs.di
        ; insn 11: CoreFieldOffset pt_regs___arm64.regs
        ; insn 19: CoreFieldOffset pt_regs.di
        ; insn 25: CoreFieldExists pt_regs.di
        ; insn 28: CoreFieldOffset pt_regs___arm64.regs
        ; insn 37: CoreFieldOffset pt_regs.si
        ; insn 43: CoreFieldExists pt_regs.di
        ; insn 45: CoreFieldOffset pt_regs___arm64.regs
        ; insn 54: CoreFieldOffset pt_regs.dx
        ; insn 61: Call ConnectProbe.IsTheTest
        ; insn 67: Call ConnectProbe.Count
        ; insn 69: MapFd seen
        ; insn 76: CoreFieldOffset sock.__sk_common
        ; insn 77: CoreFieldOffset sock_common.skc_family

ConnectProbe.Return:  ; 27 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r1 = 0x1
    4: if w1 != 0x0 goto +0x8
    5: r6 += 0x0
    6: r3 = r6
    7: r1 = r10
    8: r1 += -0x8
    9: r2 = 0x8
   10: call 0x71
   11: r7 = *(u64 *)(r10 - 0x8)
   12: goto +0x7
   13: r6 += 0x50
   14: r3 = r6
   15: r1 = r10
   16: r1 += -0x10
   17: r2 = 0x8
   18: call 0x71
   19: r7 = *(u64 *)(r10 - 0x10)
   20: call ConnectProbe.IsTheTest
   21: if w0 == 0x0 goto +0x3
   22: if w7 != 0x0 goto +0x2
   23: r1 = 0x1
   24: call ConnectProbe.Count
   25: w0 = 0x0
   26: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.ax
        ; insn 20: Call ConnectProbe.IsTheTest
        ; insn 24: Call ConnectProbe.Count

ConnectProbe.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

ConnectProbe.Count:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd seen
