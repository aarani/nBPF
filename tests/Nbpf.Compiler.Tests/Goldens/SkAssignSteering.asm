object Nbpf.Compiler.Fixtures.SkAssignSteering

SkAssignSteering.Steer:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x0
    1: r3 = -0x1
    2: call SkAssignSteering.Handle
    3: w0 = 0x0
    4: exit
        ; insn 2: Call SkAssignSteering.Handle

SkAssignSteering.SteerWithFlags:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: r2 = 0x2
    3: r3 = -0x1
    4: call SkAssignSteering.Handle
    5: r1 = r6
    6: r2 = 0x1
    7: r3 = -0x1
    8: call SkAssignSteering.Handle
    9: w0 = 0x0
   10: exit
        ; insn 4: Call SkAssignSteering.Handle
        ; insn 8: Call SkAssignSteering.Handle

SkAssignSteering.SteerToOtherNamespace:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x0
    1: r3 = 0x7
    2: call SkAssignSteering.Handle
    3: w0 = 0x0
    4: exit
        ; insn 2: Call SkAssignSteering.Handle

SkAssignSteering.AssignOnEgress:  ; 56 slots, stack 56 bytes (0 spilled)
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
   17: if w0 == 0x0 goto +0x24
   18: w1 = *(u8 *)(r10 - 0x38)
   19: if w1 != 0x6 goto +0x22
   20: w1 = *(u8 *)(r10 - 0x30)
   21: if w1 != 0x0 goto +0x3
   22: w1 = *(u16 *)(r10 - 0x20)
   23: r1 = be16 r1
   24: goto +0x2
   25: w1 = *(u16 *)(r10 - 0x8)
   26: r1 = be16 r1
   27: if w1 != 0x1bb goto +0x1a
   28: w2 = *(u8 *)(r10 - 0x30)
   29: r1 = r10
   30: r1 += -0x28
   31: r3 = 0x3a99
   32: call SkAssignSteering.ToLoopback
   33: w1 = *(u8 *)(r10 - 0x30)
   34: call SkAssignSteering.Size
   35: r1 = r6
   36: r3 = r0
   37: r2 = r10
   38: r2 += -0x28
   39: r4 = -0x1
   40: r5 = 0x0
   41: call 0x63
   42: r7 = r0
   43: if r7 == 0x0 goto +0xa
   44: r1 = r6
   45: r2 = r7
   46: r3 = 0x0
   47: call 0x7c
   48: r6 = r0
   49: r1 = r7
   50: call 0x56
   51: r1 = r6
   52: r2 = 0x0
   53: call SkAssignSteering.Count
   54: w0 = 0x0
   55: exit
        ; insn 16: Call SkAssignSteering.Read
        ; insn 32: Call SkAssignSteering.ToLoopback
        ; insn 34: Call SkAssignSteering.Size
        ; insn 53: Call SkAssignSteering.Count

