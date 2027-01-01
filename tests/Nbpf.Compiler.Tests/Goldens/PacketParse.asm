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

PacketParse.Read:  ; 187 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0xb6
    3: w4 = *(u16 *)(r1 + 0xc)
    4: r4 = be16 r4
    5: w5 = 0xe
    6: w0 = 0x0
    7: if w0 s>= 0x2 goto +0x18
    8: if w4 == 0x8100 goto +0x1
    9: if w4 != 0x88a8 goto +0x16
   10: r6 = r1
   11: if w5 > 0xfffb goto +0xad
   12: r6 += r5
   13: r7 = r6
   14: r7 += 0x4
   15: if r7 > r2 goto +0xa9
   16: if w0 != 0x0 goto +0x4
   17: w7 = *(u16 *)(r6 + 0x0)
   18: r7 = be16 r7
   19: *(u16 *)(r3 + 0x12) = w7
   20: goto +0x3
   21: w7 = *(u16 *)(r6 + 0x0)
   22: r7 = be16 r7
   23: *(u16 *)(r3 + 0x14) = w7
   24: w7 = *(u8 *)(r3 + 0x1e)
   25: w7 += 0x1
   26: *(u8 *)(r3 + 0x1e) = w7
   27: w4 = *(u16 *)(r6 + 0x2)
   28: r4 = be16 r4
   29: w5 += 0x4
   30: w0 += 0x1
   31: goto -0x19
   32: *(u16 *)(r3 + 0x10) = w4
   33: if w4 != 0x800 goto +0x1e
   34: r0 = r1
   35: if w5 > 0xffeb goto +0x95
   36: r0 += r5
   37: r6 = r0
   38: r6 += 0x14
   39: if r6 > r2 goto +0x91
   40: w6 = *(u8 *)(r0 + 0x0)
   41: w6 &= 0xf
   42: if w6 s< 0x5 goto +0x8e
   43: w6 = *(u8 *)(r0 + 0x0)
   44: w6 s>>= 0x4
   45: *(u8 *)(r3 + 0x1f) = w6
   46: w6 = *(u8 *)(r0 + 0x9)
   47: *(u8 *)(r3 + 0x20) = w6
   48: w6 = *(u8 *)(r0 + 0x8)
   49: *(u8 *)(r3 + 0x21) = w6
   50: w6 = *(u16 *)(r0 + 0x2)
   51: r6 = be16 r6
   52: *(u16 *)(r3 + 0x1c) = w6
   53: w6 = *(u32 *)(r0 + 0xc)
   54: r6 = be32 r6
   55: *(u32 *)(r3 + 0x0) = w6
   56: w6 = *(u32 *)(r0 + 0x10)
   57: r6 = be32 r6
   58: *(u32 *)(r3 + 0x4) = w6
   59: w0 = *(u8 *)(r0 + 0x0)
   60: w0 &= 0xf
   61: w0 *= 0x4
   62: w5 += w0
   63: goto +0x18
   64: if w4 != 0x86dd goto +0x78
   65: r4 = r1
   66: if w5 > 0xffd7 goto +0x76
   67: r4 += r5
   68: r0 = r4
   69: r0 += 0x28
   70: if r0 > r2 goto +0x72
   71: w0 = *(u8 *)(r4 + 0x0)
   72: w0 s>>= 0x4
   73: *(u8 *)(r3 + 0x1f) = w0
   74: w0 = *(u8 *)(r4 + 0x6)
   75: *(u8 *)(r3 + 0x20) = w0
   76: w0 = *(u8 *)(r4 + 0x7)
   77: *(u8 *)(r3 + 0x21) = w0
   78: w0 = *(u16 *)(r4 + 0x4)
   79: r0 = be16 r0
   80: *(u16 *)(r3 + 0x1c) = w0
   81: w0 = *(u32 *)(r4 + 0x14)
   82: r0 = be32 r0
   83: *(u32 *)(r3 + 0x0) = w0
   84: w4 = *(u32 *)(r4 + 0x24)
   85: r4 = be32 r4
   86: *(u32 *)(r3 + 0x4) = w4
   87: w5 += 0x28
   88: w4 = *(u8 *)(r3 + 0x20)
   89: if w4 != 0x6 goto +0x34
   90: if w5 > 0xffeb goto +0x5e
   91: r1 += r5
   92: r4 = r1
   93: r4 += 0x14
   94: if r4 > r2 goto +0x5a
   95: w4 = *(u16 *)(r1 + 0x0)
   96: r4 = be16 r4
   97: *(u16 *)(r3 + 0x16) = w4
   98: w4 = *(u16 *)(r1 + 0x2)
   99: r4 = be16 r4
  100: *(u16 *)(r3 + 0x18) = w4
  101: w4 = *(u32 *)(r1 + 0x4)
  102: r4 = be32 r4
  103: *(u32 *)(r3 + 0x8) = w4
  104: w4 = *(u32 *)(r1 + 0x8)
  105: r4 = be32 r4
  106: *(u32 *)(r3 + 0xc) = w4
  107: w4 = *(u16 *)(r1 + 0xe)
  108: r4 = be16 r4
  109: *(u16 *)(r3 + 0x1a) = w4
  110: w4 = *(u8 *)(r1 + 0xc)
  111: w4 s>>= 0x4
  112: *(u8 *)(r3 + 0x23) = w4
  113: w4 = *(u8 *)(r1 + 0xd)
  114: w4 &= 0x1
  115: w0 = *(u8 *)(r1 + 0xd)
  116: w0 s>>= 0x1
  117: w0 &= 0x1
  118: w0 <<= 0x1
  119: w4 |= w0
  120: w0 = *(u8 *)(r1 + 0xd)
  121: w0 s>>= 0x2
  122: w0 &= 0x1
  123: w0 <<= 0x2
  124: w4 |= w0
  125: w0 = *(u8 *)(r1 + 0xd)
  126: w0 s>>= 0x3
  127: w0 &= 0x1
  128: w0 <<= 0x3
  129: w4 |= w0
  130: w0 = *(u8 *)(r1 + 0xd)
  131: w0 s>>= 0x4
  132: w0 &= 0x1
  133: w0 <<= 0x4
  134: w4 |= w0
  135: w0 = *(u8 *)(r1 + 0xd)
  136: w0 s>>= 0x5
  137: w0 &= 0x1
  138: w0 <<= 0x5
  139: w4 |= w0
  140: *(u8 *)(r3 + 0x22) = w4
  141: goto +0x28
  142: w4 = *(u8 *)(r3 + 0x20)
  143: if w4 != 0x11 goto +0xf
  144: if w5 > 0xfff7 goto +0x28
  145: r1 += r5
  146: r4 = r1
  147: r4 += 0x8
  148: if r4 > r2 goto +0x24
  149: w4 = *(u16 *)(r1 + 0x0)
  150: r4 = be16 r4
  151: *(u16 *)(r3 + 0x16) = w4
  152: w4 = *(u16 *)(r1 + 0x2)
  153: r4 = be16 r4
  154: *(u16 *)(r3 + 0x18) = w4
  155: w4 = *(u16 *)(r1 + 0x4)
  156: r4 = be16 r4
  157: *(u16 *)(r3 + 0x1c) = w4
  158: goto +0x17
  159: w4 = *(u8 *)(r3 + 0x20)
  160: if w4 != 0x1 goto +0xa
  161: if w5 > 0xfff7 goto +0x17
  162: r1 += r5
  163: r4 = r1
  164: r4 += 0x8
  165: if r4 > r2 goto +0x13
  166: w4 = *(u8 *)(r1 + 0x0)
  167: *(u8 *)(r3 + 0x24) = w4
  168: w4 = *(u8 *)(r1 + 0x1)
  169: *(u8 *)(r3 + 0x25) = w4
  170: goto +0xb
  171: w4 = *(u8 *)(r3 + 0x20)
  172: if w4 != 0x3a goto +0xc
  173: if w5 > 0xfff7 goto +0xb
  174: r1 += r5
  175: r4 = r1
  176: r4 += 0x8
  177: if r4 > r2 goto +0x7
  178: w2 = *(u8 *)(r1 + 0x0)
  179: *(u8 *)(r3 + 0x24) = w2
  180: w1 = *(u8 *)(r1 + 0x1)
  181: *(u8 *)(r3 + 0x25) = w1
  182: *(u8 *)(r3 + 0x26) = 0x1
  183: w0 = 0x1
  184: exit
  185: w0 = 0x0
  186: exit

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
