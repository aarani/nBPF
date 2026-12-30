object Nbpf.Compiler.Fixtures.SkAssignSteering

SkAssignSteering.Steer:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x0
    1: r3 = -0x1
    2: call SkAssignSteering.Handle
    3: w0 = 0x0
    4: exit
        ; insn 2: Call SkAssignSteering.Handle

SkAssignSteering.SteerWithFlags:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x2
    2: r2 = -0x1
    3: r3 = r2
    4: r2 = r1
    5: r1 = r6
    6: call SkAssignSteering.Handle
    7: r1 = 0x1
    8: r2 = -0x1
    9: r3 = r2
   10: r2 = r1
   11: r1 = r6
   12: call SkAssignSteering.Handle
   13: w0 = 0x0
   14: exit
        ; insn 6: Call SkAssignSteering.Handle
        ; insn 12: Call SkAssignSteering.Handle

SkAssignSteering.SteerToOtherNamespace:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x0
    1: r3 = 0x7
    2: call SkAssignSteering.Handle
    3: w0 = 0x0
    4: exit
        ; insn 2: Call SkAssignSteering.Handle

SkAssignSteering.AssignOnEgress:  ; 71 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: *(u64 *)(r10 - 0x10) = 0x0
    5: *(u32 *)(r10 - 0x8) = 0x0
    6: *(u8 *)(r10 - 0x30) = 0x0
    7: *(u8 *)(r10 - 0x38) = 0x0
    8: w1 = *(u32 *)(r6 + 0x4c)
    9: w2 = *(u32 *)(r6 + 0x50)
   10: r3 = r10
   11: r3 += -0x28
   12: r4 = r10
   13: r4 += -0x30
   14: r5 = r10
   15: r5 += -0x38
   16: call SkAssignSteering.Read
   17: r1 = r0
   18: if w1 == 0x0 goto +0x2
   19: w1 = *(u8 *)(r10 - 0x38)
   20: if w1 == 0x6 goto +0x2
   21: w0 = 0x0
   22: exit
   23: w1 = *(u8 *)(r10 - 0x30)
   24: if w1 != 0x0 goto +0x4
   25: w1 = *(u16 *)(r10 - 0x20)
   26: w1 = w1
   27: r1 = be16 r1
   28: goto +0x4
   29: w2 = *(u16 *)(r10 - 0x8)
   30: w2 = w2
   31: r2 = be16 r2
   32: r1 = r2
   33: if w1 == 0x1bb goto +0x2
   34: w0 = 0x0
   35: exit
   36: w1 = *(u8 *)(r10 - 0x30)
   37: r2 = r1
   38: r1 = r10
   39: r1 += -0x28
   40: r3 = 0x3a99
   41: call SkAssignSteering.ToLoopback
   42: w1 = *(u8 *)(r10 - 0x30)
   43: call SkAssignSteering.Size
   44: r1 = r0
   45: r2 = -0x1
   46: r3 = 0x0
   47: r4 = r2
   48: r5 = r3
   49: r3 = r1
   50: r1 = r6
   51: r2 = r10
   52: r2 += -0x28
   53: call 0x63
   54: r7 = r0
   55: if r7 == 0x0 goto +0xd
   56: r1 = 0x0
   57: r2 = r7
   58: r3 = r1
   59: r1 = r6
   60: call 0x7c
   61: r6 = r0
   62: r1 = r7
   63: call 0x56
   64: r1 = r6
   65: r2 = 0x0
   66: call SkAssignSteering.Count
   67: w0 = 0x0
   68: exit
   69: w0 = 0x0
   70: exit
        ; insn 16: Call SkAssignSteering.Read
        ; insn 41: Call SkAssignSteering.ToLoopback
        ; insn 43: Call SkAssignSteering.Size
        ; insn 66: Call SkAssignSteering.Count

