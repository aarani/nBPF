object Nbpf.Compiler.Fixtures.SelftestLoop4

SelftestLoop4.Combinations:  ; 13 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: w2 = 0x0
    2: if w2 s< 0x14 goto +0x1
    3: exit
    4: w3 = *(u32 *)(r1 + 0x0)
    5: if w3 == 0x0 goto +0x5
    6: r3 = r2
    7: w3 &= 0x1f
    8: w4 = 0x1
    9: w4 <<= w3
   10: w0 |= w4
   11: w2 += 0x1
   12: goto -0xb
