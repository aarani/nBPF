object Nbpf.Compiler.Fixtures.Sequences

Sequences.Push:  ; 79 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x46
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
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

Sequences.Take:  ; 46 slots, stack 24 bytes (0 spilled)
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
   16: if r6 == 0x0 goto +0x1b
   17: if r7 == 0x0 goto +0x1a
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x58
   23: r1 = r0
   24: if r1 == 0x0 goto +0x2
   25: w1 = 0xffff
   26: goto +0x2
   27: w2 = *(u32 *)(r10 - 0x8)
   28: r1 = r2
   29: *(u32 *)(r6 + 0x0) = w1
   30: r1 = map[stack] ll
   32: r2 = r10
   33: r2 += -0x10
   34: call 0x58
   35: r1 = r0
   36: if r1 == 0x0 goto +0x2
   37: w1 = 0xffff
   38: goto +0x2
   39: w2 = *(u32 *)(r10 - 0x10)
   40: r1 = r2
   41: *(u32 *)(r7 + 0x0) = w1
   42: w0 = 0x1
   43: exit
   44: w0 = 0x0
   45: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 30: MapFd stack

Sequences.Look:  ; 46 slots, stack 24 bytes (0 spilled)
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
   16: if r6 == 0x0 goto +0x1b
   17: if r7 == 0x0 goto +0x1a
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x59
   23: r1 = r0
   24: if r1 == 0x0 goto +0x2
   25: w1 = 0xffff
   26: goto +0x2
   27: w2 = *(u32 *)(r10 - 0x8)
   28: r1 = r2
   29: *(u32 *)(r6 + 0x0) = w1
   30: r1 = map[stack] ll
   32: r2 = r10
   33: r2 += -0x10
   34: call 0x59
   35: r1 = r0
   36: if r1 == 0x0 goto +0x2
   37: w1 = 0xffff
   38: goto +0x2
   39: w2 = *(u32 *)(r10 - 0x10)
   40: r1 = r2
   41: *(u32 *)(r7 + 0x0) = w1
   42: w0 = 0x1
   43: exit
   44: w0 = 0x0
   45: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 30: MapFd stack
