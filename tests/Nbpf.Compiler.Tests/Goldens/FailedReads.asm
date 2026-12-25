object Nbpf.Compiler.Fixtures.FailedReads

FailedReads.OverAnAssignedLocal:  ; 17 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x7
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w1 = *(u32 *)(r1 + 0x4)
    3: r2 += 0x3e8
    4: r3 = r2
    5: r3 += 0x4
    6: if r3 > r1 goto +0x3
    7: w1 = *(u32 *)(r2 + 0x0)
    8: *(u32 *)(r10 - 0x8) = w1
    9: goto +0x1
   10: *(u32 *)(r10 - 0x8) = 0x0
   11: w1 = *(u32 *)(r10 - 0x8)
   12: if w1 != 0x0 goto +0x2
   13: w0 = 0x1
   14: exit
   15: w0 = 0x2
   16: exit

FailedReads.IntoANewLocal:  ; 19 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 += 0x3e8
    3: r3 = r2
    4: r3 += 0x4
    5: if r3 > r1 goto +0x4
    6: w1 = *(u32 *)(r2 + 0x0)
    7: *(u32 *)(r10 - 0x8) = w1
    8: w1 = 0x1
    9: goto +0x2
   10: *(u32 *)(r10 - 0x8) = 0x0
   11: w1 = 0x0
   12: w2 = *(u32 *)(r10 - 0x8)
   13: if w2 != 0x0 goto +0x3
   14: if w1 != 0x0 goto +0x2
   15: w0 = 0x1
   16: exit
   17: w0 = 0x2
   18: exit

FailedReads.IntoAStruct:  ; 111 slots, stack 16 bytes (0 spilled)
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
   46: r2 += 0x3e8
   47: r3 = r2
   48: r3 += 0xf
   49: if r3 > r1 goto +0x38
   50: r1 = *(u64 *)(r2 + 0x0)
   51: *(u64 *)(r10 - 0x10) = r1
   52: w1 = *(u32 *)(r2 + 0x8)
   53: *(u32 *)(r10 - 0x8) = w1
   54: w1 = *(u16 *)(r2 + 0xc)
   55: *(u16 *)(r10 - 0x4) = w1
   56: w1 = *(u8 *)(r2 + 0xe)
   57: *(u8 *)(r10 - 0x2) = w1
   58: goto +0x2d
   59: w1 = *(u8 *)(r10 - 0x10)
   60: if w1 != 0x0 goto +0x29
   61: w1 = *(u8 *)(r10 - 0xf)
   62: w2 = *(u8 *)(r10 - 0xe)
   63: w2 <<= 0x8
   64: w1 |= w2
   65: if w1 != 0x0 goto +0x24
   66: w1 = *(u8 *)(r10 - 0xd)
   67: w2 = *(u8 *)(r10 - 0xc)
   68: w2 <<= 0x8
   69: w1 |= w2
   70: w2 = *(u8 *)(r10 - 0xb)
   71: w3 = *(u8 *)(r10 - 0xa)
   72: w3 <<= 0x8
   73: w2 |= w3
   74: w2 <<= 0x10
   75: w1 |= w2
   76: if w1 != 0x0 goto +0x19
   77: w1 = *(u8 *)(r10 - 0x9)
   78: w2 = *(u8 *)(r10 - 0x8)
   79: w2 <<= 0x8
   80: w1 |= w2
   81: w2 = *(u8 *)(r10 - 0x7)
   82: w3 = *(u8 *)(r10 - 0x6)
   83: w3 <<= 0x8
   84: w2 |= w3
   85: w2 <<= 0x10
   86: w1 |= w2
   87: w2 = *(u8 *)(r10 - 0x5)
   88: w3 = *(u8 *)(r10 - 0x4)
   89: w3 <<= 0x8
   90: w2 |= w3
   91: w3 = *(u8 *)(r10 - 0x3)
   92: w4 = *(u8 *)(r10 - 0x2)
   93: w4 <<= 0x8
   94: w3 |= w4
   95: w3 <<= 0x10
   96: w2 |= w3
   97: r2 <<= 0x20
   98: r1 |= r2
   99: if r1 != 0x0 goto +0x2
  100: w0 = 0x1
  101: exit
  102: w0 = 0x2
  103: exit
  104: w0 = 0x0
  105: exit
  106: *(u64 *)(r10 - 0x10) = 0x0
  107: *(u32 *)(r10 - 0x8) = 0x0
  108: *(u16 *)(r10 - 0x4) = 0x0
  109: *(u8 *)(r10 - 0x2) = 0x0
  110: goto -0x34

FailedReads.IntoAField:  ; 28 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: *(u32 *)(r10 - 0xc) = 0x2
    4: *(u32 *)(r10 - 0x8) = 0x3
    5: w2 = *(u32 *)(r1 + 0x0)
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r2 += 0x3e8
    8: r3 = r2
    9: r3 += 0x4
   10: if r3 > r1 goto +0xf
   11: w1 = *(u32 *)(r2 + 0x0)
   12: *(u32 *)(r10 - 0xc) = w1
   13: goto +0xa
   14: w1 = *(u32 *)(r10 - 0x10)
   15: if w1 != 0x1 goto +0x6
   16: w1 = *(u32 *)(r10 - 0xc)
   17: if w1 != 0x0 goto +0x4
   18: w1 = *(u32 *)(r10 - 0x8)
   19: if w1 != 0x3 goto +0x2
   20: w0 = 0x1
   21: exit
   22: w0 = 0x2
   23: exit
   24: w0 = 0x0
   25: exit
   26: *(u32 *)(r10 - 0xc) = 0x0
   27: goto -0xe

FailedReads.IntoAMapValue:  ; 38 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[kept] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x16
    9: *(u8 *)(r1 + 0x0) = 0x1
   10: r2 = 0x4
   11: *(u64 *)(r1 + 0x7) = r2
   12: w2 = *(u32 *)(r6 + 0x0)
   13: w3 = *(u32 *)(r6 + 0x4)
   14: r2 += 0x3e8
   15: r4 = r2
   16: r4 += 0xf
   17: if r4 > r3 goto +0xf
   18: r3 = *(u64 *)(r2 + 0x0)
   19: *(u64 *)(r1 + 0x0) = r3
   20: w3 = *(u32 *)(r2 + 0x8)
   21: *(u32 *)(r1 + 0x8) = w3
   22: w3 = *(u16 *)(r2 + 0xc)
   23: *(u16 *)(r1 + 0xc) = w3
   24: w2 = *(u8 *)(r2 + 0xe)
   25: *(u8 *)(r1 + 0xe) = w2
   26: goto +0x2
   27: w0 = 0x1
   28: exit
   29: w0 = 0x0
   30: exit
   31: w0 = 0x0
   32: exit
   33: *(u64 *)(r1 + 0x0) = 0x0
   34: *(u32 *)(r1 + 0x8) = 0x0
   35: *(u16 *)(r1 + 0xc) = 0x0
   36: *(u8 *)(r1 + 0xe) = 0x0
   37: goto -0xb
        ; insn 2: MapFd kept
