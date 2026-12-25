object Nbpf.Compiler.Fixtures.SelftestLoop1

SelftestLoop1.NestedLoops:  ; 31 slots, stack 0 bytes (0 spilled)
    0: w2 = 0x0
    1: w3 = 0x0
    2: if w3 s< 0xfa goto +0x2
    3: w0 = w2
    4: exit
    5: w4 = 0x0
    6: r6 = r2
    7: if w4 s>= w3 goto +0x1
    8: if w4 s< 0xf9 goto +0x5
    9: r7 = r3
   10: w7 += 0x1
   11: r3 = r7
   12: r2 = r6
   13: goto -0xc
   14: r2 = r3
   15: w2 &= 0x1
   16: if w2 != 0x0 goto +0x2
   17: r2 = r3
   18: goto +0x3
   19: r7 = *(u64 *)(r1 + 0x0)
   20: w7 = w7
   21: r2 = r7
   22: r7 = r4
   23: w7 *= w2
   24: r2 = r6
   25: w2 += w7
   26: r7 = r4
   27: w7 += 0x1
   28: r4 = r7
   29: r6 = r2
   30: goto -0x18
