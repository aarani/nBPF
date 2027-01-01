object Nbpf.Compiler.Fixtures.SelftestLoop4

SelftestLoop4.Combinations:  ; 10 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: w1 = *(u32 *)(r1 + 0x0)
    3: if w1 == 0x0 goto +0x3
    4: w3 = 0x1
    5: w3 <<= w2
    6: w0 |= w3
    7: w2 += 0x1
    8: if w2 s< 0x14 goto -0x6
    9: exit
