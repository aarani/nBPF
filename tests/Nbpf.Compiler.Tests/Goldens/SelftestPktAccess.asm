object Nbpf.Compiler.Fixtures.SelftestPktAccess

SelftestPktAccess.TestPktAccess:  ; 134 slots, stack 16 bytes (16 spilled)
    0: r6 = r1
    1: w0 = *(u32 *)(r6 + 0x50)
    2: *(u64 *)(r10 - 0x8) = r0
    3: w8 = *(u32 *)(r6 + 0x4c)
    4: w1 = 0x0
    5: w2 = 0xff
    6: r3 = 0xe
    7: r4 = r8
    8: r4 += r3
    9: r0 = *(u64 *)(r10 - 0x8)
   10: if r4 <= r0 goto +0x2
   11: w0 = 0x2
   12: exit
   13: w3 = *(u16 *)(r8 + 0xc)
   14: w3 = w3
   15: r3 = be16 r3
   16: if w3 != 0x800 goto +0x18
   17: r3 = 0xe
   18: r4 = r8
   19: r4 += r3
   20: r3 = 0x14
   21: r9 = r4
   22: r9 += r3
   23: r0 = *(u64 *)(r10 - 0x8)
   24: if r9 <= r0 goto +0x2
   25: w0 = 0x2
   26: exit
   27: w3 = *(u8 *)(r4 + 0x0)
   28: w3 &= 0xf
   29: w3 = w3
   30: w3 &= 0xff
   31: w3 = w3
   32: r9 = 0x4
   33: r3 *= r9
   34: w9 = *(u8 *)(r4 + 0x9)
   35: r4 += r3
   36: w3 = 0x1
   37: r7 = r3
   38: r0 = r4
   39: *(u64 *)(r10 - 0x10) = r0
   40: goto +0x1b
   41: w3 = *(u16 *)(r8 + 0xc)
   42: w3 = w3
   43: r3 = be16 r3
   44: if w3 == 0x86dd goto +0x5
   45: r7 = r1
   46: r0 = r8
   47: *(u64 *)(r10 - 0x10) = r0
   48: r9 = r2
   49: goto +0x12
   50: r1 = 0xe
   51: r2 = r8
   52: r2 += r1
   53: r1 = 0x28
   54: r3 = r2
   55: r3 += r1
   56: r0 = *(u64 *)(r10 - 0x8)
   57: if r3 <= r0 goto +0x2
   58: w0 = 0x2
   59: exit
   60: r1 = 0x28
   61: w3 = *(u8 *)(r2 + 0x6)
   62: r2 += r1
   63: w1 = 0x1
   64: r7 = r1
   65: r0 = r2
   66: *(u64 *)(r10 - 0x10) = r0
   67: r9 = r3
   68: r1 = r6
   69: call SelftestPktAccess.Subprog1
   70: r1 = r0
   71: w2 = *(u32 *)(r6 + 0x0)
   72: w2 *= 0x2
   73: if w1 == w2 goto +0x2
   74: w0 = 0x2
   75: exit
   76: r2 = r6
   77: r1 = 0x2
   78: call SelftestPktAccess.Subprog2
   79: r1 = r0
   80: w2 = *(u32 *)(r6 + 0x0)
   81: w2 *= 0x2
   82: if w1 == w2 goto +0x2
   83: w0 = 0x2
   84: exit
   85: r2 = r6
   86: r1 = 0x3
   87: call SelftestPktAccess.Subprog3
   88: r1 = r0
   89: w2 = *(u32 *)(r6 + 0x0)
   90: w2 *= 0x3
   91: w3 = *(u32 *)(r6 + 0x28)
   92: w2 *= w3
   93: if w1 == w2 goto +0x2
   94: w0 = 0x2
   95: exit
   96: if w7 == 0x0 goto +0x1f
   97: r0 = *(u64 *)(r10 - 0x10)
   98: r1 = r0
   99: r1 -= r8
  100: w1 = w1
  101: r2 = r1
  102: r1 = r6
  103: call SelftestPktAccess.WriteSubprog
  104: r1 = r0
  105: if w1 != 0x0 goto +0x1a
  106: r1 = 0x14
  107: r0 = *(u64 *)(r10 - 0x10)
  108: r2 = r0
  109: r2 += r1
  110: r0 = *(u64 *)(r10 - 0x8)
  111: if r2 > r0 goto +0x12
  112: if w9 != 0x6 goto +0x11
  113: r1 = 0x12
  114: r0 = *(u64 *)(r10 - 0x10)
  115: r2 = r0
  116: r2 += r1
  117: r0 = *(u64 *)(r10 - 0x8)
  118: if r2 <= r0 goto +0x2
  119: w0 = 0x2
  120: exit
  121: r0 = *(u64 *)(r10 - 0x10)
  122: w1 = *(u16 *)(r0 + 0x12)
  123: w1 = w1
  124: r1 = be16 r1
  125: if w1 != 0x7b goto +0x2
  126: w0 = 0x0
  127: exit
  128: w0 = -0x1
  129: exit
  130: w0 = 0x2
  131: exit
  132: w0 = 0x2
  133: exit
        ; insn 69: Call SelftestPktAccess.Subprog1
        ; insn 78: Call SelftestPktAccess.Subprog2
        ; insn 87: Call SelftestPktAccess.Subprog3
        ; insn 103: Call SelftestPktAccess.WriteSubprog

