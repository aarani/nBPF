object Nbpf.Compiler.Fixtures.TypedHelpers

TypedHelpers.Rewrite:  ; 35 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x1122334455667788 ll
    3: *(u64 *)(r10 - 0x8) = r1
    4: r1 = r6
    5: r2 = 0x10
    6: r3 = r10
    7: r3 += -0x8
    8: r4 = 0x8
    9: r5 = 0x0
   10: call 0x9
   11: *(u64 *)(r10 - 0x10) = 0x0
   12: r1 = r6
   13: r2 = 0x10
   14: r3 = r10
   15: r3 += -0x10
   16: r4 = 0x8
   17: r5 = 0x0
   18: call 0x44
   19: r2 = *(u64 *)(r10 - 0x10)
   20: r1 = 0x0
   21: call TypedHelpers.Store
   22: *(u32 *)(r10 - 0x18) = 0x0
   23: r1 = r6
   24: r2 = 0x1
   25: r3 = r10
   26: r3 += -0x18
   27: r4 = 0x0
   28: r5 = 0x0
   29: call 0xa3
   30: w2 = *(u32 *)(r10 - 0x18)
   31: r1 = 0x1
   32: call TypedHelpers.Store
   33: w0 = 0x0
   34: exit
        ; insn 21: Call TypedHelpers.Store
        ; insn 32: Call TypedHelpers.Store

TypedHelpers.OnOpen:  ; 57 slots, stack 136 bytes (0 spilled)
    0: r6 = r1
    1: call TypedHelpers.IsTheThread
    2: if w0 == 0x0 goto +0x34
    3: *(u64 *)(r10 - 0x40) = 0x0
    4: *(u64 *)(r10 - 0x38) = 0x0
    5: *(u64 *)(r10 - 0x30) = 0x0
    6: *(u64 *)(r10 - 0x28) = 0x0
    7: *(u64 *)(r10 - 0x20) = 0x0
    8: *(u64 *)(r10 - 0x18) = 0x0
    9: *(u64 *)(r10 - 0x10) = 0x0
   10: *(u64 *)(r10 - 0x8) = 0x0
   11: r3 = *(u64 *)(r6 + 0x18)
   12: r1 = r10
   13: r1 += -0x40
   14: r2 = 0x40
   15: call 0x72
   16: r7 = r0
   17: if r7 s<= 0x0 goto +0x25
   18: r1 = *(u64 *)(r10 - 0x40)
   19: r2 = 0x70626e2f706d742f ll
   21: if r1 != r2 goto +0x21
   22: *(u32 *)(r10 - 0x88) = 0x0
   23: r1 = map[paths] ll
   25: r2 = r10
   26: r2 += -0x88
   27: r3 = r10
   28: r3 += -0x40
   29: r4 = 0x0
   30: call 0x2
   31: r2 = r7
   32: r1 = 0x2
   33: call TypedHelpers.Store
   34: *(u64 *)(r10 - 0x80) = 0x0
   35: *(u64 *)(r10 - 0x78) = 0x0
   36: *(u64 *)(r10 - 0x70) = 0x0
   37: *(u64 *)(r10 - 0x68) = 0x0
   38: *(u64 *)(r10 - 0x60) = 0x0
   39: *(u64 *)(r10 - 0x58) = 0x0
   40: *(u64 *)(r10 - 0x50) = 0x0
   41: *(u64 *)(r10 - 0x48) = 0x0
   42: r1 = r6
   43: r2 = r10
   44: r2 += -0x80
   45: r3 = 0x40
   46: r4 = 0x100
   47: call 0x43
   48: w2 = 0x1
   49: if r0 s> 0x0 goto +0x1
   50: w2 = 0x0
   51: r2 <<= 0x20
   52: r2 s>>= 0x20
   53: r1 = 0x3
   54: call TypedHelpers.Store
   55: w0 = 0x0
   56: exit
        ; insn 1: Call TypedHelpers.IsTheThread
        ; insn 23: MapFd paths
        ; insn 33: Call TypedHelpers.Store
        ; insn 54: Call TypedHelpers.Store

