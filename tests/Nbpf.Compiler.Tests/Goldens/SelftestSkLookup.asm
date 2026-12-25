object Nbpf.Compiler.Fixtures.SelftestSkLookup

SelftestSkLookup.Success:  ; 148 slots, stack 8 bytes (8 spilled)
    0: *(u64 *)(r10 - 0x8) = r1
    1: r0 = *(u64 *)(r10 - 0x8)
    2: w7 = *(u32 *)(r0 + 0x50)
    3: r0 = *(u64 *)(r10 - 0x8)
    4: w8 = *(u32 *)(r0 + 0x4c)
    5: r1 = 0xe
    6: r2 = r8
    7: r2 += r1
    8: if r2 <= r7 goto +0x2
    9: w0 = 0x2
   10: exit
   11: w1 = *(u16 *)(r8 + 0xc)
   12: w1 = w1
   13: r1 = be16 r1
   14: if w1 != 0x800 goto +0x43
   15: r1 = 0xe
   16: r2 = r8
   17: r2 += r1
   18: r1 = 0x14
   19: r3 = r2
   20: r3 += r1
   21: if r3 <= r7 goto +0x2
   22: w0 = 0x2
   23: exit
   24: r1 = 0xe
   25: r3 = r8
   26: r3 += r1
   27: w1 = *(u8 *)(r2 + 0x0)
   28: w1 &= 0xf
   29: w1 = w1
   30: w1 &= 0xff
   31: w1 *= 0x4
   32: w1 = w1
   33: r1 <<= 0x20
   34: r1 s>>= 0x20
   35: r3 += r1
   36: if r3 > r7 goto +0x2b
   37: w1 = *(u8 *)(r2 + 0x9)
   38: if w1 != 0x6 goto +0x29
   39: r1 = 0xc
   40: r2 += r1
   41: r1 = 0x24
   42: r3 = r2
   43: r3 += r1
   44: if r3 <= r7 goto +0x2
   45: w0 = 0x2
   46: exit
   47: r1 = -0x1
   48: r3 = 0x0
   49: r4 = r1
   50: r5 = r3
   51: r1 = *(u64 *)(r10 - 0x8)
   52: r3 = 0xc
   53: call 0x54
   54: r9 = r0
   55: w1 = 0x1
   56: if r9 == 0x0 goto +0x1
   57: w1 = 0x0
   58: w6 = 0x1
   59: if w1 == 0x0 goto +0x1
   60: w6 = 0x0
   61: r1 = global[__str0] ll
   63: w2 = 0x1
   64: if w6 > 0x0 goto +0x1
   65: w2 = 0x0
   66: w2 = w2
   67: r2 <<= 0x20
   68: r2 s>>= 0x20
   69: r3 = r2
   70: r2 = 0x7
   71: call 0x6
   72: if w6 == 0x0 goto +0x2
   73: r1 = r9
   74: call 0x56
   75: if w6 != 0x0 goto +0x2
   76: w0 = -0x1
   77: exit
   78: w0 = 0x0
   79: exit
   80: w0 = 0x2
   81: exit
   82: w1 = *(u16 *)(r8 + 0xc)
   83: w1 = w1
   84: r1 = be16 r1
   85: if w1 != 0x86dd goto +0x3c
   86: r1 = 0xe
   87: r2 = r8
   88: r2 += r1
   89: r1 = 0x28
   90: r3 = r2
   91: r3 += r1
   92: if r3 <= r7 goto +0x2
   93: w0 = 0x2
   94: exit
   95: r1 = 0xe
   96: r3 = r8
   97: r3 += r1
   98: r1 = 0x28
   99: r3 += r1
  100: if r3 > r7 goto +0x2b
  101: w1 = *(u8 *)(r2 + 0x6)
  102: if w1 != 0x6 goto +0x29
  103: r1 = 0x8
  104: r2 += r1
  105: r1 = 0x24
  106: r3 = r2
  107: r3 += r1
  108: if r3 <= r7 goto +0x2
  109: w0 = 0x2
  110: exit
  111: r1 = -0x1
  112: r3 = 0x0
  113: r4 = r1
  114: r5 = r3
  115: r1 = *(u64 *)(r10 - 0x8)
  116: r3 = 0x24
  117: call 0x54
  118: r6 = r0
  119: w1 = 0x1
  120: if r6 == 0x0 goto +0x1
  121: w1 = 0x0
  122: w7 = 0x1
  123: if w1 == 0x0 goto +0x1
  124: w7 = 0x0
  125: r1 = global[__str0] ll
  127: w2 = 0x1
  128: if w7 > 0x0 goto +0x1
  129: w2 = 0x0
  130: w2 = w2
  131: r2 <<= 0x20
  132: r2 s>>= 0x20
  133: r3 = r2
  134: r2 = 0x7
  135: call 0x6
  136: if w7 == 0x0 goto +0x2
  137: r1 = r6
  138: call 0x56
  139: if w7 != 0x0 goto +0x2
  140: w0 = -0x1
  141: exit
  142: w0 = 0x0
  143: exit
  144: w0 = 0x2
  145: exit
  146: w0 = 0x2
  147: exit
        ; insn 61: GlobalData __str0
        ; insn 125: GlobalData __str0

SelftestSkLookup.Simple:  ; 15 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r2 = -0x1
    3: r3 = 0x0
    4: r4 = r2
    5: r5 = r3
    6: r2 = r10
    7: r2 += -0x10
    8: r3 = 0xc
    9: call 0x54
   10: r1 = r0
   11: if r1 == 0x0 goto +0x1
   12: call 0x56
   13: w0 = 0x0
   14: exit
