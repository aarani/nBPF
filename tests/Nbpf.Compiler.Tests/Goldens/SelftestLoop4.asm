object Nbpf.Compiler.Fixtures.SelftestLoop4

SelftestLoop4.Combinations:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = 0x0
    1: w3 = 0x0
    2: if w3 s< 0x14 goto +0x2
    3: w0 = w2
    4: exit
    5: w4 = *(u32 *)(r1 + 0x0)
    6: if w4 != 0x0 goto +0x2
    7: r4 = r2
    8: goto +0x7
    9: r6 = r3
   10: w6 &= 0x1f
   11: w7 = 0x1
   12: w7 <<= w6
   13: r6 = r2
   14: w6 |= w7
   15: r4 = r6
   16: r6 = r3
   17: w6 += 0x1
   18: r3 = r6
   19: r2 = r4
   20: goto -0x13
