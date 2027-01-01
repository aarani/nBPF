object Nbpf.Compiler.Fixtures.FailedReads

FailedReads.OverAnAssignedLocal:  ; 16 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x7
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w1 = *(u32 *)(r1 + 0x4)
    3: r3 = r2
    4: r3 += 0x3ec
    5: if r3 > r1 goto +0x3
    6: w1 = *(u32 *)(r2 + 0x3e8)
    7: *(u32 *)(r10 - 0x8) = w1
    8: goto +0x1
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: w1 = *(u32 *)(r10 - 0x8)
   11: if w1 != 0x0 goto +0x2
   12: w0 = 0x1
   13: exit
   14: w0 = 0x2
   15: exit

FailedReads.IntoANewLocal:  ; 18 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x3ec
    4: if r3 > r1 goto +0x4
    5: w1 = *(u32 *)(r2 + 0x3e8)
    6: *(u32 *)(r10 - 0x8) = w1
    7: w1 = 0x1
    8: goto +0x2
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: w1 = 0x0
   11: w2 = *(u32 *)(r10 - 0x8)
   12: if w2 != 0x0 goto +0x3
   13: if w1 != 0x0 goto +0x2
   14: w0 = 0x1
   15: exit
   16: w0 = 0x2
   17: exit

FailedReads.IntoAStruct:  ; 110 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: *(u16 *)(r10 - 0x4) = 0x0
    3: *(u8 *)(r10 - 0x2) = 0x0
    4: *(u8 *)(r10 - 0x10) = 0x1
    5: w2 = 0x2
    6: w3 = w2
    7: w3 >>= 0x8
    8: *(u8 *)(r10 - 0xf) = w2
    9: *(u8 *)(r10 - 0xe) = w3
   10: w2 = 0x3
   11: w3 = w2
   12: w3 >>= 0x10
   13: w4 = w2
   14: w4 >>= 0x8
   15: *(u8 *)(r10 - 0xd) = w2
   16: *(u8 *)(r10 - 0xc) = w4
   17: w2 = w3
   18: w2 >>= 0x8
   19: *(u8 *)(r10 - 0xb) = w3
   20: *(u8 *)(r10 - 0xa) = w2
   21: r2 = 0x4
   22: r3 = r2
   23: r3 >>= 0x20
   24: w4 = w2
   25: w4 >>= 0x10
   26: w6 = w2
   27: w6 >>= 0x8
   28: *(u8 *)(r10 - 0x9) = w2
   29: *(u8 *)(r10 - 0x8) = w6
   30: w2 = w4
   31: w2 >>= 0x8
   32: *(u8 *)(r10 - 0x7) = w4
   33: *(u8 *)(r10 - 0x6) = w2
   34: w2 = w3
   35: w2 >>= 0x10
   36: w4 = w3
   37: w4 >>= 0x8
   38: *(u8 *)(r10 - 0x5) = w3
   39: *(u8 *)(r10 - 0x4) = w4
   40: w3 = w2
   41: w3 >>= 0x8
   42: *(u8 *)(r10 - 0x3) = w2
   43: *(u8 *)(r10 - 0x2) = w3
   44: w2 = *(u32 *)(r1 + 0x0)
   45: w1 = *(u32 *)(r1 + 0x4)
   46: r3 = r2
   47: r3 += 0x3f7
   48: if r3 > r1 goto +0x38
   49: r1 = *(u64 *)(r2 + 0x3e8)
   50: *(u64 *)(r10 - 0x10) = r1
   51: w1 = *(u32 *)(r2 + 0x3f0)
   52: *(u32 *)(r10 - 0x8) = w1
   53: w1 = *(u16 *)(r2 + 0x3f4)
   54: *(u16 *)(r10 - 0x4) = w1
   55: w1 = *(u8 *)(r2 + 0x3f6)
   56: *(u8 *)(r10 - 0x2) = w1
   57: goto +0x2d
   58: w1 = *(u8 *)(r10 - 0x10)
   59: if w1 != 0x0 goto +0x29
   60: w1 = *(u8 *)(r10 - 0xf)
   61: w2 = *(u8 *)(r10 - 0xe)
   62: w2 <<= 0x8
   63: w1 |= w2
   64: if w1 != 0x0 goto +0x24
   65: w1 = *(u8 *)(r10 - 0xd)
   66: w2 = *(u8 *)(r10 - 0xc)
   67: w2 <<= 0x8
   68: w1 |= w2
   69: w2 = *(u8 *)(r10 - 0xb)
   70: w3 = *(u8 *)(r10 - 0xa)
   71: w3 <<= 0x8
   72: w2 |= w3
   73: w2 <<= 0x10
   74: w1 |= w2
   75: if w1 != 0x0 goto +0x19
   76: w1 = *(u8 *)(r10 - 0x9)
   77: w2 = *(u8 *)(r10 - 0x8)
   78: w2 <<= 0x8
   79: w1 |= w2
   80: w2 = *(u8 *)(r10 - 0x7)
   81: w3 = *(u8 *)(r10 - 0x6)
   82: w3 <<= 0x8
   83: w2 |= w3
   84: w2 <<= 0x10
   85: w1 |= w2
   86: w2 = *(u8 *)(r10 - 0x5)
   87: w3 = *(u8 *)(r10 - 0x4)
   88: w3 <<= 0x8
   89: w2 |= w3
   90: w3 = *(u8 *)(r10 - 0x3)
   91: w4 = *(u8 *)(r10 - 0x2)
   92: w4 <<= 0x8
   93: w3 |= w4
   94: w3 <<= 0x10
   95: w2 |= w3
   96: r2 <<= 0x20
   97: r1 |= r2
   98: if r1 != 0x0 goto +0x2
   99: w0 = 0x1
  100: exit
  101: w0 = 0x2
  102: exit
  103: w0 = 0x0
  104: exit
  105: *(u64 *)(r10 - 0x10) = 0x0
  106: *(u32 *)(r10 - 0x8) = 0x0
  107: *(u16 *)(r10 - 0x4) = 0x0
  108: *(u8 *)(r10 - 0x2) = 0x0
  109: goto -0x34