SkAssignSteering.Handle:  ; 138 slots, stack 72 bytes (16 spilled)
    0: *(u64 *)(r10 - 0x40) = r3
    1: r7 = r1
    2: r8 = r2
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: *(u8 *)(r10 - 0x30) = 0x0
    9: *(u8 *)(r10 - 0x38) = 0x0
   10: w1 = *(u32 *)(r7 + 0x4c)
   11: w2 = *(u32 *)(r7 + 0x50)
   12: r3 = r10
   13: r3 += -0x28
   14: r4 = r10
   15: r4 += -0x30
   16: r5 = r10
   17: r5 += -0x38
   18: call SkAssignSteering.Read
   19: if w0 == 0x0 goto +0x74
   20: w1 = *(u8 *)(r10 - 0x30)
   21: if w1 != 0x0 goto +0x3
   22: w9 = *(u16 *)(r10 - 0x1e)
   23: r9 = be16 r9
   24: goto +0x2
   25: w9 = *(u16 *)(r10 - 0x6)
   26: r9 = be16 r9
   27: w1 = *(u8 *)(r10 - 0x38)
   28: if w1 != 0x6 goto +0x37
   29: if w9 != 0x1bb goto +0x36
   30: w1 = *(u8 *)(r10 - 0x30)
   31: call SkAssignSteering.Size
   32: r1 = r7
   33: r3 = r0
   34: r2 = r10
   35: r2 += -0x28
   36: r4 = -0x1
   37: r5 = 0x0
   38: call 0x63
   39: r6 = r0
   40: if r6 == 0x0 goto +0xf
   41: w1 = *(u32 *)(r6 + 0x48)
   42: if w1 == 0xa goto +0xb
   43: r1 = r7
   44: r2 = r6
   45: r3 = r8
   46: call 0x7c
   47: *(u64 *)(r10 - 0x48) = r0
   48: r1 = r6
   49: call 0x56
   50: r1 = *(u64 *)(r10 - 0x48)
   51: r2 = 0x1
   52: call SkAssignSteering.Count
   53: goto +0x52
   54: r1 = r6
   55: call 0x56
   56: w2 = *(u8 *)(r10 - 0x30)
   57: r1 = r10
   58: r1 += -0x28
   59: r3 = 0x3a99
   60: call SkAssignSteering.ToLoopback
   61: w1 = *(u8 *)(r10 - 0x30)
   62: call SkAssignSteering.Size
   63: r1 = r0
   64: r3 = r1
   65: r1 = r7
   66: r2 = r10
   67: r2 += -0x28
   68: r4 = *(u64 *)(r10 - 0x40)
   69: r5 = 0x0
   70: call 0x63
   71: r6 = r0
   72: if r6 == 0x0 goto +0x3f
   73: r1 = r7
   74: r2 = r6
   75: r3 = r8
   76: call 0x7c
   77: *(u64 *)(r10 - 0x48) = r0
   78: r1 = r6
   79: call 0x56
   80: r1 = *(u64 *)(r10 - 0x48)
   81: r2 = 0x0
   82: call SkAssignSteering.Count
   83: goto +0x34
   84: w1 = *(u8 *)(r10 - 0x38)
   85: if w1 != 0x11 goto +0x32
   86: if w9 != 0x35 goto +0x31
   87: w1 = *(u8 *)(r10 - 0x30)
   88: call SkAssignSteering.Size
   89: r1 = r7
   90: r3 = r0
   91: r2 = r10
   92: r2 += -0x28
   93: r4 = -0x1
   94: r5 = 0x0
   95: call 0x55
   96: r6 = r0
   97: if r6 == 0x0 goto +0xb
   98: r1 = r7
   99: r2 = r6
  100: r3 = r8
  101: call 0x7c
  102: r9 = r0
  103: r1 = r6
  104: call 0x56
  105: r1 = r9
  106: r2 = 0x1
  107: call SkAssignSteering.Count
  108: goto +0x1b
  109: w2 = *(u8 *)(r10 - 0x30)
  110: r1 = r10
  111: r1 += -0x28
  112: r3 = 0x3acd
  113: call SkAssignSteering.ToLoopback
  114: w1 = *(u8 *)(r10 - 0x30)
  115: call SkAssignSteering.Size
  116: r1 = r0
  117: r3 = r1
  118: r1 = r7
  119: r2 = r10
  120: r2 += -0x28
  121: r4 = *(u64 *)(r10 - 0x40)
  122: r5 = 0x0
  123: call 0x55
  124: r6 = r0
  125: if r6 == 0x0 goto +0xa
  126: r1 = r7
  127: r2 = r6
  128: r3 = r8
  129: call 0x7c
  130: r7 = r0
  131: r1 = r6
  132: call 0x56
  133: r1 = r7
  134: r2 = 0x0
  135: call SkAssignSteering.Count
  136: r0 = 0x0
  137: exit
        ; insn 18: Call SkAssignSteering.Read
        ; insn 31: Call SkAssignSteering.Size
        ; insn 52: Call SkAssignSteering.Count
        ; insn 60: Call SkAssignSteering.ToLoopback
        ; insn 62: Call SkAssignSteering.Size
        ; insn 82: Call SkAssignSteering.Count
        ; insn 88: Call SkAssignSteering.Size
        ; insn 107: Call SkAssignSteering.Count
        ; insn 113: Call SkAssignSteering.ToLoopback
        ; insn 115: Call SkAssignSteering.Size
        ; insn 135: Call SkAssignSteering.Count

