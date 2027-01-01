object Nbpf.Compiler.Fixtures.LoopOverPacket

LoopOverPacket.Run:  ; 116 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x6a
    8: r1 = 0x0
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0xf
   13: if r4 > r3 goto +0x61
   14: w1 = *(u8 *)(r2 + 0xe)
   15: r1 += 0x0
   16: r4 = r2
   17: r4 += 0x10
   18: if r4 > r3 goto +0x5c
   19: w4 = *(u8 *)(r2 + 0xf)
   20: r1 += r4
   21: r4 = r2
   22: r4 += 0x11
   23: if r4 > r3 goto +0x57
   24: w4 = *(u8 *)(r2 + 0x10)
   25: r1 += r4
   26: r4 = r2
   27: r4 += 0x12
   28: if r4 > r3 goto +0x52
   29: w4 = *(u8 *)(r2 + 0x11)
   30: r1 += r4
   31: r4 = r2
   32: r4 += 0x13
   33: if r4 > r3 goto +0x4d
   34: w4 = *(u8 *)(r2 + 0x12)
   35: r1 += r4
   36: r4 = r2
   37: r4 += 0x14
   38: if r4 > r3 goto +0x48
   39: w4 = *(u8 *)(r2 + 0x13)
   40: r1 += r4
   41: r4 = r2
   42: r4 += 0x15
   43: if r4 > r3 goto +0x43
   44: w4 = *(u8 *)(r2 + 0x14)
   45: r1 += r4
   46: r4 = r2
   47: r4 += 0x16
   48: if r4 > r3 goto +0x3e
   49: w4 = *(u8 *)(r2 + 0x15)
   50: r1 += r4
   51: r4 = r2
   52: r4 += 0x17
   53: if r4 > r3 goto +0x39
   54: w4 = *(u8 *)(r2 + 0x16)
   55: r1 += r4
   56: r4 = r2
   57: r4 += 0x18
   58: if r4 > r3 goto +0x34
   59: w4 = *(u8 *)(r2 + 0x17)
   60: r1 += r4
   61: r4 = r2
   62: r4 += 0x19
   63: if r4 > r3 goto +0x2f
   64: w4 = *(u8 *)(r2 + 0x18)
   65: r1 += r4
   66: r4 = r2
   67: r4 += 0x1a
   68: if r4 > r3 goto +0x2a
   69: w4 = *(u8 *)(r2 + 0x19)
   70: r1 += r4
   71: r4 = r2
   72: r4 += 0x1b
   73: if r4 > r3 goto +0x25
   74: w4 = *(u8 *)(r2 + 0x1a)
   75: r1 += r4
   76: r4 = r2
   77: r4 += 0x1c
   78: if r4 > r3 goto +0x20
   79: w4 = *(u8 *)(r2 + 0x1b)
   80: r1 += r4
   81: r4 = r2
   82: r4 += 0x1d
   83: if r4 > r3 goto +0x1b
   84: w4 = *(u8 *)(r2 + 0x1c)
   85: r1 += r4
   86: r4 = r2
   87: r4 += 0x1e
   88: if r4 > r3 goto +0x16
   89: w4 = *(u8 *)(r2 + 0x1d)
   90: r1 += r4
   91: r4 = r2
   92: r4 += 0x1f
   93: if r4 > r3 goto +0x11
   94: w4 = *(u8 *)(r2 + 0x1e)
   95: r1 += r4
   96: r4 = r2
   97: r4 += 0x20
   98: if r4 > r3 goto +0xc
   99: w4 = *(u8 *)(r2 + 0x1f)
  100: r1 += r4
  101: r4 = r2
  102: r4 += 0x21
  103: if r4 > r3 goto +0x7
  104: w4 = *(u8 *)(r2 + 0x20)
  105: r1 += r4
  106: r4 = r2
  107: r4 += 0x22
  108: if r4 > r3 goto +0x2
  109: w2 = *(u8 *)(r2 + 0x21)
  110: r1 += r2
  111: *(u64 *)(r0 + 0x0) = r1
  112: w0 = 0x1
  113: exit
  114: w0 = 0x0
  115: exit
        ; insn 2: MapFd total
