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

SkAssignSteering.Read:  ; 147 slots, stack 0 bytes (0 spilled)
    0: r6 = r3
    1: r3 = r2
    2: r2 = r1
    3: r1 = r5
    4: r7 = r2
    5: r7 += 0xe
    6: if r7 <= r3 goto +0x2
    7: w0 = 0x0
    8: exit
    9: w7 = *(u16 *)(r2 + 0xc)
   10: w7 = w7
   11: r7 = be16 r7
   12: if w7 != 0x800 goto +0x1b
   13: r7 = r2
   14: r7 += 0x22
   15: if r7 > r3 goto +0x5
   16: w7 = *(u8 *)(r2 + 0xe)
   17: w7 &= 0xf
   18: w7 = w7
   19: w7 &= 0xff
   20: if w7 == 0x5 goto +0x2
   21: w0 = 0x0
   22: exit
   23: w7 = *(u8 *)(r2 + 0x17)
   24: *(u8 *)(r1 + 0x0) = w7
   25: w7 = *(u32 *)(r2 + 0x1a)
   26: w7 = w7
   27: r7 = be32 r7
   28: w7 = w7
   29: r7 = be32 r7
   30: *(u32 *)(r6 + 0x0) = w7
   31: w7 = *(u32 *)(r2 + 0x1e)
   32: w7 = w7
   33: r7 = be32 r7
   34: w7 = w7
   35: r7 = be32 r7
   36: *(u32 *)(r6 + 0x4) = w7
   37: w7 = 0xe
   38: w7 += 0x14
   39: goto +0x3f
   40: w8 = *(u16 *)(r2 + 0xc)
   41: w8 = w8
   42: r8 = be16 r8
   43: if w8 != 0x86dd goto +0x65
   44: r8 = r2
   45: r8 += 0x36
   46: if r8 <= r3 goto +0x2
   47: w0 = 0x0
   48: exit
   49: w8 = *(u8 *)(r2 + 0x14)
   50: *(u8 *)(r1 + 0x0) = w8
   51: *(u8 *)(r4 + 0x0) = 0x1
   52: w8 = *(u32 *)(r2 + 0x16)
   53: w8 = w8
   54: r8 = be32 r8
   55: w8 = w8
   56: r8 = be32 r8
   57: *(u32 *)(r6 + 0x0) = w8
   58: w8 = *(u32 *)(r2 + 0x1a)
   59: w8 = w8
   60: r8 = be32 r8
   61: w8 = w8
   62: r8 = be32 r8
   63: *(u32 *)(r6 + 0x4) = w8
   64: w8 = *(u32 *)(r2 + 0x1e)
   65: w8 = w8
   66: r8 = be32 r8
   67: w8 = w8
   68: r8 = be32 r8
   69: *(u32 *)(r6 + 0x8) = w8
   70: w8 = *(u32 *)(r2 + 0x22)
   71: w8 = w8
   72: r8 = be32 r8
   73: w8 = w8
   74: r8 = be32 r8
   75: *(u32 *)(r6 + 0xc) = w8
   76: w8 = *(u32 *)(r2 + 0x26)
   77: w8 = w8
   78: r8 = be32 r8
   79: w8 = w8
   80: r8 = be32 r8
   81: *(u32 *)(r6 + 0x10) = w8
   82: w8 = *(u32 *)(r2 + 0x2a)
   83: w8 = w8
   84: r8 = be32 r8
   85: w8 = w8
   86: r8 = be32 r8
   87: *(u32 *)(r6 + 0x14) = w8
   88: w8 = *(u32 *)(r2 + 0x2e)
   89: w8 = w8
   90: r8 = be32 r8
   91: w8 = w8
   92: r8 = be32 r8
   93: *(u32 *)(r6 + 0x18) = w8
   94: w8 = *(u32 *)(r2 + 0x32)
   95: w8 = w8
   96: r8 = be32 r8
   97: w8 = w8
   98: r8 = be32 r8
   99: *(u32 *)(r6 + 0x1c) = w8
  100: w8 = 0xe
  101: w8 += 0x28
  102: r7 = r8
  103: w8 = *(u8 *)(r1 + 0x0)
  104: if w8 == 0x6 goto +0x2
  105: w1 = *(u8 *)(r1 + 0x0)
  106: if w1 != 0x11 goto +0x7
  107: r1 = r2
  108: if w7 > 0xfff7 goto +0x5
  109: w2 = w7
  110: r1 += r2
  111: r2 = r1
  112: r2 += 0x8
  113: if r2 <= r3 goto +0x2
  114: w0 = 0x0
  115: exit
  116: w2 = *(u8 *)(r4 + 0x0)
  117: if w2 != 0x0 goto +0xd
  118: w2 = *(u16 *)(r1 + 0x0)
  119: w2 = w2
  120: r2 = be16 r2
  121: w2 = w2
  122: r2 = be16 r2
  123: *(u16 *)(r6 + 0x8) = w2
  124: w2 = *(u16 *)(r1 + 0x2)
  125: w2 = w2
  126: r2 = be16 r2
  127: w2 = w2
  128: r2 = be16 r2
  129: *(u16 *)(r6 + 0xa) = w2
  130: goto +0xc
  131: w2 = *(u16 *)(r1 + 0x0)
  132: w2 = w2
  133: r2 = be16 r2
  134: w2 = w2
  135: r2 = be16 r2
  136: *(u16 *)(r6 + 0x20) = w2
  137: w1 = *(u16 *)(r1 + 0x2)
  138: w1 = w1
  139: r1 = be16 r1
  140: w1 = w1
  141: r1 = be16 r1
  142: *(u16 *)(r6 + 0x22) = w1
  143: w0 = 0x1
  144: exit
  145: w0 = 0x0
  146: exit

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
