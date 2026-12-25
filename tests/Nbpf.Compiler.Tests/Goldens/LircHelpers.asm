object Nbpf.Compiler.Fixtures.LircHelpers

LircHelpers.Keys:  ; 38 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w1 &= -0x1000000
    3: if w1 == 0x1000000 goto +0x2
    4: w0 = 0x0
    5: exit
    6: r1 = 0x42
    7: r3 = r1
    8: r1 = r6
    9: r2 = 0x1
   10: r4 = 0x0
   11: call 0x4e
   12: r1 = r0
   13: r2 = 0x1
   14: r1 += r2
   15: r2 = r1
   16: r1 = 0x1
   17: call LircHelpers.Set
   18: r1 = r6
   19: call 0x4d
   20: r1 = r0
   21: r2 = 0x1
   22: r1 += r2
   23: r2 = r1
   24: r1 = 0x2
   25: call LircHelpers.Set
   26: r1 = r6
   27: r2 = 0x1
   28: r3 = 0x1
   29: call 0x5c
   30: r1 = r0
   31: r2 = 0x1
   32: r1 += r2
   33: r2 = r1
   34: r1 = 0x3
   35: call LircHelpers.Set
   36: w0 = 0x0
   37: exit
        ; insn 17: Call LircHelpers.Set
        ; insn 25: Call LircHelpers.Set
        ; insn 35: Call LircHelpers.Set

LircHelpers.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