SkAssignSteering.Handle:  ; 165 slots, stack 72 bytes (16 spilled)
    0: *(u64 *)(r10 - 0x40) = r1
    1: *(u64 *)(r10 - 0x48) = r2
    2: r6 = r3
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: *(u8 *)(r10 - 0x30) = 0x0
    9: *(u8 *)(r10 - 0x38) = 0x0
   10: r0 = *(u64 *)(r10 - 0x40)
   11: w1 = *(u32 *)(r0 + 0x4c)
   12: r0 = *(u64 *)(r10 - 0x40)
   13: w2 = *(u32 *)(r0 + 0x50)
   14: r3 = r10
   15: r3 += -0x28
   16: r4 = r10
   17: r4 += -0x30
   18: r5 = r10
   19: r5 += -0x38
   20: call SkAssignSteering.Read
   21: r1 = r0
   22: if w1 != 0x0 goto +0x2
   23: r0 = 0x0
   24: exit
   25: w1 = *(u8 *)(r10 - 0x30)
   26: if w1 != 0x0 goto +0x5
   27: w1 = *(u16 *)(r10 - 0x1e)
   28: w1 = w1
   29: r1 = be16 r1
   30: r9 = r1
   31: goto +0x4
   32: w1 = *(u16 *)(r10 - 0x6)
   33: w1 = w1
   34: r1 = be16 r1
   35: r9 = r1
   36: w1 = *(u8 *)(r10 - 0x38)
   37: if w1 != 0x6 goto +0x40
   38: if w9 != 0x1bb goto +0x3f
   39: w1 = *(u8 *)(r10 - 0x30)
   40: call SkAssignSteering.Size
   41: r1 = r0
   42: r2 = -0x1
   43: r3 = 0x0
   44: r4 = r2
   45: r5 = r3
   46: r3 = r1
   47: r1 = *(u64 *)(r10 - 0x40)
   48: r2 = r10
   49: r2 += -0x28
   50: call 0x63
   51: r7 = r0
   52: if r7 == 0x0 goto +0x10
   53: w1 = *(u32 *)(r7 + 0x48)
   54: if w1 == 0xa goto +0xc
   55: r2 = r7
   56: r1 = *(u64 *)(r10 - 0x40)
   57: r3 = *(u64 *)(r10 - 0x48)
   58: call 0x7c
   59: r8 = r0
   60: r1 = r7
   61: call 0x56
   62: r1 = r8
   63: r2 = 0x1
   64: call SkAssignSteering.Count
   65: r0 = 0x0
   66: exit
   67: r1 = r7
   68: call 0x56
   69: w1 = *(u8 *)(r10 - 0x30)
   70: r2 = r1
   71: r1 = r10
   72: r1 += -0x28
   73: r3 = 0x3a99
   74: call SkAssignSteering.ToLoopback
   75: w1 = *(u8 *)(r10 - 0x30)
   76: call SkAssignSteering.Size
   77: r1 = r0
   78: r2 = 0x0
   79: r3 = r1
   80: r4 = r6
   81: r5 = r2
   82: r1 = *(u64 *)(r10 - 0x40)
   83: r2 = r10
   84: r2 += -0x28
   85: call 0x63
   86: r7 = r0
   87: if r7 == 0x0 goto +0xc
   88: r2 = r7
   89: r1 = *(u64 *)(r10 - 0x40)
   90: r3 = *(u64 *)(r10 - 0x48)
   91: call 0x7c
   92: r8 = r0
   93: r1 = r7
   94: call 0x56
   95: r1 = r8
   96: r2 = 0x0
   97: call SkAssignSteering.Count
   98: r0 = 0x0
   99: exit
  100: r0 = 0x0
  101: exit
  102: w1 = *(u8 *)(r10 - 0x38)
  103: if w1 != 0x11 goto +0x3b
  104: if w9 != 0x35 goto +0x3a
  105: w1 = *(u8 *)(r10 - 0x30)
  106: call SkAssignSteering.Size
  107: r1 = r0
  108: r2 = -0x1
  109: r3 = 0x0
  110: r4 = r2
  111: r5 = r3
  112: r3 = r1
  113: r1 = *(u64 *)(r10 - 0x40)
  114: r2 = r10
  115: r2 += -0x28
  116: call 0x55
  117: r7 = r0
  118: if r7 == 0x0 goto +0xc
  119: r2 = r7
  120: r1 = *(u64 *)(r10 - 0x40)
  121: r3 = *(u64 *)(r10 - 0x48)
  122: call 0x7c
  123: r8 = r0
  124: r1 = r7
  125: call 0x56
  126: r1 = r8
  127: r2 = 0x1
  128: call SkAssignSteering.Count
  129: r0 = 0x0
  130: exit
  131: w1 = *(u8 *)(r10 - 0x30)
  132: r2 = r1
  133: r1 = r10
  134: r1 += -0x28
  135: r3 = 0x3acd
  136: call SkAssignSteering.ToLoopback
  137: w1 = *(u8 *)(r10 - 0x30)
  138: call SkAssignSteering.Size
  139: r1 = r0
  140: r2 = 0x0
  141: r3 = r1
  142: r4 = r6
  143: r5 = r2
  144: r1 = *(u64 *)(r10 - 0x40)
  145: r2 = r10
  146: r2 += -0x28
  147: call 0x55
  148: r6 = r0
  149: if r6 == 0x0 goto +0xb
  150: r2 = r6
  151: r1 = *(u64 *)(r10 - 0x40)
  152: r3 = *(u64 *)(r10 - 0x48)
  153: call 0x7c
  154: r7 = r0
  155: r1 = r6
  156: call 0x56
  157: r1 = r7
  158: r2 = 0x0
  159: call SkAssignSteering.Count
  160: goto +0x2
  161: r0 = 0x0
  162: exit
  163: r0 = 0x0
  164: exit
        ; insn 20: Call SkAssignSteering.Read
        ; insn 40: Call SkAssignSteering.Size
        ; insn 64: Call SkAssignSteering.Count
        ; insn 74: Call SkAssignSteering.ToLoopback
        ; insn 76: Call SkAssignSteering.Size
        ; insn 97: Call SkAssignSteering.Count
        ; insn 106: Call SkAssignSteering.Size
        ; insn 128: Call SkAssignSteering.Count
        ; insn 136: Call SkAssignSteering.ToLoopback
        ; insn 138: Call SkAssignSteering.Size
        ; insn 159: Call SkAssignSteering.Count

