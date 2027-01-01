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

SkAssignSteering.AssignOnEgress:  ; 55 slots, stack 56 bytes (0 spilled)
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
   17: if w0 == 0x0 goto +0x23
   18: w1 = *(u8 *)(r10 - 0x38)
   19: if w1 != 0x6 goto +0x21
   20: w2 = *(u8 *)(r10 - 0x30)
   21: if w2 != 0x0 goto +0x3
   22: w1 = *(u16 *)(r10 - 0x20)
   23: r1 = be16 r1
   24: goto +0x2
   25: w1 = *(u16 *)(r10 - 0x8)
   26: r1 = be16 r1
   27: if w1 != 0x1bb goto +0x19
   28: r1 = r10
   29: r1 += -0x28
   30: r3 = 0x3a99
   31: call SkAssignSteering.ToLoopback
   32: w1 = *(u8 *)(r10 - 0x30)
   33: call SkAssignSteering.Size
   34: r1 = r6
   35: r3 = r0
   36: r2 = r10
   37: r2 += -0x28
   38: r4 = -0x1
   39: r5 = 0x0
   40: call 0x63
   41: r7 = r0
   42: if r7 == 0x0 goto +0xa
   43: r1 = r6
   44: r2 = r7
   45: r3 = 0x0
   46: call 0x7c
   47: r6 = r0
   48: r1 = r7
   49: call 0x56
   50: r1 = r6
   51: r2 = 0x0
   52: call SkAssignSteering.Count
   53: w0 = 0x0
   54: exit
        ; insn 16: Call SkAssignSteering.Read
        ; insn 31: Call SkAssignSteering.ToLoopback
        ; insn 33: Call SkAssignSteering.Size
        ; insn 52: Call SkAssignSteering.Count

SkAssignSteering.Handle:  ; 137 slots, stack 72 bytes (16 spilled)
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
   19: if w0 == 0x0 goto +0x73
   20: w1 = *(u8 *)(r10 - 0x30)
   21: if w1 != 0x0 goto +0x3
   22: w9 = *(u16 *)(r10 - 0x1e)
   23: r9 = be16 r9
   24: goto +0x2
   25: w9 = *(u16 *)(r10 - 0x6)
   26: r9 = be16 r9
   27: w2 = *(u8 *)(r10 - 0x38)
   28: if w2 != 0x6 goto +0x36
   29: if w9 != 0x1bb goto +0x35
   30: call SkAssignSteering.Size
   31: r1 = r7
   32: r3 = r0
   33: r2 = r10
   34: r2 += -0x28
   35: r4 = -0x1
   36: r5 = 0x0
   37: call 0x63
   38: r6 = r0
   39: if r6 == 0x0 goto +0xf
   40: w1 = *(u32 *)(r6 + 0x48)
   41: if w1 == 0xa goto +0xb
   42: r1 = r7
   43: r2 = r6
   44: r3 = r8
   45: call 0x7c
   46: *(u64 *)(r10 - 0x48) = r0
   47: r1 = r6
   48: call 0x56
   49: r1 = *(u64 *)(r10 - 0x48)
   50: r2 = 0x1
   51: call SkAssignSteering.Count
   52: goto +0x52
   53: r1 = r6
   54: call 0x56
   55: w2 = *(u8 *)(r10 - 0x30)
   56: r1 = r10
   57: r1 += -0x28
   58: r3 = 0x3a99
   59: call SkAssignSteering.ToLoopback
   60: w1 = *(u8 *)(r10 - 0x30)
   61: call SkAssignSteering.Size
   62: r1 = r0
   63: r3 = r1
   64: r1 = r7
   65: r2 = r10
   66: r2 += -0x28
   67: r4 = *(u64 *)(r10 - 0x40)
   68: r5 = 0x0
   69: call 0x63
   70: r6 = r0
   71: if r6 == 0x0 goto +0x3f
   72: r1 = r7
   73: r2 = r6
   74: r3 = r8
   75: call 0x7c
   76: *(u64 *)(r10 - 0x48) = r0
   77: r1 = r6
   78: call 0x56
   79: r1 = *(u64 *)(r10 - 0x48)
   80: r2 = 0x0
   81: call SkAssignSteering.Count
   82: goto +0x34
   83: w1 = *(u8 *)(r10 - 0x38)
   84: if w1 != 0x11 goto +0x32
   85: if w9 != 0x35 goto +0x31
   86: w1 = *(u8 *)(r10 - 0x30)
   87: call SkAssignSteering.Size
   88: r1 = r7
   89: r3 = r0
   90: r2 = r10
   91: r2 += -0x28
   92: r4 = -0x1
   93: r5 = 0x0
   94: call 0x55
   95: r6 = r0
   96: if r6 == 0x0 goto +0xb
   97: r1 = r7
   98: r2 = r6
   99: r3 = r8
  100: call 0x7c
  101: r9 = r0
  102: r1 = r6
  103: call 0x56
  104: r1 = r9
  105: r2 = 0x1
  106: call SkAssignSteering.Count
  107: goto +0x1b
  108: w2 = *(u8 *)(r10 - 0x30)
  109: r1 = r10
  110: r1 += -0x28
  111: r3 = 0x3acd
  112: call SkAssignSteering.ToLoopback
  113: w1 = *(u8 *)(r10 - 0x30)
  114: call SkAssignSteering.Size
  115: r1 = r0
  116: r3 = r1
  117: r1 = r7
  118: r2 = r10
  119: r2 += -0x28
  120: r4 = *(u64 *)(r10 - 0x40)
  121: r5 = 0x0
  122: call 0x55
  123: r6 = r0
  124: if r6 == 0x0 goto +0xa
  125: r1 = r7
  126: r2 = r6
  127: r3 = r8
  128: call 0x7c
  129: r7 = r0
  130: r1 = r6
  131: call 0x56
  132: r1 = r7
  133: r2 = 0x0
  134: call SkAssignSteering.Count
  135: r0 = 0x0
  136: exit
        ; insn 18: Call SkAssignSteering.Read
        ; insn 30: Call SkAssignSteering.Size
        ; insn 51: Call SkAssignSteering.Count
        ; insn 59: Call SkAssignSteering.ToLoopback
        ; insn 61: Call SkAssignSteering.Size
        ; insn 81: Call SkAssignSteering.Count
        ; insn 87: Call SkAssignSteering.Size
        ; insn 106: Call SkAssignSteering.Count
        ; insn 112: Call SkAssignSteering.ToLoopback
        ; insn 114: Call SkAssignSteering.Size
        ; insn 134: Call SkAssignSteering.Count

