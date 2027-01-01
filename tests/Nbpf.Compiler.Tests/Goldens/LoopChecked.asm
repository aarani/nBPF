object Nbpf.Compiler.Fixtures.LoopChecked

LoopChecked.Run:  ; 32 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x16
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 > r2 goto +0x3
   13: w1 = *(u8 *)(r1 + 0x0)
   14: r2 = 0x0
   15: if w1 <= 0x20 goto +0x2
   16: w0 = 0x2
   17: exit
   18: w3 = 0x0
   19: goto +0x6
   20: if w3 >= 0x20 goto +0x6
   21: r4 = r3
   22: w4 *= 0x3
   23: w4 += w1
   24: r2 += r4
   25: w3 += 0x1
   26: if w3 < w1 goto -0x7
   27: *(u64 *)(r0 + 0x0) = r2
   28: w0 = 0x1
   29: exit
   30: w0 = 0x0
   31: exit
        ; insn 2: MapFd total
