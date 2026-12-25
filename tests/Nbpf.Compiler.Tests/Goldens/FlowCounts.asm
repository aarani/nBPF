object Nbpf.Compiler.Fixtures.FlowCounts

FlowCounts.Count:  ; 50 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x28
    6: w2 = *(u32 *)(r2 + 0x0)
    7: *(u32 *)(r10 - 0x8) = w2
    8: w2 = *(u32 *)(r1 + 0x0)
    9: w1 = *(u32 *)(r1 + 0x4)
   10: r2 += 0x4
   11: r3 = r2
   12: r3 += 0x4
   13: if r3 > r1 goto +0x22
   14: w1 = *(u32 *)(r2 + 0x0)
   15: *(u32 *)(r10 - 0x10) = w1
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w1 = *(u32 *)(r10 - 0x8)
   20: *(u32 *)(r10 - 0x18) = w1
   21: w1 = *(u32 *)(r10 - 0x10)
   22: *(u32 *)(r10 - 0x14) = w1
   23: r1 = map[flows] ll
   25: r2 = r10
   26: r2 += -0x18
   27: call 0x1
   28: r1 = r0
   29: if r1 == 0x0 goto +0x3
   30: r2 = 0x1
   31: lock *(u64 *)(r1 + 0x0) += r2
   32: goto +0xb
   33: r1 = 0x1
   34: *(u64 *)(r10 - 0x20) = r1
   35: r1 = 0x1
   36: r4 = r1
   37: r1 = map[flows] ll
   39: r2 = r10
   40: r2 += -0x18
   41: r3 = r10
   42: r3 += -0x20
   43: call 0x2
   44: w0 = 0x2
   45: exit
   46: *(u32 *)(r10 - 0x8) = 0x0
   47: goto -0x1f
   48: *(u32 *)(r10 - 0x10) = 0x0
   49: goto -0x21
        ; insn 23: MapFd flows
        ; insn 37: MapFd flows

FlowCounts.Forget:  ; 34 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x4
    5: if r4 > r3 goto +0x18
    6: w2 = *(u32 *)(r2 + 0x0)
    7: *(u32 *)(r10 - 0x8) = w2
    8: w2 = *(u32 *)(r1 + 0x0)
    9: w1 = *(u32 *)(r1 + 0x4)
   10: r2 += 0x4
   11: r3 = r2
   12: r3 += 0x4
   13: if r3 > r1 goto +0x12
   14: w1 = *(u32 *)(r2 + 0x0)
   15: *(u32 *)(r10 - 0x10) = w1
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w1 = *(u32 *)(r10 - 0x8)
   20: *(u32 *)(r10 - 0x18) = w1
   21: w1 = *(u32 *)(r10 - 0x10)
   22: *(u32 *)(r10 - 0x14) = w1
   23: r1 = map[flows] ll
   25: r2 = r10
   26: r2 += -0x18
   27: call 0x3
   28: w0 = 0x2
   29: exit
   30: *(u32 *)(r10 - 0x8) = 0x0
   31: goto -0xf
   32: *(u32 *)(r10 - 0x10) = 0x0
   33: goto -0x11
        ; insn 23: MapFd flows