TypedHelpers.OnTest:  ; 135 slots, stack 216 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x90) = 0x0
    2: *(u64 *)(r10 - 0x88) = 0x0
    3: *(u64 *)(r10 - 0xa8) = 0x0
    4: *(u64 *)(r10 - 0xa0) = 0x0
    5: *(u64 *)(r10 - 0x98) = 0x0
    6: *(u64 *)(r10 - 0xd8) = 0x0
    7: *(u64 *)(r10 - 0xd0) = 0x0
    8: *(u64 *)(r10 - 0xc8) = 0x0
    9: *(u64 *)(r10 - 0xc0) = 0x0
   10: *(u64 *)(r10 - 0xb8) = 0x0
   11: *(u64 *)(r10 - 0xb0) = 0x0
   12: call TypedHelpers.IsTheThread
   13: if w0 != 0x0 goto +0x2
   14: w0 = 0x0
   15: exit
   16: call 0x9e
   17: r0 += 0xaf4
   18: w7 = *(u32 *)(r0 + 0x0)
   19: call 0xe
   20: r0 >>= 0x20
   21: w2 = 0x1
   22: if w7 == w0 goto +0x1
   23: w2 = 0x0
   24: r2 <<= 0x20
   25: r2 s>>= 0x20
   26: r1 = 0x4
   27: call TypedHelpers.Store
   28: r1 = r6
   29: call 0xad
   30: w2 = 0x1
   31: if r0 > 0x0 goto +0x1
   32: w2 = 0x0
   33: r2 <<= 0x20
   34: r2 s>>= 0x20
   35: r1 = 0x5
   36: call TypedHelpers.Store
   37: *(u64 *)(r10 - 0x40) = 0x0
   38: *(u64 *)(r10 - 0x38) = 0x0
   39: *(u64 *)(r10 - 0x30) = 0x0
   40: *(u64 *)(r10 - 0x28) = 0x0
   41: *(u64 *)(r10 - 0x20) = 0x0
   42: *(u64 *)(r10 - 0x18) = 0x0
   43: *(u64 *)(r10 - 0x10) = 0x0
   44: *(u64 *)(r10 - 0x8) = 0x0
   45: call 0x9e
   46: r1 = 0x0
   47: *(u64 *)(r10 - 0x90) = r0
   48: *(u32 *)(r10 - 0x88) = w1
   49: *(u32 *)(r10 - 0x84) = 0x0
   50: r1 = r10
   51: r1 += -0x40
   52: r2 = 0x40
   53: r3 = r10
   54: r3 += -0x90
   55: r4 = 0x10
   56: r5 = 0x0
   57: call 0x95
   58: w2 = 0x1
   59: if r0 s> 0x40 goto +0x1
   60: w2 = 0x0
   61: r2 <<= 0x20
   62: r2 s>>= 0x20
   63: r1 = 0xa
   64: call TypedHelpers.Store
   65: r2 = *(u64 *)(r10 - 0x40)
   66: r1 = 0xb
   67: call TypedHelpers.Store
   68: *(u64 *)(r10 - 0x80) = 0x0
   69: *(u64 *)(r10 - 0x78) = 0x0
   70: *(u64 *)(r10 - 0x70) = 0x0
   71: *(u64 *)(r10 - 0x68) = 0x0
   72: *(u64 *)(r10 - 0x60) = 0x0
   73: *(u64 *)(r10 - 0x58) = 0x0
   74: *(u64 *)(r10 - 0x50) = 0x0
   75: *(u64 *)(r10 - 0x48) = 0x0
   76: r3 = global[__str0] ll
   78: *(u64 *)(r10 - 0xa8) = 0x28
   79: *(u64 *)(r10 - 0xa0) = 0x2
   80: *(u64 *)(r10 - 0x98) = 0x0
   81: r1 = r10
   82: r1 += -0x80
   83: r2 = 0x40
   84: r4 = r10
   85: r4 += -0xa8
   86: r5 = 0x18
   87: call 0xa5
   88: r2 = r0
   89: r1 = 0x6
   90: call TypedHelpers.Store
   91: r3 = global[__str1] ll
   93: *(u64 *)(r10 - 0xd8) = 0x1
   94: *(u64 *)(r10 - 0xd0) = 0x2
   95: *(u64 *)(r10 - 0xc8) = 0x3
   96: *(u64 *)(r10 - 0xc0) = 0x4
   97: *(u64 *)(r10 - 0xb8) = 0x5
   98: *(u64 *)(r10 - 0xb0) = 0x6
   99: r1 = r10
  100: r1 += -0x80
  101: r2 = 0x40
  102: r4 = r10
  103: r4 += -0xd8
  104: r5 = 0x30
  105: call 0xa5
  106: r2 = r0
  107: r1 = 0x7
  108: call TypedHelpers.Store
  109: r3 = global[__str2] ll
  111: r1 = r10
  112: r1 += -0x80
  113: r2 = 0x40
  114: r4 = 0x0
  115: r5 = 0x0
  116: call 0xa5
  117: r2 = r0
  118: r1 = 0x8
  119: call TypedHelpers.Store
  120: r1 = global[__str3] ll
  122: r2 = 0x17
  123: r3 = 0x1
  124: r4 = 0x2
  125: r5 = 0x3
  126: call 0x6
  127: w2 = 0x1
  128: if r0 s> 0x0 goto +0x1
  129: w2 = 0x0
  130: r2 <<= 0x20
  131: r2 s>>= 0x20
  132: r1 = 0x9
  133: call TypedHelpers.Store
  134: goto -0x79
        ; insn 12: Call TypedHelpers.IsTheThread
        ; insn 17: CoreFieldOffset task_struct.tgid
        ; insn 27: Call TypedHelpers.Store
        ; insn 36: Call TypedHelpers.Store
        ; insn 46: CoreTypeId task_struct
        ; insn 64: Call TypedHelpers.Store
        ; insn 67: Call TypedHelpers.Store
        ; insn 76: GlobalData __str0
        ; insn 90: Call TypedHelpers.Store
        ; insn 91: GlobalData __str1
        ; insn 108: Call TypedHelpers.Store
        ; insn 109: GlobalData __str2
        ; insn 119: Call TypedHelpers.Store
        ; insn 120: GlobalData __str3
        ; insn 133: Call TypedHelpers.Store

TypedHelpers.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen

TypedHelpers.IsTheThread:  ; 21 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
