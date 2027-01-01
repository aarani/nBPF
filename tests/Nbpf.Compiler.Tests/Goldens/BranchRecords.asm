object Nbpf.Compiler.Fixtures.BranchRecords

BranchRecords.Sample:  ; 49 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x23
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x1e
   17: *(u64 *)(r10 - 0x28) = 0x0
   18: *(u64 *)(r10 - 0x20) = 0x0
   19: *(u64 *)(r10 - 0x18) = 0x0
   20: r1 = r6
   21: r2 = r10
   22: r2 += -0x28
   23: r3 = 0x18
   24: r4 = 0x0
   25: call 0x77
   26: r2 = r0
   27: r1 = 0x0
   28: call BranchRecords.Store
   29: r1 = r6
   30: r2 = r10
   31: r2 += -0x28
   32: r3 = 0x18
   33: r4 = 0x1
   34: call 0x77
   35: r2 = r0
   36: r1 = 0x1
   37: call BranchRecords.Store
   38: *(u32 *)(r10 - 0x30) = 0x2
   39: r1 = map[answers] ll
   41: r2 = r10
   42: r2 += -0x30
   43: call 0x1
   44: if r0 == 0x0 goto +0x2
   45: r1 = 0x1
   46: lock *(u64 *)(r0 + 0x0) += r1
   47: w0 = 0x0
   48: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 28: Call BranchRecords.Store
        ; insn 37: Call BranchRecords.Store
        ; insn 39: MapFd answers

BranchRecords.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[answers] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd answers
