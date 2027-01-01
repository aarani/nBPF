object Nbpf.Compiler.Fixtures.PacketParse

PacketParse.Parse:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[parsed] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xe
    8: *(u64 *)(r0 + 0x0) = 0x0
    9: *(u64 *)(r0 + 0x8) = 0x0
   10: *(u64 *)(r0 + 0x10) = 0x0
   11: *(u64 *)(r0 + 0x18) = 0x0
   12: *(u64 *)(r0 + 0x20) = 0x0
   13: w1 = *(u32 *)(r6 + 0x0)
   14: w2 = *(u32 *)(r6 + 0x4)
   15: r3 = r0
   16: call PacketParse.Read
   17: if w0 != 0x0 goto +0x2
   18: w0 = 0x2
   19: exit
   20: w0 = 0x1
   21: exit
   22: w0 = 0x0
   23: exit
        ; insn 2: MapFd parsed
        ; insn 16: Call PacketParse.Read

PacketParse.ParseTc:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[parsed] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xe
    8: *(u64 *)(r0 + 0x0) = 0x0
    9: *(u64 *)(r0 + 0x8) = 0x0
   10: *(u64 *)(r0 + 0x10) = 0x0
   11: *(u64 *)(r0 + 0x18) = 0x0
   12: *(u64 *)(r0 + 0x20) = 0x0
   13: w1 = *(u32 *)(r6 + 0x4c)
   14: w2 = *(u32 *)(r6 + 0x50)
   15: r3 = r0
   16: call PacketParse.Read
   17: if w0 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: w0 = 0x2
   21: exit
   22: w0 = -0x1
   23: exit
        ; insn 2: MapFd parsed
        ; insn 16: Call PacketParse.Read

PacketParse.ParseRaw:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[parsed] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xe
    8: *(u64 *)(r0 + 0x0) = 0x0
    9: *(u64 *)(r0 + 0x8) = 0x0
   10: *(u64 *)(r0 + 0x10) = 0x0
   11: *(u64 *)(r0 + 0x18) = 0x0
   12: *(u64 *)(r0 + 0x20) = 0x0
   13: w1 = *(u32 *)(r6 + 0x0)
   14: w2 = *(u32 *)(r6 + 0x4)
   15: r3 = r0
   16: call PacketParse.ReadRaw
   17: if w0 != 0x0 goto +0x2
   18: w0 = 0x2
   19: exit
   20: w0 = 0x1
   21: exit
   22: w0 = 0x0
   23: exit
        ; insn 2: MapFd parsed
        ; insn 16: Call PacketParse.ReadRaw

PacketParse.ParseRawTc:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[parsed] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xe
    8: *(u64 *)(r0 + 0x0) = 0x0
    9: *(u64 *)(r0 + 0x8) = 0x0
   10: *(u64 *)(r0 + 0x10) = 0x0
   11: *(u64 *)(r0 + 0x18) = 0x0
   12: *(u64 *)(r0 + 0x20) = 0x0
   13: w1 = *(u32 *)(r6 + 0x4c)
   14: w2 = *(u32 *)(r6 + 0x50)
   15: r3 = r0
   16: call PacketParse.ReadRaw
   17: if w0 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: w0 = 0x2
   21: exit
   22: w0 = -0x1
   23: exit
        ; insn 2: MapFd parsed
        ; insn 16: Call PacketParse.ReadRaw

