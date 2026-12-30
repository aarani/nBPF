object Nbpf.Compiler.Fixtures.Sequences

Sequences.Push:  ; 79 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r6 = r4
    4: r6 += 0x1
    5: if r6 > r3 goto +0x45
    6: w3 = *(u8 *)(r4 + 0x0)
    7: *(u8 *)(r10 - 0x8) = w3
    8: w1 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r3 = r2
   11: r3 += 0x1
   12: if r3 > r1 goto +0x40
   13: w1 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w1
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: *(u32 *)(r10 - 0x20) = 0x0
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x20
   23: call 0x1
   24: r6 = r0
   25: *(u32 *)(r10 - 0x20) = 0x1
   26: r1 = map[seen] ll
   28: r2 = r10
   29: r2 += -0x20
   30: call 0x1
   31: r7 = r0
   32: if r6 == 0x0 goto +0x28
   33: if r7 == 0x0 goto +0x27
   34: w1 = *(u8 *)(r10 - 0x10)
   35: *(u32 *)(r10 - 0x18) = w1
   36: w1 = *(u8 *)(r10 - 0x8)
   37: if w1 == 0x1 goto +0x3
   38: r1 = 0x0
   39: r8 = r1
   40: goto +0x2
   41: r1 = 0x2
   42: r8 = r1
   43: r3 = r8
   44: r1 = map[queue] ll
   46: r2 = r10
   47: r2 += -0x18
   48: call 0x57
   49: r1 = r0
   50: w2 = 0x1
   51: if r1 == 0x0 goto +0x1
   52: w2 = 0x0
   53: w1 = 0x1
   54: if w2 > 0x0 goto +0x1
   55: w1 = 0x0
   56: *(u32 *)(r6 + 0x0) = w1
   57: r3 = r8
   58: r1 = map[stack] ll
   60: r2 = r10
   61: r2 += -0x18
   62: call 0x57
   63: r1 = r0
   64: w2 = 0x1
   65: if r1 == 0x0 goto +0x1
   66: w2 = 0x0
   67: w1 = 0x1
   68: if w2 > 0x0 goto +0x1
   69: w1 = 0x0
   70: *(u32 *)(r7 + 0x0) = w1
   71: w0 = 0x1
   72: exit
   73: w0 = 0x0
   74: exit
   75: *(u8 *)(r10 - 0x8) = 0x0
   76: goto -0x3d
   77: *(u8 *)(r10 - 0x10) = 0x0
   78: goto -0x3f
        ; insn 19: MapFd seen
        ; insn 26: MapFd seen
        ; insn 44: MapFd queue
        ; insn 58: MapFd stack

Sequences.Take:  ; 56 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u32 *)(r10 - 0x18) = 0x2
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x18
    7: call 0x1
    8: r6 = r0
    9: *(u32 *)(r10 - 0x18) = 0x3
   10: r1 = map[seen] ll
   12: r2 = r10
   13: r2 += -0x18
   14: call 0x1
   15: r7 = r0
   16: if r6 == 0x0 goto +0x25
   17: if r7 == 0x0 goto +0x24
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x58
   23: r1 = r0
   24: w2 = 0x1
   25: if r1 == 0x0 goto +0x1
   26: w2 = 0x0
   27: if w2 != 0x0 goto +0x1
   28: *(u32 *)(r10 - 0x8) = 0x0
   29: if w2 != 0x0 goto +0x2
   30: w1 = 0xffff
   31: goto +0x2
   32: w2 = *(u32 *)(r10 - 0x8)
   33: r1 = r2
   34: *(u32 *)(r6 + 0x0) = w1
   35: r1 = map[stack] ll
   37: r2 = r10
   38: r2 += -0x10
   39: call 0x58
   40: r1 = r0
   41: w2 = 0x1
   42: if r1 == 0x0 goto +0x1
   43: w2 = 0x0
   44: if w2 != 0x0 goto +0x1
   45: *(u32 *)(r10 - 0x10) = 0x0
   46: if w2 != 0x0 goto +0x2
   47: w1 = 0xffff
   48: goto +0x2
   49: w2 = *(u32 *)(r10 - 0x10)
   50: r1 = r2
   51: *(u32 *)(r7 + 0x0) = w1
   52: w0 = 0x1
   53: exit
   54: w0 = 0x0
   55: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 35: MapFd stack

Sequences.Look:  ; 56 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u32 *)(r10 - 0x18) = 0x4
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x18
    7: call 0x1
    8: r6 = r0
    9: *(u32 *)(r10 - 0x18) = 0x5
   10: r1 = map[seen] ll
   12: r2 = r10
   13: r2 += -0x18
   14: call 0x1
   15: r7 = r0
   16: if r6 == 0x0 goto +0x25
   17: if r7 == 0x0 goto +0x24
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x59
   23: r1 = r0
   24: w2 = 0x1
   25: if r1 == 0x0 goto +0x1
   26: w2 = 0x0
   27: if w2 != 0x0 goto +0x1
   28: *(u32 *)(r10 - 0x8) = 0x0
   29: if w2 != 0x0 goto +0x2
   30: w1 = 0xffff
   31: goto +0x2
   32: w2 = *(u32 *)(r10 - 0x8)
   33: r1 = r2
   34: *(u32 *)(r6 + 0x0) = w1
   35: r1 = map[stack] ll
   37: r2 = r10
   38: r2 += -0x10
   39: call 0x59
   40: r1 = r0
   41: w2 = 0x1
   42: if r1 == 0x0 goto +0x1
   43: w2 = 0x0
   44: if w2 != 0x0 goto +0x1
   45: *(u32 *)(r10 - 0x10) = 0x0
   46: if w2 != 0x0 goto +0x2
   47: w1 = 0xffff
   48: goto +0x2
   49: w2 = *(u32 *)(r10 - 0x10)
   50: r1 = r2
   51: *(u32 *)(r7 + 0x0) = w1
   52: w0 = 0x1
   53: exit
   54: w0 = 0x0
   55: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 35: MapFd stack