SkAssignSteering.Read:  ; 195 slots, stack 88 bytes (0 spilled)
    0: r6 = r3
    1: r3 = r2
    2: r2 = r1
    3: r1 = r5
    4: r7 = r2
    5: r8 = r7
    6: r8 += 0xe
    7: if r8 > r3 goto +0xab
    8: r8 = *(u64 *)(r7 + 0x0)
    9: *(u64 *)(r10 - 0x10) = r8
   10: w8 = *(u32 *)(r7 + 0x8)
   11: *(u32 *)(r10 - 0x8) = w8
   12: w7 = *(u16 *)(r7 + 0xc)
   13: *(u16 *)(r10 - 0x4) = w7
   14: goto +0x2
   15: w0 = 0x0
   16: exit
   17: w7 = *(u16 *)(r10 - 0x4)
   18: w7 = w7
   19: r7 = be16 r7
   20: if w7 != 0x800 goto +0x23
   21: r7 = r2
   22: r7 += 0xe
   23: r8 = r7
   24: r8 += 0x14
   25: if r8 > r3 goto +0x9d
   26: r8 = *(u64 *)(r7 + 0x0)
   27: *(u64 *)(r10 - 0x30) = r8
   28: r8 = *(u64 *)(r7 + 0x8)
   29: *(u64 *)(r10 - 0x28) = r8
   30: w7 = *(u32 *)(r7 + 0x10)
   31: *(u32 *)(r10 - 0x20) = w7
   32: w7 = *(u8 *)(r10 - 0x30)
   33: w7 &= 0xf
   34: w7 = w7
   35: w7 &= 0xff
   36: if w7 == 0x5 goto +0x2
   37: w0 = 0x0
   38: exit
   39: w7 = *(u8 *)(r10 - 0x27)
   40: *(u8 *)(r1 + 0x0) = w7
   41: w7 = *(u32 *)(r10 - 0x24)
   42: w7 = w7
   43: r7 = be32 r7
   44: w7 = w7
   45: r7 = be32 r7
   46: *(u32 *)(r6 + 0x0) = w7
   47: w7 = *(u32 *)(r10 - 0x20)
   48: w7 = w7
   49: r7 = be32 r7
   50: w7 = w7
   51: r7 = be32 r7
   52: *(u32 *)(r6 + 0x4) = w7
   53: w7 = 0xe
   54: w7 += 0x14
   55: goto +0x4c
   56: w8 = *(u16 *)(r10 - 0x4)
   57: w8 = w8
   58: r8 = be16 r8
   59: if w8 != 0x86dd goto +0x75
   60: r8 = r2
   61: r8 += 0xe
   62: r9 = r8
   63: r9 += 0x28
   64: if r9 > r3 goto +0x7a
   65: r9 = *(u64 *)(r8 + 0x0)
   66: *(u64 *)(r10 - 0x58) = r9
   67: r9 = *(u64 *)(r8 + 0x8)
   68: *(u64 *)(r10 - 0x50) = r9
   69: r9 = *(u64 *)(r8 + 0x10)
   70: *(u64 *)(r10 - 0x48) = r9
   71: r9 = *(u64 *)(r8 + 0x18)
   72: *(u64 *)(r10 - 0x40) = r9
   73: r8 = *(u64 *)(r8 + 0x20)
   74: *(u64 *)(r10 - 0x38) = r8
   75: goto +0x2
   76: w0 = 0x0
   77: exit
   78: w8 = *(u8 *)(r10 - 0x52)
   79: *(u8 *)(r1 + 0x0) = w8
   80: *(u8 *)(r4 + 0x0) = 0x1
   81: w8 = *(u32 *)(r10 - 0x50)
   82: w8 = w8
   83: r8 = be32 r8
   84: w8 = w8
   85: r8 = be32 r8
   86: *(u32 *)(r6 + 0x0) = w8
   87: w8 = *(u32 *)(r10 - 0x4c)
   88: w8 = w8
   89: r8 = be32 r8
   90: w8 = w8
   91: r8 = be32 r8
   92: *(u32 *)(r6 + 0x4) = w8
   93: w8 = *(u32 *)(r10 - 0x48)
   94: w8 = w8
   95: r8 = be32 r8
   96: w8 = w8
   97: r8 = be32 r8
   98: *(u32 *)(r6 + 0x8) = w8
   99: w8 = *(u32 *)(r10 - 0x44)
  100: w8 = w8
  101: r8 = be32 r8
  102: w8 = w8
  103: r8 = be32 r8
  104: *(u32 *)(r6 + 0xc) = w8
  105: w8 = *(u32 *)(r10 - 0x40)
  106: w8 = w8
  107: r8 = be32 r8
  108: w8 = w8
  109: r8 = be32 r8
  110: *(u32 *)(r6 + 0x10) = w8
  111: w8 = *(u32 *)(r10 - 0x3c)
  112: w8 = w8
  113: r8 = be32 r8
  114: w8 = w8
  115: r8 = be32 r8
  116: *(u32 *)(r6 + 0x14) = w8
  117: w8 = *(u32 *)(r10 - 0x38)
  118: w8 = w8
  119: r8 = be32 r8
  120: w8 = w8
  121: r8 = be32 r8
  122: *(u32 *)(r6 + 0x18) = w8
  123: w8 = *(u32 *)(r10 - 0x34)
  124: w8 = w8
  125: r8 = be32 r8
  126: w8 = w8
  127: r8 = be32 r8
  128: *(u32 *)(r6 + 0x1c) = w8
  129: w8 = 0xe
  130: w8 += 0x28
  131: r7 = r8
  132: w8 = *(u8 *)(r1 + 0x0)
  133: if w8 == 0x6 goto +0x2
  134: w1 = *(u8 *)(r1 + 0x0)
  135: if w1 != 0x11 goto +0xa
  136: r1 = r2
  137: if w7 > 0xfff7 goto +0x37
  138: w2 = w7
  139: r1 += r2
  140: r2 = r1
  141: r2 += 0x8
  142: if r2 > r3 goto +0x32
  143: r1 = *(u64 *)(r1 + 0x0)
  144: *(u64 *)(r10 - 0x18) = r1
  145: goto +0x2
  146: w0 = 0x0
  147: exit
  148: w1 = *(u8 *)(r4 + 0x0)
  149: if w1 != 0x0 goto +0xd
  150: w1 = *(u16 *)(r10 - 0x18)
  151: w1 = w1
  152: r1 = be16 r1
  153: w1 = w1
  154: r1 = be16 r1
  155: *(u16 *)(r6 + 0x8) = w1
  156: w1 = *(u16 *)(r10 - 0x16)
  157: w1 = w1
  158: r1 = be16 r1
  159: w1 = w1
  160: r1 = be16 r1
  161: *(u16 *)(r6 + 0xa) = w1
  162: goto +0xc
  163: w1 = *(u16 *)(r10 - 0x18)
  164: w1 = w1
  165: r1 = be16 r1
  166: w1 = w1
  167: r1 = be16 r1
  168: *(u16 *)(r6 + 0x20) = w1
  169: w1 = *(u16 *)(r10 - 0x16)
  170: w1 = w1
  171: r1 = be16 r1
  172: w1 = w1
  173: r1 = be16 r1
  174: *(u16 *)(r6 + 0x22) = w1
  175: w0 = 0x1
  176: exit
  177: w0 = 0x0
  178: exit
  179: *(u64 *)(r10 - 0x10) = 0x0
  180: *(u32 *)(r10 - 0x8) = 0x0
  181: *(u16 *)(r10 - 0x4) = 0x0
  182: goto -0xa8
  183: *(u64 *)(r10 - 0x30) = 0x0
  184: *(u64 *)(r10 - 0x28) = 0x0
  185: *(u32 *)(r10 - 0x20) = 0x0
  186: goto -0x96
  187: *(u64 *)(r10 - 0x58) = 0x0
  188: *(u64 *)(r10 - 0x50) = 0x0
  189: *(u64 *)(r10 - 0x48) = 0x0
  190: *(u64 *)(r10 - 0x40) = 0x0
  191: *(u64 *)(r10 - 0x38) = 0x0
  192: goto -0x75
  193: *(u64 *)(r10 - 0x18) = 0x0
  194: goto -0x31

