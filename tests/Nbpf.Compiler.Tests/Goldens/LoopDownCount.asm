object Nbpf.Compiler.Fixtures.LoopDownCount

LoopDownCount.Run:  ; 29 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x13
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w1 = *(u8 *)(r1 + 0x0)
   16: r2 = 0x0
   17: w1 &= 0xf
   18: goto +0x4
   19: r3 = r1
   20: w3 *= 0x5
   21: r2 += r3
   22: w1 -= 0x1
   23: if w1 > 0x0 goto -0x5
   24: *(u64 *)(r0 + 0x0) = r2
   25: w0 = 0x1
   26: exit
   27: w0 = 0x0
   28: exit
        ; insn 2: MapFd total
