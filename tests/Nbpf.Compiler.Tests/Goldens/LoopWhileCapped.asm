object Nbpf.Compiler.Fixtures.LoopWhileCapped

LoopWhileCapped.Run:  ; 53 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x28
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x25
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: w2 += 0x3
   21: w3 = 0x0
   22: if w2 == 0x1 goto +0x14
   23: if w3 s>= 0x64 goto +0x13
   24: r4 = r2
   25: w4 &= 0x1
   26: r6 = r2
   27: w6 *= 0x3
   28: w6 += 0x1
   29: r7 = r4
   30: w7 *= w6
   31: w6 = 0x1
   32: w6 -= w4
   33: r4 = r2
   34: w4 /= 0x2
   35: w6 *= w4
   36: r4 = r7
   37: w4 += w6
   38: r6 = r3
   39: w6 += 0x1
   40: r2 = r4
   41: r3 = r6
   42: goto -0x15
   43: w2 = w3
   44: r2 <<= 0x20
   45: r2 s>>= 0x20
   46: *(u64 *)(r1 + 0x0) = r2
   47: w0 = 0x1
   48: exit
   49: w0 = 0x0
   50: exit
   51: *(u8 *)(r10 - 0x8) = 0x0
   52: goto -0x24
        ; insn 2: MapFd total
