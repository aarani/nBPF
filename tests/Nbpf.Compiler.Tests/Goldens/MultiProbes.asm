object Nbpf.Compiler.Fixtures.MultiProbes

MultiProbes.KernelEntry:  ; 18 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: call MultiProbes.IsTheTestThread
    2: r1 = r0
    3: if w1 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: r1 = 0x1
    7: r2 = r1
    8: r1 = 0x0
    9: call MultiProbes.Add
   10: r1 = r6
   11: call 0xae
   12: r1 = r0
   13: r2 = r1
   14: r1 = 0x2
   15: call MultiProbes.Add
   16: w0 = 0x0
   17: exit
        ; insn 1: Call MultiProbes.IsTheTestThread
        ; insn 9: Call MultiProbes.Add
        ; insn 15: Call MultiProbes.Add

MultiProbes.KernelReturn:  ; 9 slots, stack 0 bytes (0 spilled)
    0: call MultiProbes.IsTheTestThread
    1: r1 = r0
    2: if w1 == 0x0 goto +0x4
    3: r1 = 0x1
    4: r2 = r1
    5: r1 = 0x1
    6: call MultiProbes.Add
    7: w0 = 0x0
    8: exit
        ; insn 0: Call MultiProbes.IsTheTestThread
        ; insn 6: Call MultiProbes.Add

MultiProbes.Open:  ; 35 slots, stack 16 bytes (0 spilled)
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
   16: r1 += 0x70
   17: r3 = r1
   18: r1 = r10
   19: r1 += -0x10
   20: r2 = 0x8
   21: call 0x71
   22: r1 = *(u64 *)(r10 - 0x10)
   23: r7 = r1
   24: w6 = w7
   25: call MultiProbes.IsTheTestThread
   26: r1 = r0
   27: if w1 == 0x0 goto +0x5
   28: if w6 != -0x64 goto +0x4
   29: r1 = 0x1
   30: r2 = r1
   31: r1 = 0xb
   32: call MultiProbes.Add
   33: w0 = 0x0
   34: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.di
        ; insn 25: Call MultiProbes.IsTheTestThread
        ; insn 32: Call MultiProbes.Add

MultiProbes.UserEntry:  ; 42 slots, stack 16 bytes (0 spilled)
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
   16: r1 += 0x70
   17: r3 = r1
   18: r1 = r10
   19: r1 += -0x10
   20: r2 = 0x8
   21: call 0x71
   22: r1 = *(u64 *)(r10 - 0x10)
   23: r7 = r1
   24: w6 = w7
   25: call MultiProbes.IsTheTestThread
   26: r1 = r0
   27: if w1 != 0x0 goto +0x2
   28: w0 = 0x0
   29: exit
   30: r1 = 0x1
   31: r2 = r1
   32: r1 = 0x3
   33: call MultiProbes.Add
   34: w1 = w6
   35: r1 <<= 0x20
   36: r1 s>>= 0x20
   37: r2 = r1
   38: r1 = 0x5
   39: call MultiProbes.Add
   40: w0 = 0x0
   41: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.di
        ; insn 25: Call MultiProbes.IsTheTestThread
        ; insn 33: Call MultiProbes.Add
        ; insn 39: Call MultiProbes.Add

MultiProbes.UserReturn:  ; 42 slots, stack 16 bytes (0 spilled)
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
   25: call MultiProbes.IsTheTestThread
   26: r1 = r0
   27: if w1 != 0x0 goto +0x2
   28: w0 = 0x0
   29: exit
   30: r1 = 0x1
   31: r2 = r1
   32: r1 = 0x4
   33: call MultiProbes.Add
   34: w1 = w6
   35: r1 <<= 0x20
   36: r1 s>>= 0x20
   37: r2 = r1
   38: r1 = 0x6
   39: call MultiProbes.Add
   40: w0 = 0x0
   41: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.ax
        ; insn 25: Call MultiProbes.IsTheTestThread
        ; insn 33: Call MultiProbes.Add
        ; insn 39: Call MultiProbes.Add

MultiProbes.Enter:  ; 42 slots, stack 16 bytes (0 spilled)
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
   16: r1 += 0x70
   17: r3 = r1
   18: r1 = r10
   19: r1 += -0x10
   20: r2 = 0x8
   21: call 0x71
   22: r1 = *(u64 *)(r10 - 0x10)
   23: r7 = r1
   24: w6 = w7
   25: call MultiProbes.IsTheTestThread
   26: r1 = r0
   27: if w1 != 0x0 goto +0x2
   28: w0 = 0x0
   29: exit
   30: r1 = 0x1
   31: r2 = r1
   32: r1 = 0x7
   33: call MultiProbes.Add
   34: w1 = w6
   35: r1 <<= 0x20
   36: r1 s>>= 0x20
   37: r2 = r1
   38: r1 = 0x9
   39: call MultiProbes.Add
   40: w0 = 0x0
   41: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.di
        ; insn 25: Call MultiProbes.IsTheTestThread
        ; insn 33: Call MultiProbes.Add
        ; insn 39: Call MultiProbes.Add

MultiProbes.Leave:  ; 42 slots, stack 16 bytes (0 spilled)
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
   25: call MultiProbes.IsTheTestThread
   26: r1 = r0
   27: if w1 != 0x0 goto +0x2
   28: w0 = 0x0
   29: exit
   30: r1 = 0x1
   31: r2 = r1
   32: r1 = 0x8
   33: call MultiProbes.Add
   34: w1 = w6
   35: r1 <<= 0x20
   36: r1 s>>= 0x20
   37: r2 = r1
   38: r1 = 0xa
   39: call MultiProbes.Add
   40: w0 = 0x0
   41: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 6: CoreFieldOffset pt_regs___arm64.regs
        ; insn 16: CoreFieldOffset pt_regs.ax
        ; insn 25: Call MultiProbes.IsTheTestThread
        ; insn 33: Call MultiProbes.Add
        ; insn 39: Call MultiProbes.Add

MultiProbes.IsTheTestThread:  ; 22 slots, stack 16 bytes (0 spilled)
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

MultiProbes.Add:  ; 13 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[counts] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x2
    9: r2 = r6
   10: lock *(u64 *)(r1 + 0x0) += r2
   11: r0 = 0x0
   12: exit
        ; insn 2: MapFd counts
