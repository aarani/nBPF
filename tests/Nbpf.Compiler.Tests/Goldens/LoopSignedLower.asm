object Nbpf.Compiler.Fixtures.LoopSignedLower

LoopSignedLower.Run:  ; 93 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x50
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x4d
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: w2 &= 0x7
   21: w3 = *(u8 *)(r10 - 0x8)
   22: w3 = w3
   23: w3 <<= 0x18
   24: w3 s>>= 0x18
   25: r4 = 0x0
   26: if w2 s> w3 goto +0x2
   27: r6 = r4
   28: goto +0x11
   29: w7 = 0xa
   30: if w7 s> w2 goto +0x2
   31: r6 = r4
   32: goto +0xd
   33: if w7 s> 0x0 goto +0x2
   34: r6 = r4
   35: goto +0xa
   36: w8 = w7
   37: r8 <<= 0x20
   38: r8 s>>= 0x20
   39: r9 = r4
   40: r9 += r8
   41: r8 = r7
   42: w8 -= 0x1
   43: r7 = r8
   44: r4 = r9
   45: goto -0x10
   46: if w3 s< w2 goto +0x2
   47: r4 = r6
   48: goto +0x11
   49: w7 = 0xa
   50: if w7 s> w2 goto +0x2
   51: r4 = r6
   52: goto +0xd
   53: if w7 s> 0x0 goto +0x2
   54: r4 = r6
   55: goto +0xa
   56: w8 = w7
   57: r8 <<= 0x20
   58: r8 s>>= 0x20
   59: r9 = r6
   60: r9 += r8
   61: r8 = r7
   62: w8 -= 0x1
   63: r7 = r8
   64: r6 = r9
   65: goto -0x10
   66: if w2 s>= w3 goto +0x2
   67: r3 = r4
   68: goto +0x11
   69: w6 = 0xa
   70: if w6 s>= w2 goto +0x2
   71: r3 = r4
   72: goto +0xd
   73: if w6 s>= 0x0 goto +0x2
   74: r3 = r4
   75: goto +0xa
   76: w7 = w6
   77: r7 <<= 0x20
   78: r7 s>>= 0x20
   79: r8 = r4
   80: r8 += r7
   81: r7 = r6
   82: w7 -= 0x1
   83: r6 = r7
   84: r4 = r8
   85: goto -0x10
   86: *(u64 *)(r1 + 0x0) = r3
   87: w0 = 0x1
   88: exit
   89: w0 = 0x0
   90: exit
   91: *(u8 *)(r10 - 0x8) = 0x0
   92: goto -0x4c
        ; insn 2: MapFd total
