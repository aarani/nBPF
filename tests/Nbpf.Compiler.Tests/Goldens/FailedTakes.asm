object Nbpf.Compiler.Fixtures.FailedTakes

FailedTakes.OverAnAssignedLocal:  ; 14 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x7
    1: r1 = map[queue] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x58
    6: if r0 == 0x0 goto +0x1
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: w1 = *(u32 *)(r10 - 0x8)
    9: if w1 != 0x0 goto +0x2
   10: w0 = 0x1
   11: exit
   12: w0 = 0x2
   13: exit
        ; insn 1: MapFd queue

FailedTakes.IntoAStruct:  ; 130 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: *(u16 *)(r10 - 0x4) = 0x0
    3: *(u8 *)(r10 - 0x2) = 0x0
    4: *(u8 *)(r10 - 0x10) = 0x1
    5: w1 = 0x2
    6: r2 = r1
    7: w2 >>= 0x8
    8: *(u8 *)(r10 - 0xf) = w1
    9: *(u8 *)(r10 - 0xe) = w2
   10: w1 = 0x3
   11: r2 = r1
   12: w2 >>= 0x10
   13: r3 = r1
   14: w3 >>= 0x8
   15: *(u8 *)(r10 - 0xd) = w1
   16: *(u8 *)(r10 - 0xc) = w3
   17: r1 = r2
   18: w1 >>= 0x8
   19: *(u8 *)(r10 - 0xb) = w2
   20: *(u8 *)(r10 - 0xa) = w1
   21: r1 = 0x4
   22: r2 = r1
   23: r2 >>= 0x20
   24: r3 = r1
   25: w3 >>= 0x10
   26: r4 = r1
   27: w4 >>= 0x8
   28: *(u8 *)(r10 - 0x9) = w1
   29: *(u8 *)(r10 - 0x8) = w4
   30: r1 = r3
   31: w1 >>= 0x8
   32: *(u8 *)(r10 - 0x7) = w3
   33: *(u8 *)(r10 - 0x6) = w1
   34: r1 = r2
   35: w1 >>= 0x10
   36: r3 = r2
   37: w3 >>= 0x8
   38: *(u8 *)(r10 - 0x5) = w2
   39: *(u8 *)(r10 - 0x4) = w3
   40: r2 = r1
   41: w2 >>= 0x8
   42: *(u8 *)(r10 - 0x3) = w1
   43: *(u8 *)(r10 - 0x2) = w2
   44: r1 = map[stack] ll
   46: r2 = r10
   47: r2 += -0x10
   48: call 0x59
   49: w1 = 0x1
   50: if r0 == 0x0 goto +0x1
   51: w1 = 0x0
   52: if w1 != 0x0 goto +0x4
   53: *(u64 *)(r10 - 0x10) = 0x0
   54: *(u32 *)(r10 - 0x8) = 0x0
   55: *(u16 *)(r10 - 0x4) = 0x0
   56: *(u8 *)(r10 - 0x2) = 0x0
   57: if w1 != 0x0 goto +0x2b
   58: w1 = *(u8 *)(r10 - 0x10)
   59: if w1 != 0x0 goto +0x42
   60: w1 = *(u8 *)(r10 - 0xf)
   61: w2 = *(u8 *)(r10 - 0xe)
   62: w2 <<= 0x8
   63: w1 |= w2
   64: if w1 != 0x0 goto +0x3d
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
   75: if w1 != 0x0 goto +0x32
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
   98: if r1 != 0x0 goto +0x1b
   99: w0 = 0x1
  100: exit
  101: w1 = *(u8 *)(r10 - 0x10)
  102: if w1 != 0x1 goto +0x19
  103: w1 = *(u8 *)(r10 - 0x9)
  104: w2 = *(u8 *)(r10 - 0x8)
  105: w2 <<= 0x8
  106: w1 |= w2
  107: w2 = *(u8 *)(r10 - 0x7)
  108: w3 = *(u8 *)(r10 - 0x6)
  109: w3 <<= 0x8
  110: w2 |= w3
  111: w2 <<= 0x10
  112: w1 |= w2
  113: w2 = *(u8 *)(r10 - 0x5)
  114: w3 = *(u8 *)(r10 - 0x4)
  115: w3 <<= 0x8
  116: w2 |= w3
  117: w3 = *(u8 *)(r10 - 0x3)
  118: w4 = *(u8 *)(r10 - 0x2)
  119: w4 <<= 0x8
  120: w3 |= w4
  121: w3 <<= 0x10
  122: w2 |= w3
  123: r2 <<= 0x20
  124: r1 |= r2
  125: if r1 != 0x4 goto +0x2
  126: w0 = 0x2
  127: exit
  128: w0 = 0x0
  129: exit
        ; insn 44: MapFd stack

FailedTakes.IntoAField:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: *(u32 *)(r10 - 0xc) = 0x7
    4: *(u32 *)(r10 - 0x8) = 0x3
    5: r1 = map[queue] ll
    7: r2 = r10
    8: r2 += -0xc
    9: call 0x59
   10: if r0 == 0x0 goto +0x1
   11: *(u32 *)(r10 - 0xc) = 0x0
   12: w1 = *(u32 *)(r10 - 0x10)
   13: if w1 != 0x1 goto +0x6
   14: w1 = *(u32 *)(r10 - 0xc)
   15: if w1 != 0x0 goto +0x4
   16: w1 = *(u32 *)(r10 - 0x8)
   17: if w1 != 0x3 goto +0x2
   18: w0 = 0x1
   19: exit
   20: w0 = 0x2
   21: exit
        ; insn 5: MapFd queue

FailedTakes.IntoAMapValue:  ; 23 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[kept] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0xd
    8: *(u32 *)(r6 + 0x0) = 0x7
    9: r2 = r6
   10: r1 = map[queue] ll
   12: call 0x58
   13: if r0 == 0x0 goto +0x1
   14: *(u32 *)(r6 + 0x0) = 0x0
   15: w1 = *(u32 *)(r6 + 0x0)
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x1
   18: exit
   19: w0 = 0x2
   20: exit
   21: w0 = 0x0
   22: exit
        ; insn 1: MapFd kept
        ; insn 10: MapFd queue

FailedTakes.AcrossAPop:  ; 22 slots, stack 16 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0x1
   14: *(u32 *)(r10 - 0x8) = 0x0
   15: if r6 == 0x0 goto +0x4
   16: w1 = *(u32 *)(r10 - 0x8)
   17: *(u32 *)(r6 + 0x0) = w1
   18: w0 = 0x1
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 2: MapFd kept
        ; insn 8: MapFd queue

FailedTakes.Drain:  ; 24 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w6 = 0x0
    2: w7 = 0x0
    3: if w7 s>= 0x10 goto +0xb
    4: r1 = map[queue] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x58
    9: w1 = 0x1
   10: if r0 == 0x0 goto +0x1
   11: w1 = 0x0
   12: if w1 != 0x0 goto +0x1
   13: *(u32 *)(r10 - 0x8) = 0x0
   14: if w1 != 0x0 goto +0x5
   15: if w6 != 0x0 goto +0x2
   16: w0 = 0x1
   17: exit
   18: w0 = 0x2
   19: exit
   20: w1 = *(u32 *)(r10 - 0x8)
   21: w6 += w1
   22: w7 += 0x1
   23: goto -0x15
        ; insn 4: MapFd queue