SelftestPktAccess.Subprog1:  ; 4 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x0)
    1: w1 *= 0x2
    2: w0 = w1
    3: exit

SelftestPktAccess.Subprog2:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: w1 = *(u32 *)(r1 + 0x0)
    4: w1 *= w2
    5: w0 = w1
    6: exit

SelftestPktAccess.Subprog3:  ; 17 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: r1 = r7
    3: call SelftestPktAccess.GetSkbLen
    4: r8 = r0
    5: r1 = 0x7b
    6: call SelftestPktAccess.GetConstant
    7: r1 = r0
    8: r2 = r7
    9: r3 = r1
   10: r1 = r6
   11: call SelftestPktAccess.GetSkbIfindex
   12: r1 = r0
   13: r2 = r8
   14: w2 *= w1
   15: w0 = w2
   16: exit
        ; insn 3: Call SelftestPktAccess.GetSkbLen
        ; insn 6: Call SelftestPktAccess.GetConstant
        ; insn 11: Call SelftestPktAccess.GetSkbIfindex

SelftestPktAccess.GetSkbLen:  ; 53 slots, stack 384 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x180) = 0x0
    1: *(u64 *)(r10 - 0x178) = 0x0
    2: *(u64 *)(r10 - 0x170) = 0x0
    3: *(u64 *)(r10 - 0x168) = 0x0
    4: *(u64 *)(r10 - 0x160) = 0x0
    5: *(u64 *)(r10 - 0x158) = 0x0
    6: *(u64 *)(r10 - 0x150) = 0x0
    7: *(u64 *)(r10 - 0x148) = 0x0
    8: *(u64 *)(r10 - 0x140) = 0x0
    9: *(u64 *)(r10 - 0x138) = 0x0
   10: *(u64 *)(r10 - 0x130) = 0x0
   11: *(u64 *)(r10 - 0x128) = 0x0
   12: *(u64 *)(r10 - 0x120) = 0x0
   13: *(u64 *)(r10 - 0x118) = 0x0
   14: *(u64 *)(r10 - 0x110) = 0x0
   15: *(u64 *)(r10 - 0x108) = 0x0
   16: *(u64 *)(r10 - 0x100) = 0x0
   17: *(u64 *)(r10 - 0xf8) = 0x0
   18: *(u64 *)(r10 - 0xf0) = 0x0
   19: *(u64 *)(r10 - 0xe8) = 0x0
   20: *(u64 *)(r10 - 0xe0) = 0x0
   21: *(u64 *)(r10 - 0xd8) = 0x0
   22: *(u64 *)(r10 - 0xd0) = 0x0
   23: *(u64 *)(r10 - 0xc8) = 0x0
   24: *(u64 *)(r10 - 0xc0) = 0x0
   25: *(u64 *)(r10 - 0xb8) = 0x0
   26: *(u64 *)(r10 - 0xb0) = 0x0
   27: *(u64 *)(r10 - 0xa8) = 0x0
   28: *(u64 *)(r10 - 0xa0) = 0x0
   29: *(u64 *)(r10 - 0x98) = 0x0
   30: *(u64 *)(r10 - 0x90) = 0x0
   31: *(u64 *)(r10 - 0x88) = 0x0
   32: *(u64 *)(r10 - 0x80) = 0x0
   33: *(u64 *)(r10 - 0x78) = 0x0
   34: *(u64 *)(r10 - 0x70) = 0x0
   35: *(u64 *)(r10 - 0x68) = 0x0
   36: *(u64 *)(r10 - 0x60) = 0x0
   37: *(u64 *)(r10 - 0x58) = 0x0
   38: *(u64 *)(r10 - 0x50) = 0x0
   39: *(u64 *)(r10 - 0x48) = 0x0
   40: *(u64 *)(r10 - 0x40) = 0x0
   41: *(u64 *)(r10 - 0x38) = 0x0
   42: *(u64 *)(r10 - 0x30) = 0x0
   43: *(u64 *)(r10 - 0x28) = 0x0
   44: *(u64 *)(r10 - 0x20) = 0x0
   45: *(u64 *)(r10 - 0x18) = 0x0
   46: *(u64 *)(r10 - 0x10) = 0x0
   47: *(u64 *)(r10 - 0x8) = 0x0
   48: w1 = *(u32 *)(r1 + 0x0)
   49: w2 = *(u8 *)(r10 - 0x1)
   50: w1 += w2
   51: w0 = w1
   52: exit

