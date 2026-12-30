object Nbpf.Compiler.Fixtures.LoopSignedLimit

LoopSignedLimit.Run:  ; 87 slots, stack 32 bytes (24 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: *(u64 *)(r10 - 0x10) = r0
    7: r0 = *(u64 *)(r10 - 0x10)
    8: if r0 == 0x0 goto +0x4c
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: r1 = map[limit] ll
   12: r2 = r10
   13: r2 += -0x8
   14: call 0x1
   15: r1 = r0
   16: if r1 == 0x0 goto +0x42
   17: w0 = *(u32 *)(r1 + 0x0)
   18: *(u64 *)(r10 - 0x18) = r0
   19: r0 = *(u64 *)(r10 - 0x18)
   20: if w0 s<= 0x40 goto +0x2
   21: w0 = 0x2
   22: exit
   23: r2 = 0x0
   24: w3 = 0x0
   25: r0 = r3
   26: *(u64 *)(r10 - 0x20) = r0
   27: r0 = *(u64 *)(r10 - 0x20)
   28: r5 = *(u64 *)(r10 - 0x18)
   29: if w0 s>= w5 goto +0x2
   30: r0 = *(u64 *)(r10 - 0x20)
   31: if w0 s< 0x40 goto +0x26
   32: r0 = *(u64 *)(r10 - 0x18)
   33: r4 = r0
   34: r7 = r2
   35: if w4 s<= 0x0 goto +0x1
   36: if w4 s<= 0x40 goto +0x15
   37: r8 = 0x0
   38: r9 = r7
   39: r0 = *(u64 *)(r10 - 0x18)
   40: w6 = w0
   41: r6 <<= 0x20
   42: r6 s>>= 0x20
   43: if r8 s>= r6 goto +0x1
   44: if r8 s< 0x40 goto +0x4
   45: r0 = *(u64 *)(r10 - 0x10)
   46: *(u64 *)(r0 + 0x0) = r9
   47: w0 = 0x1
   48: exit
   49: r6 = 0x5f5e100
   50: r1 = r9
   51: r1 += r6
   52: r6 = 0x1
   53: r3 = r8
   54: r3 += r6
   55: r8 = r3
   56: r9 = r1
   57: goto -0x13
   58: w1 = w4
   59: r1 <<= 0x20
   60: r1 s>>= 0x20
   61: r3 = 0x2710
   62: r1 *= r3
   63: r3 = r7
   64: r3 += r1
   65: r1 = r4
   66: w1 -= 0x1
   67: r4 = r1
   68: r7 = r3
   69: goto -0x23
   70: r0 = *(u64 *)(r10 - 0x20)
   71: w1 = w0
   72: r1 <<= 0x20
   73: r1 s>>= 0x20
   74: r3 = r2
   75: r3 += r1
   76: r0 = *(u64 *)(r10 - 0x20)
   77: r1 = r0
   78: w1 += 0x1
   79: r0 = r1
   80: *(u64 *)(r10 - 0x20) = r0
   81: r2 = r3
   82: goto -0x38
   83: w0 = 0x0
   84: exit
   85: w0 = 0x0
   86: exit
        ; insn 1: MapFd total
        ; insn 10: MapFd limit
