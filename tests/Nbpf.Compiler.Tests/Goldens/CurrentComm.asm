object Nbpf.Compiler.Fixtures.CurrentComm

CurrentComm.Run:  ; 58 slots, stack 24 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x18) = 0x0
    1: r1 = map[counts] ll
    3: r2 = r10
    4: r2 += -0x18
    5: call 0x1
    6: r6 = r0
    7: *(u32 *)(r10 - 0x18) = 0x1
    8: r1 = map[counts] ll
   10: r2 = r10
   11: r2 += -0x18
   12: call 0x1
   13: r7 = r0
   14: *(u32 *)(r10 - 0x18) = 0x2
   15: r1 = map[counts] ll
   17: r2 = r10
   18: r2 += -0x18
   19: call 0x1
   20: r8 = r0
   21: if r6 == 0x0 goto +0x22
   22: if r7 == 0x0 goto +0x21
   23: if r8 == 0x0 goto +0x20
   24: *(u64 *)(r10 - 0x10) = 0x0
   25: *(u64 *)(r10 - 0x8) = 0x0
   26: r1 = r10
   27: r1 += -0x10
   28: r2 = 0x10
   29: call 0x10
   30: r1 = r0
   31: r2 = *(u64 *)(r6 + 0x0)
   32: r3 = 0x1
   33: r2 += r3
   34: *(u64 *)(r6 + 0x0) = r2
   35: if r1 != 0x0 goto +0x4
   36: r1 = *(u64 *)(r7 + 0x0)
   37: r2 = 0x1
   38: r1 += r2
   39: *(u64 *)(r7 + 0x0) = r1
   40: r1 = *(u64 *)(r10 - 0x10)
   41: r2 = global[ExpectedLow] ll
   43: r2 = *(u64 *)(r2 + 0x0)
   44: if r1 != r2 goto +0x9
   45: r1 = *(u64 *)(r10 - 0x8)
   46: r2 = global[ExpectedHigh] ll
   48: r2 = *(u64 *)(r2 + 0x0)
   49: if r1 != r2 goto +0x4
   50: r1 = *(u64 *)(r8 + 0x0)
   51: r2 = 0x1
   52: r1 += r2
   53: *(u64 *)(r8 + 0x0) = r1
   54: w0 = 0x0
   55: exit
   56: w0 = 0x0
   57: exit
        ; insn 1: MapFd counts
        ; insn 8: MapFd counts
        ; insn 15: MapFd counts
        ; insn 41: GlobalData ExpectedLow
        ; insn 46: GlobalData ExpectedHigh
