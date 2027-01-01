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

PacketParse.Read:  ; 174 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0xa9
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
   14: if r7 > r2 goto +0x9d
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
   32: if w4 != 0x800 goto +0x1b
   33: r0 = r1
   34: r0 += r5
   35: r6 = r0
   36: r6 += 0x14
   37: if r6 > r2 goto +0x86
   38: w6 = *(u8 *)(r0 + 0x0)
   39: r7 = r6
   40: w7 &= 0xf
   41: if w7 s< 0x5 goto +0x82
   42: w6 s>>= 0x4
   43: *(u8 *)(r3 + 0x1f) = w6
   44: w6 = *(u8 *)(r0 + 0x9)
   45: *(u8 *)(r3 + 0x20) = w6
   46: w8 = *(u8 *)(r0 + 0x8)
   47: *(u8 *)(r3 + 0x21) = w8
   48: w8 = *(u16 *)(r0 + 0x2)
   49: r8 = be16 r8
   50: *(u16 *)(r3 + 0x1c) = w8
   51: w8 = *(u32 *)(r0 + 0xc)
   52: r8 = be32 r8
   53: *(u32 *)(r3 + 0x0) = w8
   54: w0 = *(u32 *)(r0 + 0x10)
   55: r0 = be32 r0
   56: *(u32 *)(r3 + 0x4) = w0
   57: w7 *= 0x4
   58: w5 += w7
   59: goto +0x17
   60: if w4 != 0x86dd goto +0x6f
   61: r4 = r1
   62: r4 += r5
   63: r0 = r4
   64: r0 += 0x28
   65: if r0 > r2 goto +0x6a
   66: w0 = *(u8 *)(r4 + 0x0)
   67: w0 s>>= 0x4
   68: *(u8 *)(r3 + 0x1f) = w0
   69: w6 = *(u8 *)(r4 + 0x6)
   70: *(u8 *)(r3 + 0x20) = w6
   71: w0 = *(u8 *)(r4 + 0x7)
   72: *(u8 *)(r3 + 0x21) = w0
   73: w0 = *(u16 *)(r4 + 0x4)
   74: r0 = be16 r0
   75: *(u16 *)(r3 + 0x1c) = w0
   76: w0 = *(u32 *)(r4 + 0x14)
   77: r0 = be32 r0
   78: *(u32 *)(r3 + 0x0) = w0
   79: w4 = *(u32 *)(r4 + 0x24)
   80: r4 = be32 r4
   81: *(u32 *)(r3 + 0x4) = w4
   82: w5 += 0x28
   83: if w6 != 0x6 goto +0x33
   84: r1 += r5
   85: r4 = r1
   86: r4 += 0x14
   87: if r4 > r2 goto +0x54
   88: w4 = *(u16 *)(r1 + 0x0)
   89: r4 = be16 r4
   90: *(u16 *)(r3 + 0x16) = w4
   91: w4 = *(u16 *)(r1 + 0x2)
   92: r4 = be16 r4
   93: *(u16 *)(r3 + 0x18) = w4
   94: w4 = *(u32 *)(r1 + 0x4)
   95: r4 = be32 r4
   96: *(u32 *)(r3 + 0x8) = w4
   97: w4 = *(u32 *)(r1 + 0x8)
   98: r4 = be32 r4
   99: *(u32 *)(r3 + 0xc) = w4
  100: w4 = *(u16 *)(r1 + 0xe)
  101: r4 = be16 r4
  102: *(u16 *)(r3 + 0x1a) = w4
  103: w4 = *(u8 *)(r1 + 0xc)
  104: w4 s>>= 0x4
  105: *(u8 *)(r3 + 0x23) = w4
  106: w4 = *(u8 *)(r1 + 0xd)
  107: r0 = r4
  108: w0 &= 0x1
  109: r7 = r4
  110: w7 s>>= 0x1
  111: w7 &= 0x1
  112: w7 <<= 0x1
  113: w0 |= w7
  114: r7 = r4
  115: w7 s>>= 0x2
  116: w7 &= 0x1
  117: w7 <<= 0x2
  118: w0 |= w7
  119: r7 = r4
  120: w7 s>>= 0x3
  121: w7 &= 0x1
  122: w7 <<= 0x3
  123: w0 |= w7
  124: r7 = r4
  125: w7 s>>= 0x4
  126: w7 &= 0x1
  127: w7 <<= 0x4
  128: w0 |= w7
  129: w4 s>>= 0x5
  130: w4 &= 0x1
  131: w4 <<= 0x5
  132: w0 |= w4
  133: *(u8 *)(r3 + 0x22) = w0
  134: goto +0x22
  135: if w6 != 0x11 goto +0xe
  136: r1 += r5
  137: r4 = r1
  138: r4 += 0x8
  139: if r4 > r2 goto +0x20
  140: w4 = *(u16 *)(r1 + 0x0)
  141: r4 = be16 r4
  142: *(u16 *)(r3 + 0x16) = w4
  143: w4 = *(u16 *)(r1 + 0x2)
  144: r4 = be16 r4
  145: *(u16 *)(r3 + 0x18) = w4
  146: w4 = *(u16 *)(r1 + 0x4)
  147: r4 = be16 r4
  148: *(u16 *)(r3 + 0x1c) = w4
  149: goto +0x13
  150: if w6 != 0x1 goto +0x9
  151: r1 += r5
  152: r4 = r1
  153: r4 += 0x8
  154: if r4 > r2 goto +0x11
  155: w4 = *(u8 *)(r1 + 0x0)
  156: *(u8 *)(r3 + 0x24) = w4
  157: w4 = *(u8 *)(r1 + 0x1)
  158: *(u8 *)(r3 + 0x25) = w4
  159: goto +0x9
  160: if w6 != 0x3a goto +0xb
  161: r1 += r5
  162: r4 = r1
  163: r4 += 0x8
  164: if r4 > r2 goto +0x7
  165: w2 = *(u8 *)(r1 + 0x0)
  166: *(u8 *)(r3 + 0x24) = w2
  167: w1 = *(u8 *)(r1 + 0x1)
  168: *(u8 *)(r3 + 0x25) = w1
  169: *(u8 *)(r3 + 0x26) = 0x1
  170: w0 = 0x1
  171: exit
  172: w0 = 0x0
  173: exit