SkAssignSteering.Size:  ; 5 slots, stack 0 bytes (0 spilled)
    0: if w1 != 0x0 goto +0x2
    1: w0 = 0xc
    2: exit
    3: w0 = 0x24
    4: exit

SkAssignSteering.Count:  ; 33 slots, stack 8 bytes (0 spilled)
    0: r7 = r1
    1: r6 = r2
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[counts] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: r1 = r0
    9: if r1 == 0x0 goto +0x15
   10: if r7 != 0x0 goto +0xd
   11: if w6 != 0x0 goto +0x6
   12: r2 = *(u64 *)(r1 + 0x0)
   13: r3 = 0x1
   14: r2 += r3
   15: *(u64 *)(r1 + 0x0) = r2
   16: r0 = 0x0
   17: exit
   18: r2 = *(u64 *)(r1 + 0x8)
   19: r3 = 0x1
   20: r2 += r3
   21: *(u64 *)(r1 + 0x8) = r2
   22: r0 = 0x0
   23: exit
   24: r2 = *(u64 *)(r1 + 0x10)
   25: r3 = 0x1
   26: r2 += r3
   27: *(u64 *)(r1 + 0x10) = r2
   28: *(u64 *)(r1 + 0x18) = r7
   29: r0 = 0x0
   30: exit
   31: r0 = 0x0
   32: exit
        ; insn 3: MapFd counts

SkAssignSteering.ToLoopback:  ; 25 slots, stack 0 bytes (0 spilled)
    0: r0 = r3
    1: r3 = r1
    2: r1 = r2
    3: r2 = r0
    4: if w1 != 0x0 goto +0x9
    5: w1 = 0x7f000001
    6: w1 = w1
    7: r1 = be32 r1
    8: *(u32 *)(r3 + 0x4) = w1
    9: w1 = w2
   10: r1 = be16 r1
   11: *(u16 *)(r3 + 0xa) = w1
   12: r0 = 0x0
   13: exit
   14: *(u64 *)(r3 + 0x10) = 0x0
   15: *(u64 *)(r3 + 0x18) = 0x0
   16: w1 = 0x1
   17: w1 = w1
   18: r1 = be32 r1
   19: *(u32 *)(r3 + 0x1c) = w1
   20: w1 = w2
   21: r1 = be16 r1
   22: *(u16 *)(r3 + 0x22) = w1
   23: r0 = 0x0
   24: exit
