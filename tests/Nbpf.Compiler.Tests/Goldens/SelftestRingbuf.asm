object Nbpf.Compiler.Fixtures.SelftestRingbuf

SelftestRingbuf.TestRingbuf:  ; 109 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: goto +0x1
   19: w3 = 0x0
   20: if w3 != 0x0 goto +0x2
   21: w0 = 0x0
   22: exit
   23: r1 = map[ringbuf] ll
   25: r2 = 0x20
   26: r3 = 0x0
   27: call 0x83
   28: r6 = r0
   29: if r6 == 0x0 goto +0x4a
   30: call 0xe
   31: r0 >>= 0x20
   32: *(u32 *)(r6 + 0x0) = w0
   33: r1 = r6
   34: r1 += 0x10
   35: r2 = 0x10
   36: call 0x10
   37: r1 = global[value] ll
   39: r1 = *(u64 *)(r1 + 0x0)
   40: *(u64 *)(r6 + 0x8) = r1
   41: r1 = global[seq] ll
   43: r1 = *(u64 *)(r1 + 0x0)
   44: r2 = global[seq] ll
   46: r2 = *(u64 *)(r2 + 0x0)
   47: r2 += 0x1
   48: r3 = global[seq] ll
   50: *(u64 *)(r3 + 0x0) = r2
   51: *(u32 *)(r6 + 0x4) = w1
   52: r2 = global[total] ll
   54: r3 = 0x1
   55: lock *(u64 *)(r2 + 0x0) += r3
   56: w1 &= 0x1
   57: if w1 != 0x0 goto +0x4
   58: r1 = r6
   59: r2 = 0x0
   60: call 0x84
   61: goto +0xd
   62: r2 = r6
   63: r1 = map[ringbuf] ll
   65: r3 = 0x20
   66: r4 = 0x0
   67: call 0x82
   68: r1 = r6
   69: r2 = 0x0
   70: call 0x85
   71: r1 = global[discarded] ll
   73: r2 = 0x1
   74: lock *(u64 *)(r1 + 0x0) += r2
   75: r1 = map[ringbuf] ll
   77: r2 = 0x0
   78: call 0x86
   79: r1 = global[availData] ll
   81: *(u64 *)(r1 + 0x0) = r0
   82: r1 = map[ringbuf] ll
   84: r2 = 0x1
   85: call 0x86
   86: r1 = global[ringSize] ll
   88: *(u64 *)(r1 + 0x0) = r0
   89: r1 = map[ringbuf] ll
   91: r2 = 0x2
   92: call 0x86
   93: r1 = global[consPos] ll
   95: *(u64 *)(r1 + 0x0) = r0
   96: r1 = map[ringbuf] ll
   98: r2 = 0x3
   99: call 0x86
  100: r1 = global[prodPos] ll
  102: *(u64 *)(r1 + 0x0) = r0
  103: goto -0x53
  104: r1 = global[dropped] ll
  106: r2 = 0x1
  107: lock *(u64 *)(r1 + 0x0) += r2
  108: goto -0x58
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 23: MapFd ringbuf
        ; insn 37: GlobalData value
        ; insn 41: GlobalData seq
        ; insn 44: GlobalData seq
        ; insn 48: GlobalData seq
        ; insn 52: GlobalData total
        ; insn 63: MapFd ringbuf
        ; insn 71: GlobalData discarded
        ; insn 75: MapFd ringbuf
        ; insn 79: GlobalData availData
        ; insn 82: MapFd ringbuf
        ; insn 86: GlobalData ringSize
        ; insn 89: MapFd ringbuf
        ; insn 93: GlobalData consPos
        ; insn 96: MapFd ringbuf
        ; insn 100: GlobalData prodPos
        ; insn 104: GlobalData dropped
