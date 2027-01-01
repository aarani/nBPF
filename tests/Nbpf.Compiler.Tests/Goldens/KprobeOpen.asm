object Nbpf.Compiler.Fixtures.KprobeOpen

KprobeOpen.Enter:  ; 67 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: r1 = r10
    6: r1 += -0x20
    7: r2 = 0x10
    8: call 0x10
    9: r1 = *(u64 *)(r10 - 0x20)
   10: r2 = global[ExpectedLow] ll
   12: r2 = *(u64 *)(r2 + 0x0)
   13: if r1 != r2 goto +0x8
   14: r1 = *(u64 *)(r10 - 0x18)
   15: r2 = global[ExpectedHigh] ll
   17: r2 = *(u64 *)(r2 + 0x0)
   18: w3 = 0x1
   19: if r1 == r2 goto +0x1
   20: w3 = 0x0
   21: goto +0x1
   22: w3 = 0x0
   23: if w3 == 0x0 goto +0x29
   24: *(u32 *)(r10 - 0x28) = 0x0
   25: r1 = map[counts] ll
   27: r2 = r10
   28: r2 += -0x28
   29: call 0x1
   30: r7 = r0
   31: *(u32 *)(r10 - 0x28) = 0x1
   32: r1 = map[counts] ll
   34: r2 = r10
   35: r2 += -0x28
   36: call 0x1
   37: r8 = r0
   38: if r7 == 0x0 goto +0x1a
   39: if r8 == 0x0 goto +0x19
   40: r1 = *(u64 *)(r7 + 0x0)
   41: r1 += 0x1
   42: *(u64 *)(r7 + 0x0) = r1
   43: r1 = 0x1
   44: if w1 != 0x0 goto +0x9
   45: r6 += 0x0
   46: r6 += 0x0
   47: r3 = r6
   48: r1 = r10
   49: r1 += -0x8
   50: r2 = 0x8
   51: call 0x71
   52: r7 = *(u64 *)(r10 - 0x8)
   53: goto +0x7
   54: r6 += 0x70
   55: r3 = r6
   56: r1 = r10
   57: r1 += -0x10
   58: r2 = 0x8
   59: call 0x71
   60: r7 = *(u64 *)(r10 - 0x10)
   61: if w7 != -0x64 goto +0x3
   62: r1 = *(u64 *)(r8 + 0x0)
   63: r1 += 0x1
   64: *(u64 *)(r8 + 0x0) = r1
   65: w0 = 0x0
   66: exit
        ; insn 10: GlobalData ExpectedLow
        ; insn 15: GlobalData ExpectedHigh
        ; insn 25: MapFd counts
        ; insn 32: MapFd counts
        ; insn 43: CoreFieldExists pt_regs.di
        ; insn 45: CoreFieldOffset pt_regs___arm64.regs
        ; insn 54: CoreFieldOffset pt_regs.di

KprobeOpen.Return:  ; 65 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: r1 = r10
    6: r1 += -0x30
    7: r2 = 0x10
    8: call 0x10
    9: r1 = *(u64 *)(r10 - 0x30)
   10: r2 = global[ExpectedLow] ll
   12: r2 = *(u64 *)(r2 + 0x0)
   13: if r1 != r2 goto +0x8
   14: r1 = *(u64 *)(r10 - 0x28)
   15: r2 = global[ExpectedHigh] ll
   17: r2 = *(u64 *)(r2 + 0x0)
   18: w3 = 0x1
   19: if r1 == r2 goto +0x1
   20: w3 = 0x0
   21: goto +0x1
   22: w3 = 0x0
   23: if w3 == 0x0 goto +0x27
   24: *(u32 *)(r10 - 0x38) = 0x2
   25: r1 = map[counts] ll
   27: r2 = r10
   28: r2 += -0x38
   29: call 0x1
   30: if r0 == 0x0 goto +0x20
   31: r1 = *(u64 *)(r0 + 0x0)
   32: r1 += 0x1
   33: *(u64 *)(r0 + 0x0) = r1
   34: r1 = 0x1
   35: if w1 != 0x0 goto +0x9
   36: r6 += 0x0
   37: r6 += 0x0
   38: r3 = r6
   39: r1 = r10
   40: r1 += -0x18
   41: r2 = 0x8
   42: call 0x71
   43: r7 = *(u64 *)(r10 - 0x18)
   44: goto +0x7
   45: r6 += 0x50
   46: r3 = r6
   47: r1 = r10
   48: r1 += -0x20
   49: r2 = 0x8
   50: call 0x71
   51: r7 = *(u64 *)(r10 - 0x20)
   52: if r7 s< 0x0 goto +0xa
   53: *(u64 *)(r10 - 0x8) = 0x1
   54: *(u32 *)(r10 - 0x10) = w7
   55: r1 = map[fds] ll
   57: r2 = r10
   58: r2 += -0x10
   59: r3 = r10
   60: r3 += -0x8
   61: r4 = 0x0
   62: call 0x2
   63: w0 = 0x0
   64: exit
        ; insn 10: GlobalData ExpectedLow
        ; insn 15: GlobalData ExpectedHigh
        ; insn 25: MapFd counts
        ; insn 34: CoreFieldExists pt_regs.di
        ; insn 36: CoreFieldOffset pt_regs___arm64.regs
        ; insn 45: CoreFieldOffset pt_regs.ax
        ; insn 55: MapFd fds
