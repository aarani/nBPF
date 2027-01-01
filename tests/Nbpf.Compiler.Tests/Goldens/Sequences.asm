object Nbpf.Compiler.Fixtures.Sequences

Sequences.Push:  ; 64 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r2 = r6
    7: r2 += 0x2
    8: if r2 <= r1 goto +0x2
    9: w0 = 0x2
   10: exit
   11: *(u32 *)(r10 - 0x10) = 0x0
   12: r1 = map[seen] ll
   14: r2 = r10
   15: r2 += -0x10
   16: call 0x1
   17: r7 = r0
   18: *(u32 *)(r10 - 0x10) = 0x1
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x10
   23: call 0x1
   24: r8 = r0
   25: if r7 == 0x0 goto +0x24
   26: if r8 == 0x0 goto +0x23
   27: w1 = *(u8 *)(r6 + 0x1)
   28: *(u32 *)(r10 - 0x8) = w1
   29: w1 = *(u8 *)(r6 + 0x0)
   30: if w1 == 0x1 goto +0x2
   31: r6 = 0x0
   32: goto +0x1
   33: r6 = 0x2
   34: r3 = r6
   35: r1 = map[queue] ll
   37: r2 = r10
   38: r2 += -0x8
   39: call 0x57
   40: w1 = 0x1
   41: if r0 == 0x0 goto +0x1
   42: w1 = 0x0
   43: w2 = 0x1
   44: if w1 > 0x0 goto +0x1
   45: w2 = 0x0
   46: *(u32 *)(r7 + 0x0) = w2
   47: r3 = r6
   48: r1 = map[stack] ll
   50: r2 = r10
   51: r2 += -0x8
   52: call 0x57
   53: w1 = 0x1
   54: if r0 == 0x0 goto +0x1
   55: w1 = 0x0
   56: w2 = 0x1
   57: if w1 > 0x0 goto +0x1
   58: w2 = 0x0
   59: *(u32 *)(r8 + 0x0) = w2
   60: w0 = 0x1
   61: exit
   62: w0 = 0x0
   63: exit
        ; insn 12: MapFd seen
        ; insn 19: MapFd seen
        ; insn 35: MapFd queue
        ; insn 48: MapFd stack

Sequences.Take:  ; 52 slots, stack 24 bytes (0 spilled)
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
   16: if r6 == 0x0 goto +0x21
   17: if r7 == 0x0 goto +0x20
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x58
   23: w1 = 0x1
   24: if r0 == 0x0 goto +0x1
   25: w1 = 0x0
   26: if w1 != 0x0 goto +0x1
   27: *(u32 *)(r10 - 0x8) = 0x0
   28: if w1 != 0x0 goto +0x2
   29: w1 = 0xffff
   30: goto +0x1
   31: w1 = *(u32 *)(r10 - 0x8)
   32: *(u32 *)(r6 + 0x0) = w1
   33: r1 = map[stack] ll
   35: r2 = r10
   36: r2 += -0x10
   37: call 0x58
   38: w1 = 0x1
   39: if r0 == 0x0 goto +0x1
   40: w1 = 0x0
   41: if w1 != 0x0 goto +0x1
   42: *(u32 *)(r10 - 0x10) = 0x0
   43: if w1 != 0x0 goto +0x2
   44: w1 = 0xffff
   45: goto +0x1
   46: w1 = *(u32 *)(r10 - 0x10)
   47: *(u32 *)(r7 + 0x0) = w1
   48: w0 = 0x1
   49: exit
   50: w0 = 0x0
   51: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 33: MapFd stack

Sequences.Look:  ; 52 slots, stack 24 bytes (0 spilled)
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
   16: if r6 == 0x0 goto +0x21
   17: if r7 == 0x0 goto +0x20
   18: r1 = map[queue] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x59
   23: w1 = 0x1
   24: if r0 == 0x0 goto +0x1
   25: w1 = 0x0
   26: if w1 != 0x0 goto +0x1
   27: *(u32 *)(r10 - 0x8) = 0x0
   28: if w1 != 0x0 goto +0x2
   29: w1 = 0xffff
   30: goto +0x1
   31: w1 = *(u32 *)(r10 - 0x8)
   32: *(u32 *)(r6 + 0x0) = w1
   33: r1 = map[stack] ll
   35: r2 = r10
   36: r2 += -0x10
   37: call 0x59
   38: w1 = 0x1
   39: if r0 == 0x0 goto +0x1
   40: w1 = 0x0
   41: if w1 != 0x0 goto +0x1
   42: *(u32 *)(r10 - 0x10) = 0x0
   43: if w1 != 0x0 goto +0x2
   44: w1 = 0xffff
   45: goto +0x1
   46: w1 = *(u32 *)(r10 - 0x10)
   47: *(u32 *)(r7 + 0x0) = w1
   48: w0 = 0x1
   49: exit
   50: w0 = 0x0
   51: exit
        ; insn 3: MapFd seen
        ; insn 10: MapFd seen
        ; insn 18: MapFd queue
        ; insn 33: MapFd stack
