object Nbpf.Compiler.Fixtures.SelftestLoop4

SelftestLoop4.Combinations:  ; 11 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: if w2 s< 0x14 goto +0x1
    3: exit
    4: w3 = *(u32 *)(r1 + 0x0)
    5: if w3 == 0x0 goto +0x3
    6: w3 = 0x1
    7: w3 <<= w2
    8: w0 |= w3
    9: w2 += 0x1
   10: goto -0x9