PacketParse.ReadRaw:  ; 166 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0xa1
    3: w4 = *(u16 *)(r1 + 0xc)
    4: r4 = be16 r4
    5: r1 += 0xe
    6: w5 = 0x0
    7: if w5 s>= 0x2 goto +0x15
    8: if w4 == 0x8100 goto +0x1
    9: if w4 != 0x88a8 goto +0x13
   10: r0 = r1
   11: r0 += 0x4
   12: if r0 > r2 goto +0x97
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
   33: if r5 > r2 goto +0x82
   34: w5 = *(u8 *)(r1 + 0x0)
   35: r0 = r5
   36: w0 &= 0xf
   37: if w0 s< 0x5 goto +0x7e
   38: w5 s>>= 0x4
   39: *(u8 *)(r3 + 0x1f) = w5
   40: w5 = *(u8 *)(r1 + 0x9)
   41: *(u8 *)(r3 + 0x20) = w5
   42: w6 = *(u8 *)(r1 + 0x8)
   43: *(u8 *)(r3 + 0x21) = w6
   44: w6 = *(u16 *)(r1 + 0x2)
   45: r6 = be16 r6
   46: *(u16 *)(r3 + 0x1c) = w6
   47: w6 = *(u32 *)(r1 + 0xc)
   48: r6 = be32 r6
   49: *(u32 *)(r3 + 0x0) = w6
   50: w6 = *(u32 *)(r1 + 0x10)
   51: r6 = be32 r6
   52: *(u32 *)(r3 + 0x4) = w6
   53: w0 *= 0x4
   54: r0 <<= 0x20
   55: r0 s>>= 0x20
   56: r1 += r0
   57: goto +0x15
   58: if w4 != 0x86dd goto +0x69
   59: r4 = r1
   60: r4 += 0x28
   61: if r4 > r2 goto +0x66
   62: w4 = *(u8 *)(r1 + 0x0)
   63: w4 s>>= 0x4
   64: *(u8 *)(r3 + 0x1f) = w4
   65: w5 = *(u8 *)(r1 + 0x6)
   66: *(u8 *)(r3 + 0x20) = w5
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
   79: if w5 != 0x6 goto +0x32
   80: r4 = r1
   81: r4 += 0x14
   82: if r4 > r2 goto +0x51
   83: w4 = *(u16 *)(r1 + 0x0)
   84: r4 = be16 r4
   85: *(u16 *)(r3 + 0x16) = w4
   86: w4 = *(u16 *)(r1 + 0x2)
   87: r4 = be16 r4
   88: *(u16 *)(r3 + 0x18) = w4
   89: w4 = *(u32 *)(r1 + 0x4)
   90: r4 = be32 r4
   91: *(u32 *)(r3 + 0x8) = w4
   92: w4 = *(u32 *)(r1 + 0x8)
   93: r4 = be32 r4
   94: *(u32 *)(r3 + 0xc) = w4
   95: w4 = *(u16 *)(r1 + 0xe)
   96: r4 = be16 r4
   97: *(u16 *)(r3 + 0x1a) = w4
   98: w4 = *(u8 *)(r1 + 0xc)
   99: w4 s>>= 0x4
  100: *(u8 *)(r3 + 0x23) = w4
  101: w4 = *(u8 *)(r1 + 0xd)
  102: r0 = r4
  103: w0 &= 0x1
  104: r6 = r4
  105: w6 s>>= 0x1
  106: w6 &= 0x1
  107: w6 <<= 0x1
  108: w0 |= w6
  109: r6 = r4
  110: w6 s>>= 0x2
  111: w6 &= 0x1
  112: w6 <<= 0x2
  113: w0 |= w6
  114: r6 = r4
  115: w6 s>>= 0x3
  116: w6 &= 0x1
  117: w6 <<= 0x3
  118: w0 |= w6
  119: r6 = r4
  120: w6 s>>= 0x4
  121: w6 &= 0x1
  122: w6 <<= 0x4
  123: w0 |= w6
  124: w4 s>>= 0x5
  125: w4 &= 0x1
  126: w4 <<= 0x5
  127: w0 |= w4
  128: *(u8 *)(r3 + 0x22) = w0
  129: goto +0x1f
  130: if w5 != 0x11 goto +0xd
  131: r4 = r1
  132: r4 += 0x8
  133: if r4 > r2 goto +0x1e
  134: w4 = *(u16 *)(r1 + 0x0)
  135: r4 = be16 r4
  136: *(u16 *)(r3 + 0x16) = w4
  137: w4 = *(u16 *)(r1 + 0x2)
  138: r4 = be16 r4
  139: *(u16 *)(r3 + 0x18) = w4
  140: w4 = *(u16 *)(r1 + 0x4)
  141: r4 = be16 r4
  142: *(u16 *)(r3 + 0x1c) = w4
  143: goto +0x11
  144: if w5 != 0x1 goto +0x8
  145: r4 = r1
  146: r4 += 0x8
  147: if r4 > r2 goto +0x10
  148: w4 = *(u8 *)(r1 + 0x0)
  149: *(u8 *)(r3 + 0x24) = w4
  150: w4 = *(u8 *)(r1 + 0x1)
  151: *(u8 *)(r3 + 0x25) = w4
  152: goto +0x8
  153: if w5 != 0x3a goto +0xa
  154: r4 = r1
  155: r4 += 0x8
  156: if r4 > r2 goto +0x7
  157: w2 = *(u8 *)(r1 + 0x0)
  158: *(u8 *)(r3 + 0x24) = w2
  159: w1 = *(u8 *)(r1 + 0x1)
  160: *(u8 *)(r3 + 0x25) = w1
  161: *(u8 *)(r3 + 0x26) = 0x1
  162: w0 = 0x1
  163: exit
  164: w0 = 0x0
  165: exit
