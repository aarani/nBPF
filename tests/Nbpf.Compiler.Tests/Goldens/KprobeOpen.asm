object Nbpf.Compiler.Fixtures.KprobeOpen

KprobeOpen.Enter:  ; 48 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: call KprobeOpen.IsTheTestThread
    4: if w0 == 0x0 goto +0x29
    5: *(u32 *)(r10 - 0x18) = 0x0
    6: r1 = map[counts] ll
    8: r2 = r10
    9: r2 += -0x18
   10: call 0x1
   11: r7 = r0
   12: *(u32 *)(r10 - 0x18) = 0x1
   13: r1 = map[counts] ll
   15: r2 = r10
   16: r2 += -0x18
   17: call 0x1
   18: r8 = r0
   19: if r7 == 0x0 goto +0x1a
   20: if r8 == 0x0 goto +0x19
   21: r1 = *(u64 *)(r7 + 0x0)
   22: r1 += 0x1
   23: *(u64 *)(r7 + 0x0) = r1
   24: r1 = 0x1
   25: if w1 != 0x0 goto +0x9
   26: r6 += 0x0
   27: r6 += 0x0
   28: r3 = r6
   29: r1 = r10
   30: r1 += -0x8
   31: r2 = 0x8
   32: call 0x71
   33: r7 = *(u64 *)(r10 - 0x8)
   34: goto +0x7
   35: r6 += 0x70
   36: r3 = r6
   37: r1 = r10
   38: r1 += -0x10
   39: r2 = 0x8
   40: call 0x71
   41: r7 = *(u64 *)(r10 - 0x10)
   42: if w7 != -0x64 goto +0x3
   43: r1 = *(u64 *)(r8 + 0x0)
   44: r1 += 0x1
   45: *(u64 *)(r8 + 0x0) = r1
   46: w0 = 0x0
   47: exit
        ; insn 3: Call KprobeOpen.IsTheTestThread
        ; insn 6: MapFd counts
        ; insn 13: MapFd counts
        ; insn 24: CoreFieldExists pt_regs.di
        ; insn 26: CoreFieldOffset pt_regs___arm64.regs
        ; insn 35: CoreFieldOffset pt_regs.di

KprobeOpen.Return:  ; 46 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: call KprobeOpen.IsTheTestThread
    4: if w0 == 0x0 goto +0x27
    5: *(u32 *)(r10 - 0x28) = 0x2
    6: r1 = map[counts] ll
    8: r2 = r10
    9: r2 += -0x28
   10: call 0x1
   11: if r0 == 0x0 goto +0x20
   12: r1 = *(u64 *)(r0 + 0x0)
   13: r1 += 0x1
   14: *(u64 *)(r0 + 0x0) = r1
   15: r1 = 0x1
   16: if w1 != 0x0 goto +0x9
   17: r6 += 0x0
   18: r6 += 0x0
   19: r3 = r6
   20: r1 = r10
   21: r1 += -0x18
   22: r2 = 0x8
   23: call 0x71
   24: r7 = *(u64 *)(r10 - 0x18)
   25: goto +0x7
   26: r6 += 0x50
   27: r3 = r6
   28: r1 = r10
   29: r1 += -0x20
   30: r2 = 0x8
   31: call 0x71
   32: r7 = *(u64 *)(r10 - 0x20)
   33: if r7 s< 0x0 goto +0xa
   34: *(u64 *)(r10 - 0x8) = 0x1
   35: *(u32 *)(r10 - 0x10) = w7
   36: r1 = map[fds] ll
   38: r2 = r10
   39: r2 += -0x10
   40: r3 = r10
   41: r3 += -0x8
   42: r4 = 0x0
   43: call 0x2
   44: w0 = 0x0
   45: exit
        ; insn 3: Call KprobeOpen.IsTheTestThread
        ; insn 6: MapFd counts
        ; insn 15: CoreFieldExists pt_regs.di
        ; insn 17: CoreFieldOffset pt_regs___arm64.regs
        ; insn 26: CoreFieldOffset pt_regs.ax
        ; insn 36: MapFd fds

KprobeOpen.IsTheTestThread:  ; 21 slots, stack 16 bytes (0 spilled)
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
