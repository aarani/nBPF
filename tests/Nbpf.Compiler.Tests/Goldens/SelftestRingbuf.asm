object Nbpf.Compiler.Fixtures.SelftestRingbuf

SelftestRingbuf.TestRingbuf:  ; 90 slots, stack 0 bytes (0 spilled)
    0: call SelftestRingbuf.IsTheThread
    1: if w0 != 0x0 goto +0x2
    2: w0 = 0x0
    3: exit
    4: r1 = map[ringbuf] ll
    6: r2 = 0x20
    7: r3 = 0x0
    8: call 0x83
    9: r6 = r0
   10: if r6 == 0x0 goto +0x4a
   11: call 0xe
   12: r0 >>= 0x20
   13: *(u32 *)(r6 + 0x0) = w0
   14: r1 = r6
   15: r1 += 0x10
   16: r2 = 0x10
   17: call 0x10
   18: r1 = global[value] ll
   20: r1 = *(u64 *)(r1 + 0x0)
   21: *(u64 *)(r6 + 0x8) = r1
   22: r1 = global[seq] ll
   24: r1 = *(u64 *)(r1 + 0x0)
   25: r2 = global[seq] ll
   27: r2 = *(u64 *)(r2 + 0x0)
   28: r2 += 0x1
   29: r3 = global[seq] ll
   31: *(u64 *)(r3 + 0x0) = r2
   32: *(u32 *)(r6 + 0x4) = w1
   33: r2 = global[total] ll
   35: r3 = 0x1
   36: lock *(u64 *)(r2 + 0x0) += r3
   37: w1 &= 0x1
   38: if w1 != 0x0 goto +0x4
   39: r1 = r6
   40: r2 = 0x0
   41: call 0x84
   42: goto +0xd
   43: r2 = r6
   44: r1 = map[ringbuf] ll
   46: r3 = 0x20
   47: r4 = 0x0
   48: call 0x82
   49: r1 = r6
   50: r2 = 0x0
   51: call 0x85
   52: r1 = global[discarded] ll
   54: r2 = 0x1
   55: lock *(u64 *)(r1 + 0x0) += r2
   56: r1 = map[ringbuf] ll
   58: r2 = 0x0
   59: call 0x86
   60: r1 = global[availData] ll
   62: *(u64 *)(r1 + 0x0) = r0
   63: r1 = map[ringbuf] ll
   65: r2 = 0x1
   66: call 0x86
   67: r1 = global[ringSize] ll
   69: *(u64 *)(r1 + 0x0) = r0
   70: r1 = map[ringbuf] ll
   72: r2 = 0x2
   73: call 0x86
   74: r1 = global[consPos] ll
   76: *(u64 *)(r1 + 0x0) = r0
   77: r1 = map[ringbuf] ll
   79: r2 = 0x3
   80: call 0x86
   81: r1 = global[prodPos] ll
   83: *(u64 *)(r1 + 0x0) = r0
   84: goto -0x53
   85: r1 = global[dropped] ll
   87: r2 = 0x1
   88: lock *(u64 *)(r1 + 0x0) += r2
   89: goto -0x58
        ; insn 0: Call SelftestRingbuf.IsTheThread
        ; insn 4: MapFd ringbuf
        ; insn 18: GlobalData value
        ; insn 22: GlobalData seq
        ; insn 25: GlobalData seq
        ; insn 29: GlobalData seq
        ; insn 33: GlobalData total
        ; insn 44: MapFd ringbuf
        ; insn 52: GlobalData discarded
        ; insn 56: MapFd ringbuf
        ; insn 60: GlobalData availData
        ; insn 63: MapFd ringbuf
        ; insn 67: GlobalData ringSize
        ; insn 70: MapFd ringbuf
        ; insn 74: GlobalData consPos
        ; insn 77: MapFd ringbuf
        ; insn 81: GlobalData prodPos
        ; insn 85: GlobalData dropped

SelftestRingbuf.IsTheThread:  ; 21 slots, stack 16 bytes (0 spilled)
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
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
