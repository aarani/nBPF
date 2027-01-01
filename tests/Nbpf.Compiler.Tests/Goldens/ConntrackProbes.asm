object Nbpf.Compiler.Fixtures.ConntrackProbes

ConntrackProbes.OnLookup:  ; 28 slots, stack 16 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x10)
    1: w6 = w1
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x8) = 0x0
    4: r1 = r10
    5: r1 += -0x10
    6: r2 = 0x10
    7: call 0x10
    8: r1 = *(u64 *)(r10 - 0x10)
    9: r2 = global[ExpectedLow] ll
   11: r2 = *(u64 *)(r2 + 0x0)
   12: if r1 != r2 goto +0x8
   13: r1 = *(u64 *)(r10 - 0x8)
   14: r2 = global[ExpectedHigh] ll
   16: r2 = *(u64 *)(r2 + 0x0)
   17: w3 = 0x1
   18: if r1 == r2 goto +0x1
   19: w3 = 0x0
   20: goto +0x1
   21: w3 = 0x0
   22: if w3 == 0x0 goto +0x3
   23: r1 = global[sizes] ll
   25: lock *(u64 *)(r1 + 0x0) += r6
   26: w0 = 0x0
   27: exit
        ; insn 9: GlobalData ExpectedLow
        ; insn 14: GlobalData ExpectedHigh
        ; insn 23: GlobalData sizes

ConntrackProbes.OnReturn:  ; 27 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: goto +0x1
   19: w3 = 0x0
   20: if w3 == 0x0 goto +0x4
   21: r1 = global[returns] ll
   23: r2 = 0x1
   24: lock *(u64 *)(r1 + 0x0) += r2
   25: w0 = 0x0
   26: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 21: GlobalData returns