PacketParse.Read:  ; 180 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0xaf
    3: w4 = *(u16 *)(r1 + 0xc)
    4: r4 = be16 r4
    5: w5 = 0xe
    6: w0 = 0x0
    7: if w0 s>= 0x2 goto +0x17
    8: if w4 == 0x8100 goto +0x1
    9: if w4 != 0x88a8 goto +0x15
   10: r6 = r1
   11: r6 += r5
   12: r7 = r6
   13: r7 += 0x4
   14: if r7 > r2 goto +0xa3
   15: if w0 != 0x0 goto +0x4
   16: w7 = *(u16 *)(r6 + 0x0)
   17: r7 = be16 r7
   18: *(u16 *)(r3 + 0x12) = w7
   19: goto +0x3
   20: w7 = *(u16 *)(r6 + 0x0)
   21: r7 = be16 r7
   22: *(u16 *)(r3 + 0x14) = w7
   23: w7 = *(u8 *)(r3 + 0x1e)
   24: w7 += 0x1
   25: *(u8 *)(r3 + 0x1e) = w7
   26: w4 = *(u16 *)(r6 + 0x2)
   27: r4 = be16 r4
   28: w5 += 0x4
   29: w0 += 0x1
   30: goto -0x18
   31: *(u16 *)(r3 + 0x10) = w4
   32: if w4 != 0x800 goto +0x1d
   33: r0 = r1
   34: r0 += r5
   35: r6 = r0
   36: r6 += 0x14
   37: if r6 > r2 goto +0x8c
   38: w6 = *(u8 *)(r0 + 0x0)
   39: w6 &= 0xf
   40: if w6 s< 0x5 goto +0x89
   41: w6 = *(u8 *)(r0 + 0x0)
   42: w6 s>>= 0x4
   43: *(u8 *)(r3 + 0x1f) = w6
   44: w6 = *(u8 *)(r0 + 0x9)
   45: *(u8 *)(r3 + 0x20) = w6
   46: w6 = *(u8 *)(r0 + 0x8)
   47: *(u8 *)(r3 + 0x21) = w6
   48: w6 = *(u16 *)(r0 + 0x2)
   49: r6 = be16 r6
   50: *(u16 *)(r3 + 0x1c) = w6
   51: w6 = *(u32 *)(r0 + 0xc)
   52: r6 = be32 r6
   53: *(u32 *)(r3 + 0x0) = w6
   54: w6 = *(u32 *)(r0 + 0x10)
   55: r6 = be32 r6
   56: *(u32 *)(r3 + 0x4) = w6
   57: w0 = *(u8 *)(r0 + 0x0)
   58: w0 &= 0xf
   59: w0 *= 0x4
   60: w5 += w0
   61: goto +0x17
   62: if w4 != 0x86dd goto +0x73
   63: r4 = r1
   64: r4 += r5
   65: r0 = r4
   66: r0 += 0x28
   67: if r0 > r2 goto +0x6e
   68: w0 = *(u8 *)(r4 + 0x0)
   69: w0 s>>= 0x4
   70: *(u8 *)(r3 + 0x1f) = w0
   71: w0 = *(u8 *)(r4 + 0x6)
   72: *(u8 *)(r3 + 0x20) = w0
   73: w0 = *(u8 *)(r4 + 0x7)
   74: *(u8 *)(r3 + 0x21) = w0
   75: w0 = *(u16 *)(r4 + 0x4)
   76: r0 = be16 r0
   77: *(u16 *)(r3 + 0x1c) = w0
   78: w0 = *(u32 *)(r4 + 0x14)
   79: r0 = be32 r0
   80: *(u32 *)(r3 + 0x0) = w0
   81: w4 = *(u32 *)(r4 + 0x24)
   82: r4 = be32 r4
   83: *(u32 *)(r3 + 0x4) = w4
   84: w5 += 0x28
   85: w4 = *(u8 *)(r3 + 0x20)
   86: if w4 != 0x6 goto +0x33
   87: r1 += r5
   88: r4 = r1
   89: r4 += 0x14
   90: if r4 > r2 goto +0x57
   91: w4 = *(u16 *)(r1 + 0x0)
   92: r4 = be16 r4
   93: *(u16 *)(r3 + 0x16) = w4
   94: w4 = *(u16 *)(r1 + 0x2)
   95: r4 = be16 r4
   96: *(u16 *)(r3 + 0x18) = w4
   97: w4 = *(u32 *)(r1 + 0x4)
   98: r4 = be32 r4
   99: *(u32 *)(r3 + 0x8) = w4
  100: w4 = *(u32 *)(r1 + 0x8)
  101: r4 = be32 r4
  102: *(u32 *)(r3 + 0xc) = w4
  103: w4 = *(u16 *)(r1 + 0xe)
  104: r4 = be16 r4
  105: *(u16 *)(r3 + 0x1a) = w4
  106: w4 = *(u8 *)(r1 + 0xc)
  107: w4 s>>= 0x4
  108: *(u8 *)(r3 + 0x23) = w4
  109: w4 = *(u8 *)(r1 + 0xd)
  110: w4 &= 0x1
  111: w0 = *(u8 *)(r1 + 0xd)
  112: w0 s>>= 0x1
  113: w0 &= 0x1
  114: w0 <<= 0x1
  115: w4 |= w0
  116: w0 = *(u8 *)(r1 + 0xd)
  117: w0 s>>= 0x2
  118: w0 &= 0x1
  119: w0 <<= 0x2
  120: w4 |= w0
  121: w0 = *(u8 *)(r1 + 0xd)
  122: w0 s>>= 0x3
  123: w0 &= 0x1
  124: w0 <<= 0x3
  125: w4 |= w0
  126: w0 = *(u8 *)(r1 + 0xd)
  127: w0 s>>= 0x4
  128: w0 &= 0x1
  129: w0 <<= 0x4
  130: w4 |= w0
  131: w0 = *(u8 *)(r1 + 0xd)
  132: w0 s>>= 0x5
  133: w0 &= 0x1
  134: w0 <<= 0x5
  135: w4 |= w0
  136: *(u8 *)(r3 + 0x22) = w4
  137: goto +0x25
  138: w4 = *(u8 *)(r3 + 0x20)
  139: if w4 != 0x11 goto +0xe
  140: r1 += r5
  141: r4 = r1
  142: r4 += 0x8
  143: if r4 > r2 goto +0x22
  144: w4 = *(u16 *)(r1 + 0x0)
  145: r4 = be16 r4
  146: *(u16 *)(r3 + 0x16) = w4
  147: w4 = *(u16 *)(r1 + 0x2)
  148: r4 = be16 r4
  149: *(u16 *)(r3 + 0x18) = w4
  150: w4 = *(u16 *)(r1 + 0x4)
  151: r4 = be16 r4
  152: *(u16 *)(r3 + 0x1c) = w4
  153: goto +0x15
  154: w4 = *(u8 *)(r3 + 0x20)
  155: if w4 != 0x1 goto +0x9
  156: r1 += r5
  157: r4 = r1
  158: r4 += 0x8
  159: if r4 > r2 goto +0x12
  160: w4 = *(u8 *)(r1 + 0x0)
  161: *(u8 *)(r3 + 0x24) = w4
  162: w4 = *(u8 *)(r1 + 0x1)
  163: *(u8 *)(r3 + 0x25) = w4
  164: goto +0xa
  165: w4 = *(u8 *)(r3 + 0x20)
  166: if w4 != 0x3a goto +0xb
  167: r1 += r5
  168: r4 = r1
  169: r4 += 0x8
  170: if r4 > r2 goto +0x7
  171: w2 = *(u8 *)(r1 + 0x0)
  172: *(u8 *)(r3 + 0x24) = w2
  173: w1 = *(u8 *)(r1 + 0x1)
  174: *(u8 *)(r3 + 0x25) = w1
  175: *(u8 *)(r3 + 0x26) = 0x1
  176: w0 = 0x1
  177: exit
  178: w0 = 0x0
  179: exit

