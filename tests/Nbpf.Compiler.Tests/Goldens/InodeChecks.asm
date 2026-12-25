object Nbpf.Compiler.Fixtures.InodeChecks

InodeChecks.OnPermission:  ; 50 slots, stack 24 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = *(u64 *)(r1 + 0x8)
    2: w7 = w1
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u64 *)(r10 - 0x8) = 0x0
    5: r1 = r10
    6: r1 += -0x10
    7: r2 = 0x10
    8: call 0x10
    9: r1 = *(u64 *)(r10 - 0x10)
   10: r2 = global[ExpectedLow] ll
   12: r2 = *(u64 *)(r2 + 0x0)
   13: if r1 != r2 goto +0x22
   14: r1 = *(u64 *)(r10 - 0x8)
   15: r2 = global[ExpectedHigh] ll
   17: r2 = *(u64 *)(r2 + 0x0)
   18: if r1 != r2 goto +0x1d
   19: r1 = r7
   20: w1 &= 0x4
   21: if w1 == 0x0 goto +0x1a
   22: r2 = r6
   23: r1 = map[perInode] ll
   25: r3 = 0x0
   26: r4 = 0x1
   27: call 0x91
   28: r6 = r0
   29: if r6 == 0x0 goto +0x10
   30: r1 = *(u64 *)(r6 + 0x0)
   31: r2 = 0x1
   32: r1 += r2
   33: *(u64 *)(r6 + 0x0) = r1
   34: *(u32 *)(r10 - 0x18) = 0x0
   35: r1 = map[seen] ll
   37: r2 = r10
   38: r2 += -0x18
   39: call 0x1
   40: r1 = r0
   41: if r1 == 0x0 goto +0x2
   42: r2 = *(u64 *)(r6 + 0x0)
   43: *(u64 *)(r1 + 0x0) = r2
   44: w0 = 0x0
   45: exit
   46: w0 = 0x0
   47: exit
   48: w0 = 0x0
   49: exit
        ; insn 10: GlobalData ExpectedLow
        ; insn 15: GlobalData ExpectedHigh
        ; insn 23: MapFd perInode
        ; insn 35: MapFd seen
