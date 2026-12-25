object Nbpf.Compiler.Fixtures.BranchRecords

BranchRecords.Sample:  ; 56 slots, stack 48 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x2a
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x25
   17: *(u64 *)(r10 - 0x28) = 0x0
   18: *(u64 *)(r10 - 0x20) = 0x0
   19: *(u64 *)(r10 - 0x18) = 0x0
   20: r1 = 0x0
   21: r4 = r1
   22: r1 = r6
   23: r2 = r10
   24: r2 += -0x28
   25: r3 = 0x18
   26: call 0x77
   27: r1 = r0
   28: r2 = r1
   29: r1 = 0x0
   30: call BranchRecords.Store
   31: r1 = 0x1
   32: r4 = r1
   33: r1 = r6
   34: r2 = r10
   35: r2 += -0x28
   36: r3 = 0x18
   37: call 0x77
   38: r1 = r0
   39: r2 = r1
   40: r1 = 0x1
   41: call BranchRecords.Store
   42: *(u32 *)(r10 - 0x30) = 0x2
   43: r1 = map[answers] ll
   45: r2 = r10
   46: r2 += -0x30
   47: call 0x1
   48: r1 = r0
   49: if r1 == 0x0 goto +0x2
   50: r2 = 0x1
   51: lock *(u64 *)(r1 + 0x0) += r2
   52: w0 = 0x0
   53: exit
   54: w0 = 0x0
   55: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 30: Call BranchRecords.Store
        ; insn 41: Call BranchRecords.Store
        ; insn 43: MapFd answers

BranchRecords.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[answers] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd answers
