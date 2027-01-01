object Nbpf.Compiler.Fixtures.LoopDownCount

LoopDownCount.Run:  ; 35 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x18
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w2 = *(u8 *)(r2 + 0x0)
   17: r3 = 0x0
   18: w2 &= 0xf
   19: if w2 > 0x0 goto +0x3
   20: *(u64 *)(r1 + 0x0) = r3
   21: w0 = 0x1
   22: exit
   23: r4 = r2
   24: w4 *= 0x5
   25: w4 = w4
   26: r6 = r3
   27: r6 += r4
   28: r4 = r2
   29: w4 -= 0x1
   30: r2 = r4
   31: r3 = r6
   32: goto -0xe
   33: w0 = 0x0
   34: exit
        ; insn 2: MapFd total
