object Nbpf.Compiler.Fixtures.LoopWhileCapped

LoopWhileCapped.Run:  ; 42 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x20
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w1 = *(u8 *)(r1 + 0x0)
   16: w1 += 0x3
   17: w2 = 0x0
   18: if w1 == 0x1 goto +0x10
   19: if w2 s>= 0x64 goto +0xf
   20: r3 = r1
   21: w3 &= 0x1
   22: r4 = r1
   23: w4 *= 0x3
   24: w4 += 0x1
   25: r5 = r3
   26: w5 *= w4
   27: w4 = 0x1
   28: w4 -= w3
   29: w1 /= 0x2
   30: w4 *= w1
   31: w5 += w4
   32: w2 += 0x1
   33: r1 = r5
   34: goto -0x11
   35: r2 <<= 0x20
   36: r2 s>>= 0x20
   37: *(u64 *)(r0 + 0x0) = r2
   38: w0 = 0x1
   39: exit
   40: w0 = 0x0
   41: exit
        ; insn 2: MapFd total
