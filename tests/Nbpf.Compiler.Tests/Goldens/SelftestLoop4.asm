object Nbpf.Compiler.Fixtures.SelftestLoop4

SelftestLoop4.Combinations:  ; 11 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: w1 = *(u32 *)(r1 + 0x0)
    3: goto +0x5
    4: if w1 == 0x0 goto +0x3
    5: w3 = 0x1
    6: w3 <<= w2
    7: w0 |= w3
    8: w2 += 0x1
    9: if w2 s< 0x14 goto -0x6
   10: exit
