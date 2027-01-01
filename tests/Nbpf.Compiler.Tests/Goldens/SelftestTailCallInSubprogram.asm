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

SelftestTailCallInSubprogram.SubprogTail:  ; 21 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x1
    5: if r3 > r2 goto +0x2
    6: w1 = *(u8 *)(r1 + 0x0)
    7: if w1 != 0x0 goto +0x6
    8: r1 = r6
    9: r2 = map[jmpTable] ll
   11: r3 = 0x0
   12: call 0xc
   13: goto +0x5
   14: r1 = r6
   15: r2 = map[jmpTable] ll
   17: r3 = 0x1
   18: call 0xc
   19: w0 = 0x1
   20: exit
        ; insn 9: MapFd jmpTable
        ; insn 15: MapFd jmpTable
