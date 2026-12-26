object Nbpf.Compiler.Fixtures.TypedHelpers

TypedHelpers.Rewrite:  ; 41 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x1122334455667788 ll
    3: *(u64 *)(r10 - 0x8) = r1
    4: r1 = 0x0
    5: r5 = r1
    6: r1 = r6
    7: r2 = 0x10
    8: r3 = r10
    9: r3 += -0x8
   10: r4 = 0x8
   11: call 0x9
   12: r1 = 0x0
   13: *(u64 *)(r10 - 0x10) = r1
   14: r1 = r6
   15: r2 = 0x10
   16: r3 = r10
   17: r3 += -0x10
   18: r4 = 0x8
   19: r5 = 0x0
   20: call 0x44
   21: r1 = *(u64 *)(r10 - 0x10)
   22: r2 = r1
   23: r1 = 0x0
   24: call TypedHelpers.Store
   25: *(u32 *)(r10 - 0x18) = 0x0
   26: r1 = 0x0
   27: r5 = r1
   28: r1 = r6
   29: r2 = 0x1
   30: r3 = r10
   31: r3 += -0x18
   32: r4 = 0x0
   33: call 0xa3
   34: w1 = *(u32 *)(r10 - 0x18)
   35: w1 = w1
   36: r2 = r1
   37: r1 = 0x1
   38: call TypedHelpers.Store
   39: w0 = 0x0
   40: exit
        ; insn 24: Call TypedHelpers.Store
        ; insn 38: Call TypedHelpers.Store

TypedHelpers.OnOpen:  ; 70 slots, stack 136 bytes (0 spilled)
    0: r6 = r1
    1: call TypedHelpers.IsTheThread
    2: r1 = r0
    3: if w1 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: *(u64 *)(r10 - 0x40) = 0x0
    7: *(u64 *)(r10 - 0x38) = 0x0
    8: *(u64 *)(r10 - 0x30) = 0x0
    9: *(u64 *)(r10 - 0x28) = 0x0
   10: *(u64 *)(r10 - 0x20) = 0x0
   11: *(u64 *)(r10 - 0x18) = 0x0
   12: *(u64 *)(r10 - 0x10) = 0x0
   13: *(u64 *)(r10 - 0x8) = 0x0
   14: r1 = *(u64 *)(r6 + 0x18)
   15: r3 = r1
   16: r1 = r10
   17: r1 += -0x40
   18: r2 = 0x40
   19: call 0x72
   20: r7 = r0
   21: r1 = 0x0
   22: if r7 s<= r1 goto +0x2d
   23: r1 = *(u64 *)(r10 - 0x40)
   24: r2 = 0x70626e2f706d742f ll
   26: if r1 != r2 goto +0x29
   27: r1 = 0x0
   28: *(u32 *)(r10 - 0x88) = 0x0
   29: r4 = r1
   30: r1 = map[paths] ll
   32: r2 = r10
   33: r2 += -0x88
   34: r3 = r10
   35: r3 += -0x40
   36: call 0x2
   37: r2 = r7
   38: r1 = 0x2
   39: call TypedHelpers.Store
   40: *(u64 *)(r10 - 0x80) = 0x0
   41: *(u64 *)(r10 - 0x78) = 0x0
   42: *(u64 *)(r10 - 0x70) = 0x0
   43: *(u64 *)(r10 - 0x68) = 0x0
   44: *(u64 *)(r10 - 0x60) = 0x0
   45: *(u64 *)(r10 - 0x58) = 0x0
   46: *(u64 *)(r10 - 0x50) = 0x0
   47: *(u64 *)(r10 - 0x48) = 0x0
   48: r1 = 0x100
   49: r4 = r1
   50: r1 = r6
   51: r2 = r10
   52: r2 += -0x80
   53: r3 = 0x40
   54: call 0x43
   55: r1 = r0
   56: r2 = 0x0
   57: w3 = 0x1
   58: if r1 s> r2 goto +0x1
   59: w3 = 0x0
   60: w1 = w3
   61: r1 <<= 0x20
   62: r1 s>>= 0x20
   63: r2 = r1
   64: r1 = 0x3
   65: call TypedHelpers.Store
   66: w0 = 0x0
   67: exit
   68: w0 = 0x0
   69: exit
        ; insn 1: Call TypedHelpers.IsTheThread
        ; insn 30: MapFd paths
        ; insn 39: Call TypedHelpers.Store
        ; insn 65: Call TypedHelpers.Store

