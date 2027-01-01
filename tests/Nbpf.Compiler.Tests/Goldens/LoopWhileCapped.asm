object Nbpf.Compiler.Fixtures.LoopWhileCapped

LoopWhileCapped.Run:  ; 48 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x25
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w2 = *(u8 *)(r2 + 0x0)
   17: w2 += 0x3
   18: w3 = 0x0
   19: if w2 == 0x1 goto +0x14
   20: if w3 s>= 0x64 goto +0x13
   21: r4 = r2
   22: w4 &= 0x1
   23: r6 = r2
   24: w6 *= 0x3
   25: w6 += 0x1
   26: r7 = r4
   27: w7 *= w6
   28: w6 = 0x1
   29: w6 -= w4
   30: r4 = r2
   31: w4 /= 0x2
   32: w6 *= w4
   33: r4 = r7
   34: w4 += w6
   35: r6 = r3
   36: w6 += 0x1
   37: r2 = r4
   38: r3 = r6
   39: goto -0x15
   40: w2 = w3
   41: r2 <<= 0x20
   42: r2 s>>= 0x20
   43: *(u64 *)(r1 + 0x0) = r2
   44: w0 = 0x1
   45: exit
   46: w0 = 0x0
   47: exit
        ; insn 2: MapFd total
