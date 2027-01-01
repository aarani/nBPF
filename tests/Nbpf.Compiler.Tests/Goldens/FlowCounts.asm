object Nbpf.Compiler.Fixtures.FlowCounts

FlowCounts.Count:  ; 34 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x1a
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r3 = r2
    8: r3 += 0x8
    9: if r3 > r1 goto +0x16
   10: w1 = *(u32 *)(r2 + 0x0)
   11: *(u32 *)(r10 - 0x8) = w1
   12: w1 = *(u32 *)(r2 + 0x4)
   13: *(u32 *)(r10 - 0x4) = w1
   14: r1 = map[flows] ll
   16: r2 = r10
   17: r2 += -0x8
   18: call 0x1
   19: if r0 == 0x0 goto +0x3
   20: r1 = 0x1
   21: lock *(u64 *)(r0 + 0x0) += r1
   22: goto +0x9
   23: *(u64 *)(r10 - 0x10) = 0x1
   24: r1 = map[flows] ll
   26: r2 = r10
   27: r2 += -0x8
   28: r3 = r10
   29: r3 += -0x10
   30: r4 = 0x1
   31: call 0x2
   32: w0 = 0x2
   33: exit
        ; insn 14: MapFd flows
        ; insn 24: MapFd flows

FlowCounts.Forget:  ; 22 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x4
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r3 = r2
    8: r3 += 0x8
    9: if r3 <= r1 goto +0x2
   10: w0 = 0x2
   11: exit
   12: w1 = *(u32 *)(r2 + 0x0)
   13: *(u32 *)(r10 - 0x8) = w1
   14: w1 = *(u32 *)(r2 + 0x4)
   15: *(u32 *)(r10 - 0x4) = w1
   16: r1 = map[flows] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x3
   21: goto -0xc
        ; insn 16: MapFd flows