TypedHelpers.OnTest:  ; 175 slots, stack 216 bytes (0 spilled)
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
   13: r1 = r0
   14: if w1 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: call 0x9e
   18: r1 = r0
   19: r1 += 0xaf4
   20: w7 = *(u32 *)(r1 + 0x0)
   21: call 0xe
   22: r1 = r0
   23: r1 >>= 0x20
   24: w1 = w1
   25: w2 = 0x1
   26: if w7 == w1 goto +0x1
   27: w2 = 0x0
   28: w1 = w2
   29: r1 <<= 0x20
   30: r1 s>>= 0x20
   31: r2 = r1
   32: r1 = 0x4
   33: call TypedHelpers.Store
   34: r1 = r6
   35: call 0xad
   36: r1 = r0
   37: r2 = 0x0
   38: w3 = 0x1
   39: if r1 > r2 goto +0x1
   40: w3 = 0x0
   41: w1 = w3
   42: r1 <<= 0x20
   43: r1 s>>= 0x20
   44: r2 = r1
   45: r1 = 0x5
   46: call TypedHelpers.Store
   47: *(u64 *)(r10 - 0x40) = 0x0
   48: *(u64 *)(r10 - 0x38) = 0x0
   49: *(u64 *)(r10 - 0x30) = 0x0
   50: *(u64 *)(r10 - 0x28) = 0x0
   51: *(u64 *)(r10 - 0x20) = 0x0
   52: *(u64 *)(r10 - 0x18) = 0x0
   53: *(u64 *)(r10 - 0x10) = 0x0
   54: *(u64 *)(r10 - 0x8) = 0x0
   55: call 0x9e
   56: r1 = r0
   57: r2 = 0x0
   58: r3 = 0x0
   59: *(u64 *)(r10 - 0x90) = r1
   60: *(u32 *)(r10 - 0x88) = w3
   61: *(u32 *)(r10 - 0x84) = 0x0
   62: r5 = r2
   63: r1 = r10
   64: r1 += -0x40
   65: r2 = 0x40
   66: r3 = r10
   67: r3 += -0x90
   68: r4 = 0x10
   69: call 0x95
   70: r1 = r0
   71: r2 = 0x40
   72: w3 = 0x1
   73: if r1 s> r2 goto +0x1
   74: w3 = 0x0
   75: w1 = w3
   76: r1 <<= 0x20
   77: r1 s>>= 0x20
   78: r2 = r1
   79: r1 = 0xa
   80: call TypedHelpers.Store
   81: r1 = *(u64 *)(r10 - 0x40)
   82: r2 = r1
   83: r1 = 0xb
   84: call TypedHelpers.Store
   85: *(u64 *)(r10 - 0x80) = 0x0
   86: *(u64 *)(r10 - 0x78) = 0x0
   87: *(u64 *)(r10 - 0x70) = 0x0
   88: *(u64 *)(r10 - 0x68) = 0x0
   89: *(u64 *)(r10 - 0x60) = 0x0
   90: *(u64 *)(r10 - 0x58) = 0x0
   91: *(u64 *)(r10 - 0x50) = 0x0
   92: *(u64 *)(r10 - 0x48) = 0x0
   93: r1 = global[__str0] ll
   95: r2 = 0x28
   96: r3 = 0x2
   97: r4 = 0x0
   98: *(u64 *)(r10 - 0xa8) = r2
   99: *(u64 *)(r10 - 0xa0) = r3
  100: *(u64 *)(r10 - 0x98) = r4
  101: r3 = r1
  102: r1 = r10
  103: r1 += -0x80
  104: r2 = 0x40
  105: r4 = r10
  106: r4 += -0xa8
  107: r5 = 0x18
  108: call 0xa5
  109: r1 = r0
  110: r2 = r1
  111: r1 = 0x6
  112: call TypedHelpers.Store
  113: r1 = global[__str1] ll
  115: r2 = 0x1
  116: r3 = 0x2
  117: r4 = 0x3
  118: r6 = 0x4
  119: r7 = 0x5
  120: r8 = 0x6
  121: *(u64 *)(r10 - 0xd8) = r2
  122: *(u64 *)(r10 - 0xd0) = r3
  123: *(u64 *)(r10 - 0xc8) = r4
  124: *(u64 *)(r10 - 0xc0) = r6
  125: *(u64 *)(r10 - 0xb8) = r7
  126: *(u64 *)(r10 - 0xb0) = r8
  127: r3 = r1
  128: r1 = r10
  129: r1 += -0x80
  130: r2 = 0x40
  131: r4 = r10
  132: r4 += -0xd8
  133: r5 = 0x30
  134: call 0xa5
  135: r1 = r0
  136: r2 = r1
  137: r1 = 0x7
  138: call TypedHelpers.Store
  139: r1 = global[__str2] ll
  141: r3 = r1
  142: r1 = r10
  143: r1 += -0x80
  144: r2 = 0x40
  145: r4 = 0x0
  146: r5 = 0x0
  147: call 0xa5
  148: r1 = r0
  149: r2 = r1
  150: r1 = 0x8
  151: call TypedHelpers.Store
  152: r1 = global[__str3] ll
  154: r2 = 0x1
  155: r3 = 0x2
  156: r4 = 0x3
  157: r5 = r4
  158: r4 = r3
  159: r3 = r2
  160: r2 = 0x17
  161: call 0x6
  162: r1 = r0
  163: r2 = 0x0
  164: w3 = 0x1
  165: if r1 s> r2 goto +0x1
  166: w3 = 0x0
  167: w1 = w3
  168: r1 <<= 0x20
  169: r1 s>>= 0x20
  170: r2 = r1
  171: r1 = 0x9
  172: call TypedHelpers.Store
  173: w0 = 0x0
  174: exit
        ; insn 12: Call TypedHelpers.IsTheThread
        ; insn 19: CoreFieldOffset task_struct.tgid
        ; insn 33: Call TypedHelpers.Store
        ; insn 46: Call TypedHelpers.Store
        ; insn 58: CoreTypeId task_struct
        ; insn 80: Call TypedHelpers.Store
        ; insn 84: Call TypedHelpers.Store
        ; insn 93: GlobalData __str0
        ; insn 112: Call TypedHelpers.Store
        ; insn 113: GlobalData __str1
        ; insn 138: Call TypedHelpers.Store
        ; insn 139: GlobalData __str2
        ; insn 151: Call TypedHelpers.Store
        ; insn 152: GlobalData __str3
        ; insn 172: Call TypedHelpers.Store

TypedHelpers.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen

TypedHelpers.IsTheThread:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
