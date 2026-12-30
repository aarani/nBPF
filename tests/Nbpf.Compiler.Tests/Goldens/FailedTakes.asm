object Nbpf.Compiler.Fixtures.FailedTakes

FailedTakes.OverAnAssignedLocal:  ; 15 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x7
    1: r1 = map[queue] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x58
    6: r1 = r0
    7: if r1 == 0x0 goto +0x1
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r10 - 0x8)
   10: if w1 != 0x0 goto +0x2
   11: w0 = 0x1
   12: exit
   13: w0 = 0x2
   14: exit
        ; insn 1: MapFd queue

FailedTakes.IntoAStruct:  ; 134 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: *(u16 *)(r10 - 0x4) = 0x0
    3: *(u8 *)(r10 - 0x2) = 0x0
    4: *(u8 *)(r10 - 0x10) = 0x1
    5: w1 = 0x2
    6: w2 = w1
    7: w2 >>= 0x8
    8: *(u8 *)(r10 - 0xf) = w1
    9: *(u8 *)(r10 - 0xe) = w2
   10: w1 = 0x3
   11: w2 = w1
   12: w2 >>= 0x10
   13: w3 = w1
   14: w3 >>= 0x8
   15: *(u8 *)(r10 - 0xd) = w1
   16: *(u8 *)(r10 - 0xc) = w3
   17: w1 = w2
   18: w1 >>= 0x8
   19: *(u8 *)(r10 - 0xb) = w2
   20: *(u8 *)(r10 - 0xa) = w1
   21: r1 = 0x4
   22: r2 = r1
   23: r2 >>= 0x20
   24: w3 = w1
   25: w3 >>= 0x10
   26: w4 = w1
   27: w4 >>= 0x8
   28: *(u8 *)(r10 - 0x9) = w1
   29: *(u8 *)(r10 - 0x8) = w4
   30: w1 = w3
   31: w1 >>= 0x8
   32: *(u8 *)(r10 - 0x7) = w3
   33: *(u8 *)(r10 - 0x6) = w1
   34: w1 = w2
   35: w1 >>= 0x10
   36: w3 = w2
   37: w3 >>= 0x8
   38: *(u8 *)(r10 - 0x5) = w2
   39: *(u8 *)(r10 - 0x4) = w3
   40: w2 = w1
   41: w2 >>= 0x8
   42: *(u8 *)(r10 - 0x3) = w1
   43: *(u8 *)(r10 - 0x2) = w2
   44: r1 = map[stack] ll
   46: r2 = r10
   47: r2 += -0x10
   48: call 0x59
   49: r1 = r0
   50: w2 = 0x1
   51: if r1 == 0x0 goto +0x1
   52: w2 = 0x0
   53: if w2 != 0x0 goto +0x4
   54: *(u64 *)(r10 - 0x10) = 0x0
   55: *(u32 *)(r10 - 0x8) = 0x0
   56: *(u16 *)(r10 - 0x4) = 0x0
   57: *(u8 *)(r10 - 0x2) = 0x0
   58: if w2 != 0x0 goto +0x2d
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
  104: w1 = *(u8 *)(r10 - 0x10)
  105: if w1 != 0x1 goto +0x1a
  106: w1 = *(u8 *)(r10 - 0x9)
  107: w2 = *(u8 *)(r10 - 0x8)
  108: w2 <<= 0x8
  109: w1 |= w2
  110: w2 = *(u8 *)(r10 - 0x7)
  111: w3 = *(u8 *)(r10 - 0x6)
  112: w3 <<= 0x8
  113: w2 |= w3
  114: w2 <<= 0x10
  115: w1 |= w2
  116: w2 = *(u8 *)(r10 - 0x5)
  117: w3 = *(u8 *)(r10 - 0x4)
  118: w3 <<= 0x8
  119: w2 |= w3
  120: w3 = *(u8 *)(r10 - 0x3)
  121: w4 = *(u8 *)(r10 - 0x2)
  122: w4 <<= 0x8
  123: w3 |= w4
  124: w3 <<= 0x10
  125: w2 |= w3
  126: r2 <<= 0x20
  127: r1 |= r2
  128: r2 = 0x4
  129: if r1 != r2 goto +0x2
  130: w0 = 0x2
  131: exit
  132: w0 = 0x0
  133: exit
        ; insn 44: MapFd stack

FailedTakes.IntoAField:  ; 23 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: *(u32 *)(r10 - 0xc) = 0x7
    4: *(u32 *)(r10 - 0x8) = 0x3
    5: r1 = map[queue] ll
    7: r2 = r10
    8: r2 += -0xc
    9: call 0x59
   10: r1 = r0
   11: if r1 == 0x0 goto +0x1
   12: *(u32 *)(r10 - 0xc) = 0x0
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
        ; insn 5: MapFd queue

FailedTakes.IntoAMapValue:  ; 24 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[kept] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0xe
    8: *(u32 *)(r6 + 0x0) = 0x7
    9: r2 = r6
   10: r1 = map[queue] ll
   12: call 0x58
   13: r1 = r0
   14: if r1 == 0x0 goto +0x1
   15: *(u32 *)(r6 + 0x0) = 0x0
   16: w1 = *(u32 *)(r6 + 0x0)
   17: if w1 != 0x0 goto +0x2
   18: w0 = 0x1
   19: exit
   20: w0 = 0x2
   21: exit
   22: w0 = 0x0
   23: exit
        ; insn 1: MapFd kept
        ; insn 10: MapFd queue

FailedTakes.AcrossAPop:  ; 23 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[kept] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r6 = r0
    8: r1 = map[queue] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x58
   13: r1 = r0
   14: if r1 == 0x0 goto +0x1
   15: *(u32 *)(r10 - 0x8) = 0x0
   16: if r6 == 0x0 goto +0x4
   17: w1 = *(u32 *)(r10 - 0x8)
   18: *(u32 *)(r6 + 0x0) = w1
   19: w0 = 0x1
   20: exit
   21: w0 = 0x0
   22: exit
        ; insn 2: MapFd kept
        ; insn 8: MapFd queue

FailedTakes.Drain:  ; 31 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w1 = 0x0
    2: w2 = 0x0
    3: r6 = r2
    4: r7 = r1
    5: if w6 s>= 0x10 goto +0xc
    6: r1 = map[queue] ll
    8: r2 = r10
    9: r2 += -0x8
   10: call 0x58
   11: r1 = r0
   12: w2 = 0x1
   13: if r1 == 0x0 goto +0x1
   14: w2 = 0x0
   15: if w2 != 0x0 goto +0x1
   16: *(u32 *)(r10 - 0x8) = 0x0
   17: if w2 != 0x0 goto +0x5
   18: if w7 != 0x0 goto +0x2
   19: w0 = 0x1
   20: exit
   21: w0 = 0x2
   22: exit
   23: w1 = *(u32 *)(r10 - 0x8)
   24: r2 = r7
   25: w2 += w1
   26: r1 = r6
   27: w1 += 0x1
   28: r6 = r1
   29: r7 = r2
   30: goto -0x1a
        ; insn 6: MapFd queue
