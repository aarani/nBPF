object Nbpf.Compiler.Fixtures.LoopClamped

LoopClamped.Run:  ; 33 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x17
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w1 = *(u8 *)(r1 + 0x0)
   16: r2 = 0x0
   17: w3 = 0x0
   18: goto +0x6
   19: if w3 >= 0x1f goto +0x8
   20: r4 = r3
   21: w4 *= 0x3
   22: w4 += w1
   23: r2 += r4
   24: w3 += 0x1
   25: r4 = r1
   26: w4 &= 0x1f
   27: if w3 < w4 goto -0x9
   28: *(u64 *)(r0 + 0x0) = r2
   29: w0 = 0x1
   30: exit
   31: w0 = 0x0
   32: exit
        ; insn 2: MapFd total
