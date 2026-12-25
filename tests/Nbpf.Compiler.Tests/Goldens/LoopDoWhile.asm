object Nbpf.Compiler.Fixtures.LoopDoWhile

LoopDoWhile.Run:  ; 96 slots, stack 40 bytes (32 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: *(u64 *)(r10 - 0x10) = r0
    7: r0 = *(u64 *)(r10 - 0x10)
    8: if r0 == 0x0 goto +0x55
    9: r2 = 0x0
   10: w3 = 0x0
   11: r0 = r3
   12: *(u64 *)(r10 - 0x18) = r0
   13: w4 = 0x0
   14: r0 = r4
   15: *(u64 *)(r10 - 0x20) = r0
   16: r0 = r2
   17: *(u64 *)(r10 - 0x28) = r0
   18: w7 = 0x10
   19: r0 = *(u64 *)(r10 - 0x18)
   20: w7 -= w0
   21: r0 = *(u64 *)(r10 - 0x20)
   22: if w0 >= w7 goto +0x2
   23: r0 = *(u64 *)(r10 - 0x20)
   24: if w0 < 0x10 goto +0x38
   25: r0 = *(u64 *)(r10 - 0x18)
   26: r7 = r0
   27: w7 += 0x1
   28: if w7 >= 0x8 goto +0x5
   29: r0 = r7
   30: *(u64 *)(r10 - 0x18) = r0
   31: r0 = *(u64 *)(r10 - 0x28)
   32: r2 = r0
   33: goto -0x15
   34: w2 = 0xa
   35: r0 = *(u64 *)(r10 - 0x28)
   36: r7 = r0
   37: w8 = 0x0
   38: r9 = r7
   39: if w8 >= w2 goto +0x1
   40: if w8 < 0xa goto +0x20
   41: r1 = r2
   42: w1 -= 0x1
   43: if w1 <= 0x1 goto +0x3
   44: r2 = r1
   45: r7 = r9
   46: goto -0xa
   47: w1 = 0x0
   48: r7 = r9
   49: w3 = 0x8
   50: r4 = r7
   51: if w3 s<= w1 goto +0x1
   52: if w3 s> 0x0 goto +0xa
   53: r6 = r1
   54: w6 += 0x1
   55: if w6 s>= 0x4 goto +0x3
   56: r1 = r6
   57: r7 = r4
   58: goto -0xa
   59: r0 = *(u64 *)(r10 - 0x10)
   60: *(u64 *)(r0 + 0x0) = r4
   61: w0 = 0x1
   62: exit
   63: w6 = w3
   64: r6 <<= 0x20
   65: r6 s>>= 0x20
   66: r7 = r4
   67: r7 += r6
   68: r6 = r3
   69: w6 -= 0x1
   70: r3 = r6
   71: r4 = r7
   72: goto -0x16
   73: w1 = w8
   74: r3 = r9
   75: r3 += r1
   76: r1 = r8
   77: w1 += 0x1
   78: r8 = r1
   79: r9 = r3
   80: goto -0x2a
   81: r0 = *(u64 *)(r10 - 0x20)
   82: w1 = w0
   83: r0 = *(u64 *)(r10 - 0x28)
   84: r2 = r0
   85: r2 += r1
   86: r0 = *(u64 *)(r10 - 0x20)
   87: r1 = r0
   88: w1 += 0x1
   89: r0 = r1
   90: *(u64 *)(r10 - 0x20) = r0
   91: r0 = r2
   92: *(u64 *)(r10 - 0x28) = r0
   93: goto -0x4c
   94: w0 = 0x0
   95: exit
        ; insn 1: MapFd total
