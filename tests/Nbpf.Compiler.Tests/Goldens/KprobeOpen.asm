object Nbpf.Compiler.Fixtures.KprobeOpen

KprobeOpen.Enter:  ; 60 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: call KprobeOpen.IsTheTestThread
    4: r1 = r0
    5: if w1 != 0x0 goto +0x2
    6: w0 = 0x0
    7: exit
    8: *(u32 *)(r10 - 0x18) = 0x0
    9: r1 = map[counts] ll
   11: r2 = r10
   12: r2 += -0x18
   13: call 0x1
   14: r7 = r0
   15: *(u32 *)(r10 - 0x18) = 0x1
   16: r1 = map[counts] ll
   18: r2 = r10
   19: r2 += -0x18
   20: call 0x1
   21: r8 = r0
   22: if r7 == 0x0 goto +0x23
   23: if r8 == 0x0 goto +0x22
   24: r1 = *(u64 *)(r7 + 0x0)
   25: r2 = 0x1
   26: r1 += r2
   27: *(u64 *)(r7 + 0x0) = r1
   28: r1 = 0x1
   29: if w1 != 0x0 goto +0xb
   30: r1 = r6
   31: r1 += 0x0
   32: r1 += 0x0
   33: r3 = r1
   34: r1 = r10
   35: r1 += -0x8
   36: r2 = 0x8
   37: call 0x71
   38: r1 = *(u64 *)(r10 - 0x8)
   39: r7 = r1
   40: goto +0x9
   41: r1 = r6
   42: r1 += 0x70
   43: r3 = r1
   44: r1 = r10
   45: r1 += -0x10
   46: r2 = 0x8
   47: call 0x71
   48: r1 = *(u64 *)(r10 - 0x10)
   49: r7 = r1
   50: w1 = w7
   51: if w1 != -0x64 goto +0x4
   52: r1 = *(u64 *)(r8 + 0x0)
   53: r2 = 0x1
   54: r1 += r2
   55: *(u64 *)(r8 + 0x0) = r1
   56: w0 = 0x0
   57: exit
   58: w0 = 0x0
   59: exit
        ; insn 3: Call KprobeOpen.IsTheTestThread
        ; insn 9: MapFd counts
        ; insn 16: MapFd counts
        ; insn 28: CoreFieldExists pt_regs.di
        ; insn 31: CoreFieldOffset pt_regs___arm64.regs
        ; insn 42: CoreFieldOffset pt_regs.di

KprobeOpen.Return:  ; 61 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: call KprobeOpen.IsTheTestThread
    4: r1 = r0
    5: if w1 != 0x0 goto +0x2
    6: w0 = 0x0
    7: exit
    8: *(u32 *)(r10 - 0x28) = 0x2
    9: r1 = map[counts] ll
   11: r2 = r10
   12: r2 += -0x28
   13: call 0x1
   14: r1 = r0
   15: if r1 == 0x0 goto +0x2b
   16: r2 = *(u64 *)(r1 + 0x0)
   17: r3 = 0x1
   18: r2 += r3
   19: *(u64 *)(r1 + 0x0) = r2
   20: r1 = 0x1
   21: if w1 != 0x0 goto +0xb
   22: r1 = r6
   23: r1 += 0x0
   24: r1 += 0x0
   25: r3 = r1
   26: r1 = r10
   27: r1 += -0x18
   28: r2 = 0x8
   29: call 0x71
   30: r1 = *(u64 *)(r10 - 0x18)
   31: r7 = r1
   32: goto +0x9
   33: r1 = r6
   34: r1 += 0x50
   35: r3 = r1
   36: r1 = r10
   37: r1 += -0x20
   38: r2 = 0x8
   39: call 0x71
   40: r1 = *(u64 *)(r10 - 0x20)
   41: r7 = r1
   42: r1 = 0x0
   43: if r7 s< r1 goto +0xd
   44: r1 = 0x1
   45: *(u64 *)(r10 - 0x8) = r1
   46: w1 = w7
   47: *(u32 *)(r10 - 0x10) = w1
   48: r1 = 0x0
   49: r4 = r1
   50: r1 = map[fds] ll
   52: r2 = r10
   53: r2 += -0x10
   54: r3 = r10
   55: r3 += -0x8
   56: call 0x2
   57: w0 = 0x0
   58: exit
   59: w0 = 0x0
   60: exit
        ; insn 3: Call KprobeOpen.IsTheTestThread
        ; insn 9: MapFd counts
        ; insn 20: CoreFieldExists pt_regs.di
        ; insn 23: CoreFieldOffset pt_regs___arm64.regs
        ; insn 34: CoreFieldOffset pt_regs.ax
        ; insn 50: MapFd fds

KprobeOpen.IsTheTestThread:  ; 22 slots, stack 16 bytes (0 spilled)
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
