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
   10: w4 = 0x10
   11: w4 -= w2
   12: if w3 >= w4 goto +0x1
   13: if w3 < 0x10 goto +0x1a
   14: w2 += 0x1
   15: if w2 < 0x8 goto -0x7
   16: w4 = 0xa
   17: w5 = 0x0
   18: if w5 >= w4 goto +0x1
   19: if w5 < 0xa goto +0x11
   20: w4 -= 0x1
   21: if w4 > 0x1 goto -0x5
   22: w6 = 0x0
   23: w7 = 0x8
   24: if w7 s<= w6 goto +0x1
   25: if w7 s> 0x0 goto +0x5
   26: w6 += 0x1
   27: if w6 s< 0x4 goto -0x5
   28: *(u64 *)(r0 + 0x0) = r1
   29: w0 = 0x1
   30: exit
   31: r8 = r7
   32: r8 <<= 0x20
   33: r8 s>>= 0x20
   34: r1 += r8
   35: w7 -= 0x1
   36: goto -0xd
   37: r1 += r5
   38: w5 += 0x1
   39: goto -0x16
   40: r1 += r3
   41: w3 += 0x1
   42: goto -0x21
   43: w0 = 0x0
   44: exit
        ; insn 1: MapFd total
