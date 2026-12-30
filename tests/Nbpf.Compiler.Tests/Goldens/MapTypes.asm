object Nbpf.Compiler.Fixtures.MapTypes

MapTypes.Count:  ; 114 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 > r1 goto +0x6b
    5: w1 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w1
    7: goto +0x2
    8: w0 = 0x2
    9: exit
   10: w1 = *(u8 *)(r10 - 0x8)
   11: *(u32 *)(r10 - 0x10) = w1
   12: r1 = 0x1
   13: *(u64 *)(r10 - 0x18) = r1
   14: *(u32 *)(r10 - 0x20) = 0x0
   15: r1 = map[perCpuArray] ll
   17: r2 = r10
   18: r2 += -0x20
   19: call 0x1
   20: r1 = r0
   21: if r1 == 0x0 goto +0x4
   22: r2 = *(u64 *)(r1 + 0x0)
   23: r3 = 0x1
   24: r2 += r3
   25: *(u64 *)(r1 + 0x0) = r2
   26: r1 = map[plain] ll
   28: r2 = r10
   29: r2 += -0x10
   30: call 0x1
   31: r1 = r0
   32: if r1 == 0x0 goto +0x5
   33: r2 = *(u64 *)(r1 + 0x0)
   34: r3 = 0x1
   35: r2 += r3
   36: *(u64 *)(r1 + 0x0) = r2
   37: goto +0x9
   38: r1 = 0x0
   39: r4 = r1
   40: r1 = map[plain] ll
   42: r2 = r10
   43: r2 += -0x10
   44: r3 = r10
   45: r3 += -0x18
   46: call 0x2
   47: r1 = map[lru] ll
   49: r2 = r10
   50: r2 += -0x10
   51: call 0x1
   52: r1 = r0
   53: if r1 == 0x0 goto +0x5
   54: r2 = *(u64 *)(r1 + 0x0)
   55: r3 = 0x1
   56: r2 += r3
   57: *(u64 *)(r1 + 0x0) = r2
   58: goto +0x9
   59: r1 = 0x0
   60: r4 = r1
   61: r1 = map[lru] ll
   63: r2 = r10
   64: r2 += -0x10
   65: r3 = r10
   66: r3 += -0x18
   67: call 0x2
   68: r1 = map[perCpuHash] ll
   70: r2 = r10
   71: r2 += -0x10
   72: call 0x1
   73: r1 = r0
   74: if r1 == 0x0 goto +0x5
   75: r2 = *(u64 *)(r1 + 0x0)
   76: r3 = 0x1
   77: r2 += r3
   78: *(u64 *)(r1 + 0x0) = r2
   79: goto +0x9
   80: r1 = 0x0
   81: r4 = r1
   82: r1 = map[perCpuHash] ll
   84: r2 = r10
   85: r2 += -0x10
   86: r3 = r10
   87: r3 += -0x18
   88: call 0x2
   89: r1 = map[lruPerCpu] ll
   91: r2 = r10
   92: r2 += -0x10
   93: call 0x1
   94: r1 = r0
   95: if r1 == 0x0 goto +0x5
   96: r2 = *(u64 *)(r1 + 0x0)
   97: r3 = 0x1
   98: r2 += r3
   99: *(u64 *)(r1 + 0x0) = r2
  100: goto +0x9
  101: r1 = 0x0
  102: r4 = r1
  103: r1 = map[lruPerCpu] ll
  105: r2 = r10
  106: r2 += -0x10
  107: r3 = r10
  108: r3 += -0x18
  109: call 0x2
  110: w0 = 0x1
  111: exit
  112: *(u8 *)(r10 - 0x8) = 0x0
  113: goto -0x6a
        ; insn 15: MapFd perCpuArray
        ; insn 26: MapFd plain
        ; insn 40: MapFd plain
        ; insn 47: MapFd lru
        ; insn 61: MapFd lru
        ; insn 68: MapFd perCpuHash
        ; insn 82: MapFd perCpuHash
        ; insn 89: MapFd lruPerCpu
        ; insn 103: MapFd lruPerCpu
