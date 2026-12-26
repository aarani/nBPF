object Nbpf.Compiler.Fixtures.LoopClamped

LoopClamped.Run:  ; 44 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1f
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x1c
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = 0x0
   21: w4 = 0x0
   22: r6 = r2
   23: w6 &= 0x1f
   24: if w4 >= w6 goto +0x1
   25: if w4 < 0x1f goto +0x3
   26: *(u64 *)(r1 + 0x0) = r3
   27: w0 = 0x1
   28: exit
   29: r6 = r4
   30: w6 *= 0x3
   31: w6 += w2
   32: w6 = w6
   33: r7 = r3
   34: r7 += r6
   35: r6 = r4
   36: w6 += 0x1
   37: r4 = r6
   38: r3 = r7
   39: goto -0x12
   40: w0 = 0x0
   41: exit
   42: *(u8 *)(r10 - 0x8) = 0x0
   43: goto -0x1b
        ; insn 2: MapFd total
