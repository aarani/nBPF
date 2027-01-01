object Nbpf.Compiler.Fixtures.LoopSignedLimit

LoopSignedLimit.Run:  ; 52 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x2a
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r1 = map[limit] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: if r0 == 0x0 goto +0x23
   15: w1 = *(u32 *)(r0 + 0x0)
   16: if w1 s<= 0x40 goto +0x2
   17: w0 = 0x2
   18: exit
   19: r2 = 0x0
   20: w3 = 0x0
   21: if w3 s>= w1 goto +0x1
   22: if w3 s< 0x40 goto +0x15
   23: r4 = r1
   24: if w4 s<= 0x0 goto +0x1
   25: if w4 s<= 0x40 goto +0xb
   26: r5 = 0x0
   27: r1 <<= 0x20
   28: r1 s>>= 0x20
   29: if r5 s>= r1 goto +0x1
   30: if r5 s< 0x40 goto +0x3
   31: *(u64 *)(r6 + 0x0) = r2
   32: w0 = 0x1
   33: exit
   34: r2 += 0x5f5e100
   35: r5 += 0x1
   36: goto -0x8
   37: r5 = r4
   38: r5 <<= 0x20
   39: r5 s>>= 0x20
   40: r5 *= 0x2710
   41: r2 += r5
   42: w4 -= 0x1
   43: goto -0x14
   44: r4 = r3
   45: r4 <<= 0x20
   46: r4 s>>= 0x20
   47: r2 += r4
   48: w3 += 0x1
   49: goto -0x1d
   50: w0 = 0x0
   51: exit
        ; insn 1: MapFd total
        ; insn 9: MapFd limit
