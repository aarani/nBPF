object Nbpf.Compiler.Fixtures.MapTypes

MapTypes.Count:  ; 94 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u8 *)(r2 + 0x0)
    8: *(u32 *)(r10 - 0x8) = w1
    9: *(u64 *)(r10 - 0x10) = 0x1
   10: *(u32 *)(r10 - 0x18) = 0x0
   11: r1 = map[perCpuArray] ll
   13: r2 = r10
   14: r2 += -0x18
   15: call 0x1
   16: if r0 == 0x0 goto +0x3
   17: r1 = *(u64 *)(r0 + 0x0)
   18: r1 += 0x1
   19: *(u64 *)(r0 + 0x0) = r1
   20: r1 = map[plain] ll
   22: r2 = r10
   23: r2 += -0x8
   24: call 0x1
   25: if r0 == 0x0 goto +0x4
   26: r1 = *(u64 *)(r0 + 0x0)
   27: r1 += 0x1
   28: *(u64 *)(r0 + 0x0) = r1
   29: goto +0x8
   30: r1 = map[plain] ll
   32: r2 = r10
   33: r2 += -0x8
   34: r3 = r10
   35: r3 += -0x10
   36: r4 = 0x0
   37: call 0x2
   38: r1 = map[lru] ll
   40: r2 = r10
   41: r2 += -0x8
   42: call 0x1
   43: if r0 == 0x0 goto +0x4
   44: r1 = *(u64 *)(r0 + 0x0)
   45: r1 += 0x1
   46: *(u64 *)(r0 + 0x0) = r1
   47: goto +0x8
   48: r1 = map[lru] ll
   50: r2 = r10
   51: r2 += -0x8
   52: r3 = r10
   53: r3 += -0x10
   54: r4 = 0x0
   55: call 0x2
   56: r1 = map[perCpuHash] ll
   58: r2 = r10
   59: r2 += -0x8
   60: call 0x1
   61: if r0 == 0x0 goto +0x4
   62: r1 = *(u64 *)(r0 + 0x0)
   63: r1 += 0x1
   64: *(u64 *)(r0 + 0x0) = r1
   65: goto +0x8
   66: r1 = map[perCpuHash] ll
   68: r2 = r10
   69: r2 += -0x8
   70: r3 = r10
   71: r3 += -0x10
   72: r4 = 0x0
   73: call 0x2
   74: r1 = map[lruPerCpu] ll
   76: r2 = r10
   77: r2 += -0x8
   78: call 0x1
   79: if r0 == 0x0 goto +0x4
   80: r1 = *(u64 *)(r0 + 0x0)
   81: r1 += 0x1
   82: *(u64 *)(r0 + 0x0) = r1
   83: goto +0x8
   84: r1 = map[lruPerCpu] ll
   86: r2 = r10
   87: r2 += -0x8
   88: r3 = r10
   89: r3 += -0x10
   90: r4 = 0x0
   91: call 0x2
   92: w0 = 0x1
   93: exit
        ; insn 11: MapFd perCpuArray
        ; insn 20: MapFd plain
        ; insn 30: MapFd plain
        ; insn 38: MapFd lru
        ; insn 48: MapFd lru
        ; insn 56: MapFd perCpuHash
        ; insn 66: MapFd perCpuHash
        ; insn 74: MapFd lruPerCpu
        ; insn 84: MapFd lruPerCpu
