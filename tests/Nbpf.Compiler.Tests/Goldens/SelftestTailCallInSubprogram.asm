object Nbpf.Compiler.Fixtures.SelftestTailCallInSubprogram

SelftestTailCallInSubprogram.Classifier0:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r2 = global[count] ll
    2: r2 = *(u64 *)(r2 + 0x0)
    3: r3 = 0x1
    4: r2 += r3
    5: r3 = global[count] ll
    7: *(u64 *)(r3 + 0x0) = r2
    8: call SelftestTailCallInSubprogram.SubprogTail
    9: r1 = r0
   10: w0 = w1
   11: exit
        ; insn 0: GlobalData count
        ; insn 5: GlobalData count
        ; insn 8: Call SelftestTailCallInSubprogram.SubprogTail

SelftestTailCallInSubprogram.Entry:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r2 = map[jmpTable] ll
    2: r3 = 0x0
    3: call 0xc
    4: w0 = 0x0
    5: exit
        ; insn 0: MapFd jmpTable

SelftestTailCallInSubprogram.SubprogTail:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x1
    5: if r3 > r2 goto +0x11
    6: w1 = *(u8 *)(r1 + 0x0)
    7: *(u8 *)(r10 - 0x8) = w1
    8: w1 = *(u8 *)(r10 - 0x8)
    9: if w1 != 0x0 goto +0x6
   10: r1 = r6
   11: r2 = map[jmpTable] ll
   13: r3 = 0x0
   14: call 0xc
   15: goto +0x5
   16: r1 = r6
   17: r2 = map[jmpTable] ll
   19: r3 = 0x1
   20: call 0xc
   21: w0 = 0x1
   22: exit
   23: *(u8 *)(r10 - 0x8) = 0x0
   24: goto -0xf
        ; insn 11: MapFd jmpTable
        ; insn 17: MapFd jmpTable
