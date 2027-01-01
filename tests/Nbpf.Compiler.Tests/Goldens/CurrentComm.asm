object Nbpf.Compiler.Fixtures.CurrentComm

CurrentComm.Run:  ; 57 slots, stack 24 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x10)
    1: r2 = global[MarkerPid] ll
    3: w2 = *(u32 *)(r2 + 0x0)
    4: if w1 != w2 goto +0x32
    5: *(u32 *)(r10 - 0x18) = 0x0
    6: r1 = map[counts] ll
    8: r2 = r10
    9: r2 += -0x18
   10: call 0x1
   11: r6 = r0
   12: *(u32 *)(r10 - 0x18) = 0x1
   13: r1 = map[counts] ll
   15: r2 = r10
   16: r2 += -0x18
   17: call 0x1
   18: r7 = r0
   19: *(u32 *)(r10 - 0x18) = 0x2
   20: r1 = map[counts] ll
   22: r2 = r10
   23: r2 += -0x18
   24: call 0x1
   25: r8 = r0
   26: if r6 == 0x0 goto +0x1c
   27: if r7 == 0x0 goto +0x1b
   28: if r8 == 0x0 goto +0x1a
   29: *(u64 *)(r10 - 0x10) = 0x0
   30: *(u64 *)(r10 - 0x8) = 0x0
   31: r1 = r10
   32: r1 += -0x10
   33: r2 = 0x10
   34: call 0x10
   35: r1 = *(u64 *)(r6 + 0x0)
   36: r1 += 0x1
   37: *(u64 *)(r6 + 0x0) = r1
   38: if r0 != 0x0 goto +0x3
   39: r1 = *(u64 *)(r7 + 0x0)
   40: r1 += 0x1
   41: *(u64 *)(r7 + 0x0) = r1
   42: r1 = *(u64 *)(r10 - 0x10)
   43: r2 = global[ExpectedLow] ll
   45: r2 = *(u64 *)(r2 + 0x0)
   46: if r1 != r2 goto +0x8
   47: r1 = *(u64 *)(r10 - 0x8)
   48: r2 = global[ExpectedHigh] ll
   50: r2 = *(u64 *)(r2 + 0x0)
   51: if r1 != r2 goto +0x3
   52: r1 = *(u64 *)(r8 + 0x0)
   53: r1 += 0x1
   54: *(u64 *)(r8 + 0x0) = r1
   55: w0 = 0x0
   56: exit
        ; insn 1: GlobalData MarkerPid
        ; insn 6: MapFd counts
        ; insn 13: MapFd counts
        ; insn 20: MapFd counts
        ; insn 43: GlobalData ExpectedLow
        ; insn 48: GlobalData ExpectedHigh
