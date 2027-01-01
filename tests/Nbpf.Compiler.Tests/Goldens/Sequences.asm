object Nbpf.Compiler.Fixtures.Sequences

Sequences.Push:  ; 69 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x5
    5: r7 = r6
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r2 = r7
    8: r2 += 0x2
    9: if r2 <= r1 goto +0x2
   10: w0 = 0x2
   11: exit
   12: *(u32 *)(r10 - 0x10) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x10
   17: call 0x1
   18: r8 = r0
   19: *(u32 *)(r10 - 0x10) = 0x1
   20: r1 = map[seen] ll
   22: r2 = r10
   23: r2 += -0x10
   24: call 0x1
   25: r9 = r0
   26: if r8 == 0x0 goto +0x28
   27: if r9 == 0x0 goto +0x27
   28: w1 = *(u8 *)(r7 + 0x1)
   29: *(u32 *)(r10 - 0x8) = w1
   30: w1 = *(u8 *)(r6 + 0x0)
   31: if w1 == 0x1 goto +0x3
   32: r1 = 0x0
   33: r6 = r1
   34: goto +0x2
   35: r1 = 0x2
   36: r6 = r1
   37: r3 = r6
   38: r1 = map[queue] ll
   40: r2 = r10
   41: r2 += -0x8
   42: call 0x57
   43: r1 = r0
   44: w2 = 0x1
   45: if r1 == 0x0 goto +0x1
   46: w2 = 0x0
   47: w1 = 0x1
   48: if w2 > 0x0 goto +0x1
   49: w1 = 0x0
   50: *(u32 *)(r8 + 0x0) = w1
   51: r3 = r6
   52: r1 = map[stack] ll
   54: r2 = r10
   55: r2 += -0x8
   56: call 0x57
   57: r1 = r0
   58: w2 = 0x1
   59: if r1 == 0x0 goto +0x1
   60: w2 = 0x0
   61: w1 = 0x1
   62: if w2 > 0x0 goto +0x1
   63: w1 = 0x0
   64: *(u32 *)(r9 + 0x0) = w1
   65: w0 = 0x1
   66: exit
   67: w0 = 0x0
   68: exit
        ; insn 13: MapFd seen
        ; insn 20: MapFd seen
        ; insn 38: MapFd queue
        ; insn 52: MapFd stack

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
