object Nbpf.Compiler.Fixtures.LircHelpers

LircHelpers.Keys:  ; 30 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w1 &= -0x1000000
    3: if w1 == 0x1000000 goto +0x2
    4: w0 = 0x0
    5: exit
    6: r1 = r6
    7: r2 = 0x1
    8: r3 = 0x42
    9: r4 = 0x0
   10: call 0x4e
   11: r0 += 0x1
   12: r2 = r0
   13: r1 = 0x1
   14: call LircHelpers.Set
   15: r1 = r6
   16: call 0x4d
   17: r0 += 0x1
   18: r2 = r0
   19: r1 = 0x2
   20: call LircHelpers.Set
   21: r1 = r6
   22: r2 = 0x1
   23: r3 = 0x1
   24: call 0x5c
   25: r0 += 0x1
   26: r2 = r0
   27: r1 = 0x3
   28: call LircHelpers.Set
   29: goto -0x1a
        ; insn 14: Call LircHelpers.Set
        ; insn 20: Call LircHelpers.Set
        ; insn 28: Call LircHelpers.Set

LircHelpers.Set:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