SkAssignSteering.Read:  ; 67 slots, stack 0 bytes (0 spilled)
    0: r0 = r1
    1: r0 += 0xe
    2: if r0 > r2 goto +0x3e
    3: w0 = *(u16 *)(r1 + 0xc)
    4: if w0 != 0x8 goto +0xe
    5: r0 = r1
    6: r0 += 0x22
    7: if r0 > r2 goto +0x39
    8: w0 = *(u8 *)(r1 + 0xe)
    9: w0 &= 0xf
   10: if w0 != 0x5 goto +0x36
   11: w0 = *(u8 *)(r1 + 0x17)
   12: *(u8 *)(r5 + 0x0) = w0
   13: w0 = *(u32 *)(r1 + 0x1a)
   14: *(u32 *)(r3 + 0x0) = w0
   15: w0 = *(u32 *)(r1 + 0x1e)
   16: *(u32 *)(r3 + 0x4) = w0
   17: w0 = 0x22
   18: goto +0x19
   19: w6 = *(u16 *)(r1 + 0xc)
   20: if w6 != 0xdd86 goto +0x2c
   21: r6 = r1
   22: r6 += 0x36
   23: if r6 > r2 goto +0x29
   24: w6 = *(u8 *)(r1 + 0x14)
   25: *(u8 *)(r5 + 0x0) = w6
   26: *(u8 *)(r4 + 0x0) = 0x1
   27: w6 = *(u32 *)(r1 + 0x16)
   28: *(u32 *)(r3 + 0x0) = w6
   29: w6 = *(u32 *)(r1 + 0x1a)
   30: *(u32 *)(r3 + 0x4) = w6
   31: w6 = *(u32 *)(r1 + 0x1e)
   32: *(u32 *)(r3 + 0x8) = w6
   33: w6 = *(u32 *)(r1 + 0x22)
   34: *(u32 *)(r3 + 0xc) = w6
   35: w6 = *(u32 *)(r1 + 0x26)
   36: *(u32 *)(r3 + 0x10) = w6
   37: w6 = *(u32 *)(r1 + 0x2a)
   38: *(u32 *)(r3 + 0x14) = w6
   39: w6 = *(u32 *)(r1 + 0x2e)
   40: *(u32 *)(r3 + 0x18) = w6
   41: w6 = *(u32 *)(r1 + 0x32)
   42: *(u32 *)(r3 + 0x1c) = w6
   43: w0 = 0x36
   44: w6 = *(u8 *)(r5 + 0x0)
   45: if w6 == 0x6 goto +0x2
   46: w5 = *(u8 *)(r5 + 0x0)
   47: if w5 != 0x11 goto +0x11
   48: r1 += r0
   49: r5 = r1
   50: r5 += 0x8
   51: if r5 > r2 goto +0xd
   52: w2 = *(u8 *)(r4 + 0x0)
   53: if w2 != 0x0 goto +0x5
   54: w2 = *(u16 *)(r1 + 0x0)
   55: *(u16 *)(r3 + 0x8) = w2
   56: w2 = *(u16 *)(r1 + 0x2)
   57: *(u16 *)(r3 + 0xa) = w2
   58: goto +0x4
   59: w2 = *(u16 *)(r1 + 0x0)
   60: *(u16 *)(r3 + 0x20) = w2
   61: w1 = *(u16 *)(r1 + 0x2)
   62: *(u16 *)(r3 + 0x22) = w1
   63: w0 = 0x1
   64: exit
   65: w0 = 0x0
   66: exit

SkAssignSteering.Size:  ; 5 slots, stack 0 bytes (0 spilled)
    0: if w1 != 0x0 goto +0x2
    1: w0 = 0xc
    2: exit
    3: w0 = 0x24
    4: exit

SkAssignSteering.Count:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r7 = r1
    1: r6 = r2
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[counts] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0xe
    9: if r7 != 0x0 goto +0x9
   10: if w6 != 0x0 goto +0x4
   11: r1 = *(u64 *)(r0 + 0x0)
   12: r1 += 0x1
   13: *(u64 *)(r0 + 0x0) = r1
   14: goto +0x8
   15: r1 = *(u64 *)(r0 + 0x8)
   16: r1 += 0x1
   17: *(u64 *)(r0 + 0x8) = r1
   18: goto +0x4
   19: r1 = *(u64 *)(r0 + 0x10)
   20: r1 += 0x1
   21: *(u64 *)(r0 + 0x10) = r1
   22: *(u64 *)(r0 + 0x18) = r7
   23: r0 = 0x0
   24: exit
        ; insn 3: MapFd counts

SkAssignSteering.ToLoopback:  ; 13 slots, stack 0 bytes (0 spilled)
    0: if w2 != 0x0 goto +0x5
    1: *(u32 *)(r1 + 0x4) = 0x100007f
    2: r3 = be16 r3
    3: *(u16 *)(r1 + 0xa) = w3
    4: r0 = 0x0
    5: exit
    6: *(u64 *)(r1 + 0x10) = 0x0
    7: *(u64 *)(r1 + 0x18) = 0x0
    8: *(u32 *)(r1 + 0x1c) = 0x1000000
    9: r3 = be16 r3
   10: *(u16 *)(r1 + 0x22) = w3
   11: r0 = 0x0
   12: exit
