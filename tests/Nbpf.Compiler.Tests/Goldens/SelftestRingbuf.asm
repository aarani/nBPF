object Nbpf.Compiler.Fixtures.SelftestRingbuf

SelftestRingbuf.TestRingbuf:  ; 110 slots, stack 0 bytes (0 spilled)
    0: call SelftestRingbuf.IsTheThread
    1: r1 = r0
    2: if w1 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: r1 = map[ringbuf] ll
    7: r2 = 0x20
    8: r3 = 0x0
    9: call 0x83
   10: r6 = r0
   11: if r6 == 0x0 goto +0x5c
   12: call 0xe
   13: r1 = r0
   14: r1 >>= 0x20
   15: w1 = w1
   16: *(u32 *)(r6 + 0x0) = w1
   17: r1 = r6
   18: r1 += 0x10
   19: r2 = 0x10
   20: call 0x10
   21: r1 = global[value] ll
   23: r1 = *(u64 *)(r1 + 0x0)
   24: *(u64 *)(r6 + 0x8) = r1
   25: r1 = global[seq] ll
   27: r1 = *(u64 *)(r1 + 0x0)
   28: w1 = w1
   29: r2 = global[seq] ll
   31: r2 = *(u64 *)(r2 + 0x0)
   32: r3 = 0x1
   33: r2 += r3
   34: r3 = global[seq] ll
   36: *(u64 *)(r3 + 0x0) = r2
   37: *(u32 *)(r6 + 0x4) = w1
   38: r2 = global[total] ll
   40: r3 = 0x1
   41: lock *(u64 *)(r2 + 0x0) += r3
   42: w1 &= 0x1
   43: if w1 != 0x0 goto +0x5
   44: r1 = 0x0
   45: r2 = r1
   46: r1 = r6
   47: call 0x84
   48: goto +0x11
   49: r1 = 0x0
   50: r2 = r6
   51: r4 = r1
   52: r1 = map[ringbuf] ll
   54: r3 = 0x20
   55: call 0x82
   56: r1 = r0
   57: if r1 == 0x0 goto +0x0
   58: r1 = 0x0
   59: r2 = r1
   60: r1 = r6
   61: call 0x85
   62: r1 = global[discarded] ll
   64: r2 = 0x1
   65: lock *(u64 *)(r1 + 0x0) += r2
   66: r1 = 0x0
   67: r2 = r1
   68: r1 = map[ringbuf] ll
   70: call 0x86
   71: r1 = r0
   72: r2 = global[availData] ll
   74: *(u64 *)(r2 + 0x0) = r1
   75: r1 = 0x1
   76: r2 = r1
   77: r1 = map[ringbuf] ll
   79: call 0x86
   80: r1 = r0
   81: r2 = global[ringSize] ll
   83: *(u64 *)(r2 + 0x0) = r1
   84: r1 = 0x2
   85: r2 = r1
   86: r1 = map[ringbuf] ll
   88: call 0x86
   89: r1 = r0
   90: r2 = global[consPos] ll
   92: *(u64 *)(r2 + 0x0) = r1
   93: r1 = 0x3
   94: r2 = r1
   95: r1 = map[ringbuf] ll
   97: call 0x86
   98: r1 = r0
   99: r2 = global[prodPos] ll
  101: *(u64 *)(r2 + 0x0) = r1
  102: w0 = 0x0
  103: exit
  104: r1 = global[dropped] ll
  106: r2 = 0x1
  107: lock *(u64 *)(r1 + 0x0) += r2
  108: w0 = 0x0
  109: exit
        ; insn 0: Call SelftestRingbuf.IsTheThread
        ; insn 5: MapFd ringbuf
        ; insn 21: GlobalData value
        ; insn 25: GlobalData seq
        ; insn 29: GlobalData seq
        ; insn 34: GlobalData seq
        ; insn 38: GlobalData total
        ; insn 52: MapFd ringbuf
        ; insn 62: GlobalData discarded
        ; insn 68: MapFd ringbuf
        ; insn 72: GlobalData availData
        ; insn 77: MapFd ringbuf
        ; insn 81: GlobalData ringSize
        ; insn 86: MapFd ringbuf
        ; insn 90: GlobalData consPos
        ; insn 95: MapFd ringbuf
        ; insn 99: GlobalData prodPos
        ; insn 104: GlobalData dropped

SelftestRingbuf.IsTheThread:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
