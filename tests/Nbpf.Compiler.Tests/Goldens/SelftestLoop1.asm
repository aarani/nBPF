object Nbpf.Compiler.Fixtures.SelftestLoop1

SelftestLoop1.NestedLoops:  ; 20 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: if w2 s< 0xfa goto +0x1
    3: exit
    4: w3 = 0x0
    5: if w3 s>= w2 goto +0x1
    6: if w3 s< 0xf9 goto +0x2
    7: w2 += 0x1
    8: goto -0x7
    9: r4 = r2
   10: w4 &= 0x1
   11: if w4 != 0x0 goto +0x2
   12: r4 = r2
   13: goto +0x1
   14: r4 = *(u64 *)(r1 + 0x0)
   15: r5 = r3
   16: w5 *= w4
   17: w0 += w5
   18: w3 += 0x1
   19: goto -0xf
