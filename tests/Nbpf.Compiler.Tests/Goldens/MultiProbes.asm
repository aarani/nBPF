object Nbpf.Compiler.Fixtures.MultiProbes

MultiProbes.KernelEntry:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: call MultiProbes.IsTheTestThread
    2: if w0 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: r1 = 0x0
    6: r2 = 0x1
    7: call MultiProbes.Add
    8: r1 = r6
    9: call 0xae
   10: r2 = r0
   11: r1 = 0x2
   12: call MultiProbes.Add
   13: goto -0xb
        ; insn 1: Call MultiProbes.IsTheTestThread
        ; insn 7: Call MultiProbes.Add
        ; insn 12: Call MultiProbes.Add

MultiProbes.KernelReturn:  ; 7 slots, stack 0 bytes (0 spilled)
    0: call MultiProbes.IsTheTestThread
    1: if w0 == 0x0 goto +0x3
    2: r1 = 0x1
    3: r2 = 0x1
    4: call MultiProbes.Add
    5: w0 = 0x0
    6: exit
        ; insn 0: Call MultiProbes.IsTheTestThread
        ; insn 4: Call MultiProbes.Add

MultiProbes.Open:  ; 28 slots, stack 16 bytes (0 spilled)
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
   13: r6 += 0x70
   14: r3 = r6
   15: r1 = r10
   16: r1 += -0x10
   17: r2 = 0x8
   18: call 0x71
   19: r7 = *(u64 *)(r10 - 0x10)
   20: call MultiProbes.IsTheTestThread
   21: if w0 == 0x0 goto +0x4
   22: if w7 != -0x64 goto +0x3
   23: r1 = 0xb
   24: r2 = 0x1
   25: call MultiProbes.Add
   26: w0 = 0x0
   27: exit
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.di
        ; insn 20: Call MultiProbes.IsTheTestThread
        ; insn 25: Call MultiProbes.Add

MultiProbes.UserEntry:  ; 33 slots, stack 16 bytes (0 spilled)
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
   13: r6 += 0x70
   14: r3 = r6
   15: r1 = r10
   16: r1 += -0x10
   17: r2 = 0x8
   18: call 0x71
   19: r7 = *(u64 *)(r10 - 0x10)
   20: call MultiProbes.IsTheTestThread
   21: if w0 != 0x0 goto +0x2
   22: w0 = 0x0
   23: exit
   24: r1 = 0x3
   25: r2 = 0x1
   26: call MultiProbes.Add
   27: r7 <<= 0x20
   28: r7 s>>= 0x20
   29: r2 = r7
   30: r1 = 0x5
   31: call MultiProbes.Add
   32: goto -0xb
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.di
        ; insn 20: Call MultiProbes.IsTheTestThread
        ; insn 26: Call MultiProbes.Add
        ; insn 31: Call MultiProbes.Add

MultiProbes.UserReturn:  ; 33 slots, stack 16 bytes (0 spilled)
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
   20: call MultiProbes.IsTheTestThread
   21: if w0 != 0x0 goto +0x2
   22: w0 = 0x0
   23: exit
   24: r1 = 0x4
   25: r2 = 0x1
   26: call MultiProbes.Add
   27: r7 <<= 0x20
   28: r7 s>>= 0x20
   29: r2 = r7
   30: r1 = 0x6
   31: call MultiProbes.Add
   32: goto -0xb
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.ax
        ; insn 20: Call MultiProbes.IsTheTestThread
        ; insn 26: Call MultiProbes.Add
        ; insn 31: Call MultiProbes.Add

MultiProbes.Enter:  ; 33 slots, stack 16 bytes (0 spilled)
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
   13: r6 += 0x70
   14: r3 = r6
   15: r1 = r10
   16: r1 += -0x10
   17: r2 = 0x8
   18: call 0x71
   19: r7 = *(u64 *)(r10 - 0x10)
   20: call MultiProbes.IsTheTestThread
   21: if w0 != 0x0 goto +0x2
   22: w0 = 0x0
   23: exit
   24: r1 = 0x7
   25: r2 = 0x1
   26: call MultiProbes.Add
   27: r7 <<= 0x20
   28: r7 s>>= 0x20
   29: r2 = r7
   30: r1 = 0x9
   31: call MultiProbes.Add
   32: goto -0xb
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.di
        ; insn 20: Call MultiProbes.IsTheTestThread
        ; insn 26: Call MultiProbes.Add
        ; insn 31: Call MultiProbes.Add

MultiProbes.Leave:  ; 33 slots, stack 16 bytes (0 spilled)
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
   20: call MultiProbes.IsTheTestThread
   21: if w0 != 0x0 goto +0x2
   22: w0 = 0x0
   23: exit
   24: r1 = 0x8
   25: r2 = 0x1
   26: call MultiProbes.Add
   27: r7 <<= 0x20
   28: r7 s>>= 0x20
   29: r2 = r7
   30: r1 = 0xa
   31: call MultiProbes.Add
   32: goto -0xb
        ; insn 3: CoreFieldExists pt_regs.di
        ; insn 5: CoreFieldOffset pt_regs___arm64.regs
        ; insn 13: CoreFieldOffset pt_regs.ax
        ; insn 20: Call MultiProbes.IsTheTestThread
        ; insn 26: Call MultiProbes.Add
        ; insn 31: Call MultiProbes.Add

MultiProbes.IsTheTestThread:  ; 21 slots, stack 16 bytes (0 spilled)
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

MultiProbes.Add:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[counts] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: lock *(u64 *)(r0 + 0x0) += r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd counts
