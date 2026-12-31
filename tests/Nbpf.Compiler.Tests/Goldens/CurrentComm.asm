object Nbpf.Compiler.Fixtures.CurrentComm

CurrentComm.Run:  ; 66 slots, stack 24 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x10)
    1: w1 = w1
    2: r2 = global[MarkerPid] ll
    4: w2 = *(u32 *)(r2 + 0x0)
    5: if w1 == w2 goto +0x2
    6: w0 = 0x0
    7: exit
    8: *(u32 *)(r10 - 0x18) = 0x0
    9: r1 = map[counts] ll
   11: r2 = r10
   12: r2 += -0x18
   13: call 0x1
   14: r6 = r0
   15: *(u32 *)(r10 - 0x18) = 0x1
   16: r1 = map[counts] ll
   18: r2 = r10
   19: r2 += -0x18
   20: call 0x1
   21: r7 = r0
   22: *(u32 *)(r10 - 0x18) = 0x2
   23: r1 = map[counts] ll
   25: r2 = r10
   26: r2 += -0x18
   27: call 0x1
   28: r8 = r0
   29: if r6 == 0x0 goto +0x22
   30: if r7 == 0x0 goto +0x21
   31: if r8 == 0x0 goto +0x20
   32: *(u64 *)(r10 - 0x10) = 0x0
   33: *(u64 *)(r10 - 0x8) = 0x0
   34: r1 = r10
   35: r1 += -0x10
   36: r2 = 0x10
   37: call 0x10
   38: r1 = r0
   39: r2 = *(u64 *)(r6 + 0x0)
   40: r3 = 0x1
   41: r2 += r3
   42: *(u64 *)(r6 + 0x0) = r2
   43: if r1 != 0x0 goto +0x4
   44: r1 = *(u64 *)(r7 + 0x0)
   45: r2 = 0x1
   46: r1 += r2
   47: *(u64 *)(r7 + 0x0) = r1
   48: r1 = *(u64 *)(r10 - 0x10)
   49: r2 = global[ExpectedLow] ll
   51: r2 = *(u64 *)(r2 + 0x0)
   52: if r1 != r2 goto +0x9
   53: r1 = *(u64 *)(r10 - 0x8)
   54: r2 = global[ExpectedHigh] ll
   56: r2 = *(u64 *)(r2 + 0x0)
   57: if r1 != r2 goto +0x4
   58: r1 = *(u64 *)(r8 + 0x0)
   59: r2 = 0x1
   60: r1 += r2
   61: *(u64 *)(r8 + 0x0) = r1
   62: w0 = 0x0
   63: exit
   64: w0 = 0x0
   65: exit
        ; insn 2: GlobalData MarkerPid
        ; insn 9: MapFd counts
        ; insn 16: MapFd counts
        ; insn 23: MapFd counts
        ; insn 49: GlobalData ExpectedLow
        ; insn 54: GlobalData ExpectedHigh
