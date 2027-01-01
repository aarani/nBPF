object Nbpf.Compiler.Fixtures.LoopNested

LoopNested.Run:  ; 33 slots, stack 8 bytes (0 spilled)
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
   18: if w3 < 0x8 goto +0x3
   19: *(u64 *)(r0 + 0x0) = r2
   20: w0 = 0x1
   21: exit
   22: w4 = 0x0
   23: r5 = r3
   24: w5 *= w4
   25: w5 += w1
   26: r2 += r5
   27: w4 += 0x1
   28: if w4 < 0x8 goto -0x6
   29: w3 += 0x1
   30: goto -0xd
   31: w0 = 0x0
   32: exit
        ; insn 2: MapFd total
