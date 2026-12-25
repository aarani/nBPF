object Nbpf.Compiler.Fixtures.FailTestRuns

FailTestRuns.Fail:  ; 22 slots, stack 16 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x8
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x3
   17: w1 = *(u32 *)(r6 + 0x0)
   18: if w1 != 0x0 goto +0x1
   19: *(u32 *)(r6 + 0x0) = -0x1c
   20: w0 = 0x0
   21: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh

FailTestRuns.Pass:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x2
    1: exit
