object Nbpf.Compiler.Fixtures.SelftestLoop1

SelftestLoop1.NestedLoops:  ; 20 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: if w2 s< 0xfa goto +0x1
    3: exit
    4: w3 = 0x0
    5: goto +0xb
    6: if w3 s>= 0xf9 goto +0xb
    7: r4 = r2
    8: w4 &= 0x1
    9: if w4 != 0x0 goto +0x2
   10: r4 = r2
   11: goto +0x1
   12: r4 = *(u64 *)(r1 + 0x0)
   13: r5 = r3
   14: w5 *= w4
   15: w0 += w5
   16: w3 += 0x1
   17: if w3 s< w2 goto -0xc
   18: w2 += 0x1
   19: goto -0x12
