object Nbpf.Compiler.Fixtures.HelperCalls

HelperCalls.Reads:  ; 85 slots, stack 56 bytes (40 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x10) = 0x1
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: r8 = r0
   15: *(u32 *)(r10 - 0x10) = 0x2
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x10
   20: call 0x1
   21: *(u64 *)(r10 - 0x18) = r0
   22: *(u32 *)(r10 - 0x10) = 0x3
   23: r1 = map[seen] ll
   25: r2 = r10
   26: r2 += -0x10
   27: call 0x1
   28: *(u64 *)(r10 - 0x20) = r0
   29: *(u32 *)(r10 - 0x10) = 0x4
   30: r1 = map[seen] ll
   32: r2 = r10
   33: r2 += -0x10
   34: call 0x1
   35: *(u64 *)(r10 - 0x28) = r0
   36: if r7 == 0x0 goto +0x2c
   37: if r8 == 0x0 goto +0x2b
   38: r0 = *(u64 *)(r10 - 0x18)
   39: if r0 == 0x0 goto +0x29
   40: r0 = *(u64 *)(r10 - 0x20)
   41: if r0 == 0x0 goto +0x27
   42: r0 = *(u64 *)(r10 - 0x28)
   43: if r0 == 0x0 goto +0x25
   44: w1 = *(u32 *)(r6 + 0x0)
   45: w2 = *(u32 *)(r6 + 0x4)
   46: r3 = r1
   47: r3 += 0x1
   48: if r3 > r2 goto +0x22
   49: w1 = *(u8 *)(r1 + 0x0)
   50: *(u8 *)(r10 - 0x8) = w1
   51: goto +0x2
   52: w0 = 0x2
   53: exit
   54: call 0x8
   55: r6 = r0
   56: call 0x5
   57: r9 = r0
   58: call 0x7d
   59: *(u64 *)(r10 - 0x30) = r0
   60: call 0x76
   61: *(u64 *)(r10 - 0x38) = r0
   62: w1 = *(u8 *)(r10 - 0x8)
   63: w1 = w1
   64: r2 = r1
   65: r1 = 0x1
   66: call 0x17
   67: r1 = r0
   68: w2 = w6
   69: *(u64 *)(r7 + 0x0) = r2
   70: *(u64 *)(r8 + 0x0) = r9
   71: r0 = *(u64 *)(r10 - 0x18)
   72: r5 = *(u64 *)(r10 - 0x30)
   73: *(u64 *)(r0 + 0x0) = r5
   74: r0 = *(u64 *)(r10 - 0x20)
   75: r5 = *(u64 *)(r10 - 0x38)
   76: *(u64 *)(r0 + 0x0) = r5
   77: r0 = *(u64 *)(r10 - 0x28)
   78: *(u64 *)(r0 + 0x0) = r1
   79: w0 = 0x1
   80: exit
   81: w0 = 0x0
   82: exit
   83: *(u8 *)(r10 - 0x8) = 0x0
   84: goto -0x21
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
        ; insn 23: MapFd seen
        ; insn 30: MapFd seen
