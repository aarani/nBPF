object Nbpf.Compiler.Fixtures.SelftestSkLookup

SelftestSkLookup.Success:  ; 102 slots, stack 8 bytes (8 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x50)
    2: w8 = *(u32 *)(r6 + 0x4c)
    3: r1 = r8
    4: r1 += 0xe
    5: if r1 > r7 goto +0x5e
    6: w1 = *(u16 *)(r8 + 0xc)
    7: if w1 != 0x8 goto +0x2e
    8: r2 = r8
    9: r2 += 0xe
   10: r1 = r2
   11: r1 += 0x14
   12: if r1 > r7 goto +0x57
   13: r1 = r8
   14: r1 += 0xe
   15: w3 = *(u8 *)(r8 + 0xe)
   16: w3 &= 0xf
   17: w3 *= 0x4
   18: r3 <<= 0x20
   19: r3 s>>= 0x20
   20: r1 += r3
   21: if r1 > r7 goto +0x4e
   22: w1 = *(u8 *)(r8 + 0x17)
   23: if w1 != 0x6 goto +0x4c
   24: r2 += 0xc
   25: r1 = r2
   26: r1 += 0x24
   27: if r1 > r7 goto +0x48
   28: r1 = r6
   29: r3 = 0xc
   30: r4 = -0x1
   31: r5 = 0x0
   32: call 0x54
   33: *(u64 *)(r10 - 0x8) = r0
   34: w1 = 0x1
   35: if r0 == 0x0 goto +0x1
   36: w1 = 0x0
   37: w9 = 0x1
   38: if w1 == 0x0 goto +0x1
   39: w9 = 0x0
   40: r1 = global[__str0] ll
   42: w3 = 0x1
   43: if w9 > 0x0 goto +0x1
   44: w3 = 0x0
   45: r3 <<= 0x20
   46: r3 s>>= 0x20
   47: r2 = 0x7
   48: call 0x6
   49: if w9 == 0x0 goto +0x2
   50: r1 = *(u64 *)(r10 - 0x8)
   51: call 0x56
   52: if w9 != 0x0 goto +0x2d
   53: goto +0x2a
   54: w1 = *(u16 *)(r8 + 0xc)
   55: if w1 != 0xdd86 goto +0x2c
   56: r2 = r8
   57: r2 += 0xe
   58: r1 = r2
   59: r1 += 0x28
   60: if r1 > r7 goto +0x27
   61: r1 = r8
   62: r1 += 0xe
   63: r1 += 0x28
   64: if r1 > r7 goto +0x23
   65: w1 = *(u8 *)(r8 + 0x14)
   66: if w1 != 0x6 goto +0x21
   67: r2 += 0x8
   68: r1 = r2
   69: r1 += 0x24
   70: if r1 > r7 goto +0x1d
   71: r1 = r6
   72: r3 = 0x24
   73: r4 = -0x1
   74: r5 = 0x0
   75: call 0x54
   76: r6 = r0
   77: w1 = 0x1
   78: if r6 == 0x0 goto +0x1
   79: w1 = 0x0
   80: w7 = 0x1
   81: if w1 == 0x0 goto +0x1
   82: w7 = 0x0
   83: r1 = global[__str0] ll
   85: w3 = 0x1
   86: if w7 > 0x0 goto +0x1
   87: w3 = 0x0
   88: r3 <<= 0x20
   89: r3 s>>= 0x20
   90: r2 = 0x7
   91: call 0x6
   92: if w7 == 0x0 goto +0x2
   93: r1 = r6
   94: call 0x56
   95: if w7 != 0x0 goto +0x2
   96: w0 = -0x1
   97: exit
   98: w0 = 0x0
   99: exit
  100: w0 = 0x2
  101: exit
        ; insn 40: GlobalData __str0
        ; insn 83: GlobalData __str0

SelftestSkLookup.Simple:  ; 13 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r2 = r10
    3: r2 += -0x10
    4: r3 = 0xc
    5: r4 = -0x1
    6: r5 = 0x0
    7: call 0x54
    8: if r0 == 0x0 goto +0x2
    9: r1 = r0
   10: call 0x56
   11: w0 = 0x0
   12: exit