SkAssignSteering.Read:  ; 65 slots, stack 0 bytes (0 spilled)
    0: r0 = r1
    1: r0 += 0xe
    2: if r0 > r2 goto +0x3c
    3: w0 = *(u16 *)(r1 + 0xc)
    4: if w0 != 0x8 goto +0xe
    5: r6 = r1
    6: r6 += 0x22
    7: if r6 > r2 goto +0x37
    8: w6 = *(u8 *)(r1 + 0xe)
    9: w6 &= 0xf
   10: if w6 != 0x5 goto +0x34
   11: w6 = *(u8 *)(r1 + 0x17)
   12: *(u8 *)(r5 + 0x0) = w6
   13: w6 = *(u32 *)(r1 + 0x1a)
   14: *(u32 *)(r3 + 0x0) = w6
   15: w6 = *(u32 *)(r1 + 0x1e)
   16: *(u32 *)(r3 + 0x4) = w6
   17: w6 = 0x22
   18: goto +0x18
   19: if w0 != 0xdd86 goto +0x2b
   20: r0 = r1
   21: r0 += 0x36
   22: if r0 > r2 goto +0x28
   23: w0 = *(u8 *)(r1 + 0x14)
   24: *(u8 *)(r5 + 0x0) = w0
   25: *(u8 *)(r4 + 0x0) = 0x1
   26: w0 = *(u32 *)(r1 + 0x16)
   27: *(u32 *)(r3 + 0x0) = w0
   28: w0 = *(u32 *)(r1 + 0x1a)
   29: *(u32 *)(r3 + 0x4) = w0
   30: w0 = *(u32 *)(r1 + 0x1e)
   31: *(u32 *)(r3 + 0x8) = w0
   32: w0 = *(u32 *)(r1 + 0x22)
   33: *(u32 *)(r3 + 0xc) = w0
   34: w0 = *(u32 *)(r1 + 0x26)
   35: *(u32 *)(r3 + 0x10) = w0
   36: w0 = *(u32 *)(r1 + 0x2a)
   37: *(u32 *)(r3 + 0x14) = w0
   38: w0 = *(u32 *)(r1 + 0x2e)
   39: *(u32 *)(r3 + 0x18) = w0
   40: w0 = *(u32 *)(r1 + 0x32)
   41: *(u32 *)(r3 + 0x1c) = w0
   42: w6 = 0x36
   43: w5 = *(u8 *)(r5 + 0x0)
   44: if w5 == 0x6 goto +0x1
   45: if w5 != 0x11 goto +0x11
   46: r1 += r6
   47: r5 = r1
   48: r5 += 0x8
   49: if r5 > r2 goto +0xd
   50: w2 = *(u8 *)(r4 + 0x0)
   51: if w2 != 0x0 goto +0x5
   52: w2 = *(u16 *)(r1 + 0x0)
   53: *(u16 *)(r3 + 0x8) = w2
   54: w2 = *(u16 *)(r1 + 0x2)
   55: *(u16 *)(r3 + 0xa) = w2
   56: goto +0x4
   57: w2 = *(u16 *)(r1 + 0x0)
   58: *(u16 *)(r3 + 0x20) = w2
   59: w1 = *(u16 *)(r1 + 0x2)
   60: *(u16 *)(r3 + 0x22) = w1
   61: w0 = 0x1
   62: exit
   63: w0 = 0x0
   64: exit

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