SelftestPktAccess.GetConstant:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x7a
    1: r1 -= r2
    2: w1 = w1
    3: w0 = w1
    4: exit

SelftestPktAccess.GetSkbIfindex:  ; 58 slots, stack 384 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: *(u64 *)(r10 - 0x180) = 0x0
    4: *(u64 *)(r10 - 0x178) = 0x0
    5: *(u64 *)(r10 - 0x170) = 0x0
    6: *(u64 *)(r10 - 0x168) = 0x0
    7: *(u64 *)(r10 - 0x160) = 0x0
    8: *(u64 *)(r10 - 0x158) = 0x0
    9: *(u64 *)(r10 - 0x150) = 0x0
   10: *(u64 *)(r10 - 0x148) = 0x0
   11: *(u64 *)(r10 - 0x140) = 0x0
   12: *(u64 *)(r10 - 0x138) = 0x0
   13: *(u64 *)(r10 - 0x130) = 0x0
   14: *(u64 *)(r10 - 0x128) = 0x0
   15: *(u64 *)(r10 - 0x120) = 0x0
   16: *(u64 *)(r10 - 0x118) = 0x0
   17: *(u64 *)(r10 - 0x110) = 0x0
   18: *(u64 *)(r10 - 0x108) = 0x0
   19: *(u64 *)(r10 - 0x100) = 0x0
   20: *(u64 *)(r10 - 0xf8) = 0x0
   21: *(u64 *)(r10 - 0xf0) = 0x0
   22: *(u64 *)(r10 - 0xe8) = 0x0
   23: *(u64 *)(r10 - 0xe0) = 0x0
   24: *(u64 *)(r10 - 0xd8) = 0x0
   25: *(u64 *)(r10 - 0xd0) = 0x0
   26: *(u64 *)(r10 - 0xc8) = 0x0
   27: *(u64 *)(r10 - 0xc0) = 0x0
   28: *(u64 *)(r10 - 0xb8) = 0x0
   29: *(u64 *)(r10 - 0xb0) = 0x0
   30: *(u64 *)(r10 - 0xa8) = 0x0
   31: *(u64 *)(r10 - 0xa0) = 0x0
   32: *(u64 *)(r10 - 0x98) = 0x0
   33: *(u64 *)(r10 - 0x90) = 0x0
   34: *(u64 *)(r10 - 0x88) = 0x0
   35: *(u64 *)(r10 - 0x80) = 0x0
   36: *(u64 *)(r10 - 0x78) = 0x0
   37: *(u64 *)(r10 - 0x70) = 0x0
   38: *(u64 *)(r10 - 0x68) = 0x0
   39: *(u64 *)(r10 - 0x60) = 0x0
   40: *(u64 *)(r10 - 0x58) = 0x0
   41: *(u64 *)(r10 - 0x50) = 0x0
   42: *(u64 *)(r10 - 0x48) = 0x0
   43: *(u64 *)(r10 - 0x40) = 0x0
   44: *(u64 *)(r10 - 0x38) = 0x0
   45: *(u64 *)(r10 - 0x30) = 0x0
   46: *(u64 *)(r10 - 0x28) = 0x0
   47: *(u64 *)(r10 - 0x20) = 0x0
   48: *(u64 *)(r10 - 0x18) = 0x0
   49: *(u64 *)(r10 - 0x10) = 0x0
   50: *(u64 *)(r10 - 0x8) = 0x0
   51: w1 = *(u32 *)(r1 + 0x28)
   52: w1 *= w2
   53: w1 *= w3
   54: w2 = *(u8 *)(r10 - 0x1)
   55: w1 += w2
   56: w0 = w1
   57: exit

SelftestPktAccess.WriteSubprog:  ; 22 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u32 *)(r1 + 0x4c)
    1: w1 = *(u32 *)(r1 + 0x50)
    2: w4 = 0xe
    3: w4 += 0x28
    4: if w2 <= w4 goto +0x2
    5: w0 = -0x1
    6: exit
    7: w2 = w2
    8: r3 += r2
    9: r2 = 0x14
   10: r4 = r3
   11: r4 += r2
   12: if r4 <= r1 goto +0x2
   13: w0 = -0x1
   14: exit
   15: w1 = *(u16 *)(r3 + 0x10)
   16: w1 += 0x1
   17: w1 = w1
   18: w1 &= 0xffff
   19: *(u16 *)(r3 + 0x10) = w1
   20: w0 = 0x0
   21: exit