PacketParse.ReadRaw:  ; 170 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0xa5
    3: w4 = *(u16 *)(r1 + 0xc)
    4: r4 = be16 r4
    5: r1 += 0xe
    6: w5 = 0x0
    7: if w5 s>= 0x2 goto +0x15
    8: if w4 == 0x8100 goto +0x1
    9: if w4 != 0x88a8 goto +0x13
   10: r0 = r1
   11: r0 += 0x4
   12: if r0 > r2 goto +0x9b
   13: if w5 != 0x0 goto +0x4
   14: w0 = *(u16 *)(r1 + 0x0)
   15: r0 = be16 r0
   16: *(u16 *)(r3 + 0x12) = w0
   17: goto +0x3
   18: w0 = *(u16 *)(r1 + 0x0)
   19: r0 = be16 r0
   20: *(u16 *)(r3 + 0x14) = w0
   21: w0 = *(u8 *)(r3 + 0x1e)
   22: w0 += 0x1
   23: *(u8 *)(r3 + 0x1e) = w0
   24: w4 = *(u16 *)(r1 + 0x2)
   25: r4 = be16 r4
   26: r1 += 0x4
   27: w5 += 0x1
   28: goto -0x16
   29: *(u16 *)(r3 + 0x10) = w4
   30: if w4 != 0x800 goto +0x1b
   31: r5 = r1
   32: r5 += 0x14
   33: if r5 > r2 goto +0x86
   34: w5 = *(u8 *)(r1 + 0x0)
   35: w5 &= 0xf
   36: if w5 s< 0x5 goto +0x83
   37: w0 = *(u8 *)(r1 + 0x0)
   38: w0 s>>= 0x4
   39: *(u8 *)(r3 + 0x1f) = w0
   40: w0 = *(u8 *)(r1 + 0x9)
   41: *(u8 *)(r3 + 0x20) = w0
   42: w0 = *(u8 *)(r1 + 0x8)
   43: *(u8 *)(r3 + 0x21) = w0
   44: w0 = *(u16 *)(r1 + 0x2)
   45: r0 = be16 r0
   46: *(u16 *)(r3 + 0x1c) = w0
   47: w0 = *(u32 *)(r1 + 0xc)
   48: r0 = be32 r0
   49: *(u32 *)(r3 + 0x0) = w0
   50: w0 = *(u32 *)(r1 + 0x10)
   51: r0 = be32 r0
   52: *(u32 *)(r3 + 0x4) = w0
   53: w5 *= 0x4
   54: r5 <<= 0x20
   55: r5 s>>= 0x20
   56: r1 += r5
   57: goto +0x15
   58: if w4 != 0x86dd goto +0x6d
   59: r4 = r1
   60: r4 += 0x28
   61: if r4 > r2 goto +0x6a
   62: w4 = *(u8 *)(r1 + 0x0)
   63: w4 s>>= 0x4
   64: *(u8 *)(r3 + 0x1f) = w4
   65: w4 = *(u8 *)(r1 + 0x6)
   66: *(u8 *)(r3 + 0x20) = w4
   67: w4 = *(u8 *)(r1 + 0x7)
   68: *(u8 *)(r3 + 0x21) = w4
   69: w4 = *(u16 *)(r1 + 0x4)
   70: r4 = be16 r4
   71: *(u16 *)(r3 + 0x1c) = w4
   72: w4 = *(u32 *)(r1 + 0x14)
   73: r4 = be32 r4
   74: *(u32 *)(r3 + 0x0) = w4
   75: w4 = *(u32 *)(r1 + 0x24)
   76: r4 = be32 r4
   77: *(u32 *)(r3 + 0x4) = w4
   78: r1 += 0x28
   79: w4 = *(u8 *)(r3 + 0x20)
   80: if w4 != 0x6 goto +0x32
   81: r4 = r1
   82: r4 += 0x14
   83: if r4 > r2 goto +0x54
   84: w4 = *(u16 *)(r1 + 0x0)
   85: r4 = be16 r4
   86: *(u16 *)(r3 + 0x16) = w4
   87: w4 = *(u16 *)(r1 + 0x2)
   88: r4 = be16 r4
   89: *(u16 *)(r3 + 0x18) = w4
   90: w4 = *(u32 *)(r1 + 0x4)
   91: r4 = be32 r4
   92: *(u32 *)(r3 + 0x8) = w4
   93: w4 = *(u32 *)(r1 + 0x8)
   94: r4 = be32 r4
   95: *(u32 *)(r3 + 0xc) = w4
   96: w4 = *(u16 *)(r1 + 0xe)
   97: r4 = be16 r4
   98: *(u16 *)(r3 + 0x1a) = w4
   99: w4 = *(u8 *)(r1 + 0xc)
  100: w4 s>>= 0x4
  101: *(u8 *)(r3 + 0x23) = w4
  102: w4 = *(u8 *)(r1 + 0xd)
  103: w4 &= 0x1
  104: w5 = *(u8 *)(r1 + 0xd)
  105: w5 s>>= 0x1
  106: w5 &= 0x1
  107: w5 <<= 0x1
  108: w4 |= w5
  109: w5 = *(u8 *)(r1 + 0xd)
  110: w5 s>>= 0x2
  111: w5 &= 0x1
  112: w5 <<= 0x2
  113: w4 |= w5
  114: w5 = *(u8 *)(r1 + 0xd)
  115: w5 s>>= 0x3
  116: w5 &= 0x1
  117: w5 <<= 0x3
  118: w4 |= w5
  119: w5 = *(u8 *)(r1 + 0xd)
  120: w5 s>>= 0x4
  121: w5 &= 0x1
  122: w5 <<= 0x4
  123: w4 |= w5
  124: w5 = *(u8 *)(r1 + 0xd)
  125: w5 s>>= 0x5
  126: w5 &= 0x1
  127: w5 <<= 0x5
  128: w4 |= w5
  129: *(u8 *)(r3 + 0x22) = w4
  130: goto +0x22
  131: w4 = *(u8 *)(r3 + 0x20)
  132: if w4 != 0x11 goto +0xd
  133: r4 = r1
  134: r4 += 0x8
  135: if r4 > r2 goto +0x20
  136: w4 = *(u16 *)(r1 + 0x0)
  137: r4 = be16 r4
  138: *(u16 *)(r3 + 0x16) = w4
  139: w4 = *(u16 *)(r1 + 0x2)
  140: r4 = be16 r4
  141: *(u16 *)(r3 + 0x18) = w4
  142: w4 = *(u16 *)(r1 + 0x4)
  143: r4 = be16 r4
  144: *(u16 *)(r3 + 0x1c) = w4
  145: goto +0x13
  146: w4 = *(u8 *)(r3 + 0x20)
  147: if w4 != 0x1 goto +0x8
  148: r4 = r1
  149: r4 += 0x8
  150: if r4 > r2 goto +0x11
  151: w4 = *(u8 *)(r1 + 0x0)
  152: *(u8 *)(r3 + 0x24) = w4
  153: w4 = *(u8 *)(r1 + 0x1)
  154: *(u8 *)(r3 + 0x25) = w4
  155: goto +0x9
  156: w4 = *(u8 *)(r3 + 0x20)
  157: if w4 != 0x3a goto +0xa
  158: r4 = r1
  159: r4 += 0x8
  160: if r4 > r2 goto +0x7
  161: w2 = *(u8 *)(r1 + 0x0)
  162: *(u8 *)(r3 + 0x24) = w2
  163: w1 = *(u8 *)(r1 + 0x1)
  164: *(u8 *)(r3 + 0x25) = w1
  165: *(u8 *)(r3 + 0x26) = 0x1
  166: w0 = 0x1
  167: exit
  168: w0 = 0x0
  169: exit
