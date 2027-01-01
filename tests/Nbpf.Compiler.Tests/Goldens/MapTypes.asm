object Nbpf.Compiler.Fixtures.MapTypes

MapTypes.Count:  ; 109 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u8 *)(r2 + 0x0)
    8: *(u32 *)(r10 - 0x8) = w1
    9: r1 = 0x1
   10: *(u64 *)(r10 - 0x10) = r1
   11: *(u32 *)(r10 - 0x18) = 0x0
   12: r1 = map[perCpuArray] ll
   14: r2 = r10
   15: r2 += -0x18
   16: call 0x1
   17: r1 = r0
   18: if r1 == 0x0 goto +0x4
   19: r2 = *(u64 *)(r1 + 0x0)
   20: r3 = 0x1
   21: r2 += r3
   22: *(u64 *)(r1 + 0x0) = r2
   23: r1 = map[plain] ll
   25: r2 = r10
   26: r2 += -0x8
   27: call 0x1
   28: r1 = r0
   29: if r1 == 0x0 goto +0x5
   30: r2 = *(u64 *)(r1 + 0x0)
   31: r3 = 0x1
   32: r2 += r3
   33: *(u64 *)(r1 + 0x0) = r2
   34: goto +0x9
   35: r1 = 0x0
   36: r4 = r1
   37: r1 = map[plain] ll
   39: r2 = r10
   40: r2 += -0x8
   41: r3 = r10
   42: r3 += -0x10
   43: call 0x2
   44: r1 = map[lru] ll
   46: r2 = r10
   47: r2 += -0x8
   48: call 0x1
   49: r1 = r0
   50: if r1 == 0x0 goto +0x5
   51: r2 = *(u64 *)(r1 + 0x0)
   52: r3 = 0x1
   53: r2 += r3
   54: *(u64 *)(r1 + 0x0) = r2
   55: goto +0x9
   56: r1 = 0x0
   57: r4 = r1
   58: r1 = map[lru] ll
   60: r2 = r10
   61: r2 += -0x8
   62: r3 = r10
   63: r3 += -0x10
   64: call 0x2
   65: r1 = map[perCpuHash] ll
   67: r2 = r10
   68: r2 += -0x8
   69: call 0x1
   70: r1 = r0
   71: if r1 == 0x0 goto +0x5
   72: r2 = *(u64 *)(r1 + 0x0)
   73: r3 = 0x1
   74: r2 += r3
   75: *(u64 *)(r1 + 0x0) = r2
   76: goto +0x9
   77: r1 = 0x0
   78: r4 = r1
   79: r1 = map[perCpuHash] ll
   81: r2 = r10
   82: r2 += -0x8
   83: r3 = r10
   84: r3 += -0x10
   85: call 0x2
   86: r1 = map[lruPerCpu] ll
   88: r2 = r10
   89: r2 += -0x8
   90: call 0x1
   91: r1 = r0
   92: if r1 == 0x0 goto +0x5
   93: r2 = *(u64 *)(r1 + 0x0)
   94: r3 = 0x1
   95: r2 += r3
   96: *(u64 *)(r1 + 0x0) = r2
   97: goto +0x9
   98: r1 = 0x0
   99: r4 = r1
  100: r1 = map[lruPerCpu] ll
  102: r2 = r10
  103: r2 += -0x8
  104: r3 = r10
  105: r3 += -0x10
  106: call 0x2
  107: w0 = 0x1
  108: exit
        ; insn 12: MapFd perCpuArray
        ; insn 23: MapFd plain
        ; insn 37: MapFd plain
        ; insn 44: MapFd lru
        ; insn 58: MapFd lru
        ; insn 65: MapFd perCpuHash
        ; insn 79: MapFd perCpuHash
        ; insn 86: MapFd lruPerCpu
        ; insn 100: MapFd lruPerCpu
