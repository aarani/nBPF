object Nbpf.Compiler.Fixtures.FlowCounts

FlowCounts.Count:  ; 40 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x5
    6: r3 = r2
    7: w1 = *(u32 *)(r1 + 0x4)
    8: r4 = r3
    9: r4 += 0x8
   10: if r4 <= r1 goto +0x2
   11: w0 = 0x2
   12: exit
   13: w1 = *(u32 *)(r2 + 0x0)
   14: *(u32 *)(r10 - 0x8) = w1
   15: w1 = *(u32 *)(r3 + 0x4)
   16: *(u32 *)(r10 - 0x4) = w1
   17: r1 = map[flows] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x1
   22: r1 = r0
   23: if r1 == 0x0 goto +0x3
   24: r2 = 0x1
   25: lock *(u64 *)(r1 + 0x0) += r2
   26: goto +0xb
   27: r1 = 0x1
   28: *(u64 *)(r10 - 0x10) = r1
   29: r1 = 0x1
   30: r4 = r1
   31: r1 = map[flows] ll
   33: r2 = r10
   34: r2 += -0x8
   35: r3 = r10
   36: r3 += -0x10
   37: call 0x2
   38: w0 = 0x2
   39: exit
        ; insn 17: MapFd flows
        ; insn 31: MapFd flows

FlowCounts.Forget:  ; 24 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x5
    6: r3 = r2
    7: w1 = *(u32 *)(r1 + 0x4)
    8: r4 = r3
    9: r4 += 0x8
   10: if r4 <= r1 goto +0x2
   11: w0 = 0x2
   12: exit
   13: w1 = *(u32 *)(r2 + 0x0)
   14: *(u32 *)(r10 - 0x8) = w1
   15: w1 = *(u32 *)(r3 + 0x4)
   16: *(u32 *)(r10 - 0x4) = w1
   17: r1 = map[flows] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x3
   22: w0 = 0x2
   23: exit
        ; insn 17: MapFd flows