FailedReads.IntoAField:  ; 27 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: *(u32 *)(r10 - 0xc) = 0x2
    4: *(u32 *)(r10 - 0x8) = 0x3
    5: w2 = *(u32 *)(r1 + 0x0)
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r3 = r2
    8: r3 += 0x3ec
    9: if r3 > r1 goto +0xf
   10: w1 = *(u32 *)(r2 + 0x3e8)
   11: *(u32 *)(r10 - 0xc) = w1
   12: goto +0xa
   13: w1 = *(u32 *)(r10 - 0x10)
   14: if w1 != 0x1 goto +0x6
   15: w1 = *(u32 *)(r10 - 0xc)
   16: if w1 != 0x0 goto +0x4
   17: w1 = *(u32 *)(r10 - 0x8)
   18: if w1 != 0x3 goto +0x2
   19: w0 = 0x1
   20: exit
   21: w0 = 0x2
   22: exit
   23: w0 = 0x0
   24: exit
   25: *(u32 *)(r10 - 0xc) = 0x0
   26: goto -0xe

FailedReads.IntoAMapValue:  ; 37 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[kept] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x15
    9: *(u8 *)(r1 + 0x0) = 0x1
   10: r2 = 0x4
   11: *(u64 *)(r1 + 0x7) = r2
   12: w2 = *(u32 *)(r6 + 0x0)
   13: w3 = *(u32 *)(r6 + 0x4)
   14: r4 = r2
   15: r4 += 0x3f7
   16: if r4 > r3 goto +0xf
   17: r3 = *(u64 *)(r2 + 0x3e8)
   18: *(u64 *)(r1 + 0x0) = r3
   19: w3 = *(u32 *)(r2 + 0x3f0)
   20: *(u32 *)(r1 + 0x8) = w3
   21: w3 = *(u16 *)(r2 + 0x3f4)
   22: *(u16 *)(r1 + 0xc) = w3
   23: w2 = *(u8 *)(r2 + 0x3f6)
   24: *(u8 *)(r1 + 0xe) = w2
   25: goto +0x2
   26: w0 = 0x1
   27: exit
   28: w0 = 0x0
   29: exit
   30: w0 = 0x0
   31: exit
   32: *(u64 *)(r1 + 0x0) = 0x0
   33: *(u32 *)(r1 + 0x8) = 0x0
   34: *(u16 *)(r1 + 0xc) = 0x0
   35: *(u8 *)(r1 + 0xe) = 0x0
   36: goto -0xb
        ; insn 2: MapFd kept
