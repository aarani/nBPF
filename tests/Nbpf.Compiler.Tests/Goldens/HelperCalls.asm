object Nbpf.Compiler.Fixtures.HelperCalls

HelperCalls.Reads:  ; 79 slots, stack 56 bytes (48 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x8) = 0x1
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: r8 = r0
   15: *(u32 *)(r10 - 0x8) = 0x2
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x1
   21: *(u64 *)(r10 - 0x10) = r0
   22: *(u32 *)(r10 - 0x8) = 0x3
   23: r1 = map[seen] ll
   25: r2 = r10
   26: r2 += -0x8
   27: call 0x1
   28: *(u64 *)(r10 - 0x18) = r0
   29: *(u32 *)(r10 - 0x8) = 0x4
   30: r1 = map[seen] ll
   32: r2 = r10
   33: r2 += -0x8
   34: call 0x1
   35: *(u64 *)(r10 - 0x20) = r0
   36: if r7 == 0x0 goto +0x28
   37: if r8 == 0x0 goto +0x27
   38: r0 = *(u64 *)(r10 - 0x10)
   39: if r0 == 0x0 goto +0x25
   40: r0 = *(u64 *)(r10 - 0x18)
   41: if r0 == 0x0 goto +0x23
   42: r0 = *(u64 *)(r10 - 0x20)
   43: if r0 == 0x0 goto +0x21
   44: w9 = *(u32 *)(r6 + 0x0)
   45: w1 = *(u32 *)(r6 + 0x4)
   46: r2 = r9
   47: r2 += 0x1
   48: if r2 <= r1 goto +0x2
   49: w0 = 0x2
   50: exit
   51: call 0x8
   52: r6 = r0
   53: call 0x5
   54: *(u64 *)(r10 - 0x28) = r0
   55: call 0x7d
   56: *(u64 *)(r10 - 0x30) = r0
   57: call 0x76
   58: *(u64 *)(r10 - 0x38) = r0
   59: w2 = *(u8 *)(r9 + 0x0)
   60: r1 = 0x1
   61: call 0x17
   62: r1 = r0
   63: w2 = w6
   64: *(u64 *)(r7 + 0x0) = r2
   65: r0 = *(u64 *)(r10 - 0x28)
   66: *(u64 *)(r8 + 0x0) = r0
   67: r0 = *(u64 *)(r10 - 0x10)
   68: r5 = *(u64 *)(r10 - 0x30)
   69: *(u64 *)(r0 + 0x0) = r5
   70: r0 = *(u64 *)(r10 - 0x18)
   71: r5 = *(u64 *)(r10 - 0x38)
   72: *(u64 *)(r0 + 0x0) = r5
   73: r0 = *(u64 *)(r10 - 0x20)
   74: *(u64 *)(r0 + 0x0) = r1
   75: w0 = 0x1
   76: exit
   77: w0 = 0x0
   78: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
        ; insn 23: MapFd seen
        ; insn 30: MapFd seen
