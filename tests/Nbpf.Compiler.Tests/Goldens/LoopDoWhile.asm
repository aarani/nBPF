object Nbpf.Compiler.Fixtures.LoopDoWhile

LoopDoWhile.Run:  ; 45 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x24
    7: r1 = 0x0
    8: w2 = 0x0
    9: w3 = 0x0
   10: goto +0x3
   11: if w3 >= 0x10 goto +0x5
   12: r1 += r3
   13: w3 += 0x1
   14: w4 = 0x10
   15: w4 -= w2
   16: if w3 < w4 goto -0x6
   17: w2 += 0x1
   18: if w2 < 0x8 goto -0xa
   19: w4 = 0xa
   20: w5 = 0x0
   21: goto +0x3
   22: if w5 >= 0xa goto +0x3
   23: r1 += r5
   24: w5 += 0x1
   25: if w5 < w4 goto -0x4
   26: w4 -= 0x1
   27: if w4 > 0x1 goto -0x8
   28: w6 = 0x0
   29: w7 = 0x8
   30: goto +0x6
   31: if w7 s<= 0x0 goto +0x6
   32: r8 = r7
   33: r8 <<= 0x20
   34: r8 s>>= 0x20
   35: r1 += r8
   36: w7 -= 0x1
   37: if w7 s> w6 goto -0x7
   38: w6 += 0x1
   39: if w6 s< 0x4 goto -0xb
   40: *(u64 *)(r0 + 0x0) = r1
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 1: MapFd total
