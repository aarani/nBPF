object Nbpf.Compiler.Fixtures.LoopSignedLower

LoopSignedLower.Run:  ; 88 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x4d
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w3 = *(u8 *)(r2 + 0x0)
   17: w3 &= 0x7
   18: w2 = *(u8 *)(r2 + 0x0)
   19: w2 = w2
   20: w2 <<= 0x18
   21: w2 s>>= 0x18
   22: r4 = 0x0
   23: if w3 s> w2 goto +0x2
   24: r6 = r4
   25: goto +0x11
   26: w7 = 0xa
   27: if w7 s> w3 goto +0x2
   28: r6 = r4
   29: goto +0xd
   30: if w7 s> 0x0 goto +0x2
   31: r6 = r4
   32: goto +0xa
   33: w8 = w7
   34: r8 <<= 0x20
   35: r8 s>>= 0x20
   36: r9 = r4
   37: r9 += r8
   38: r8 = r7
   39: w8 -= 0x1
   40: r7 = r8
   41: r4 = r9
   42: goto -0x10
   43: if w2 s< w3 goto +0x2
   44: r4 = r6
   45: goto +0x11
   46: w7 = 0xa
   47: if w7 s> w3 goto +0x2
   48: r4 = r6
   49: goto +0xd
   50: if w7 s> 0x0 goto +0x2
   51: r4 = r6
   52: goto +0xa
   53: w8 = w7
   54: r8 <<= 0x20
   55: r8 s>>= 0x20
   56: r9 = r6
   57: r9 += r8
   58: r8 = r7
   59: w8 -= 0x1
   60: r7 = r8
   61: r6 = r9
   62: goto -0x10
   63: if w3 s>= w2 goto +0x2
   64: r2 = r4
   65: goto +0x11
   66: w6 = 0xa
   67: if w6 s>= w3 goto +0x2
   68: r2 = r4
   69: goto +0xd
   70: if w6 s>= 0x0 goto +0x2
   71: r2 = r4
   72: goto +0xa
   73: w7 = w6
   74: r7 <<= 0x20
   75: r7 s>>= 0x20
   76: r8 = r4
   77: r8 += r7
   78: r7 = r6
   79: w7 -= 0x1
   80: r6 = r7
   81: r4 = r8
   82: goto -0x10
   83: *(u64 *)(r1 + 0x0) = r2
   84: w0 = 0x1
   85: exit
   86: w0 = 0x0
   87: exit
        ; insn 2: MapFd total
