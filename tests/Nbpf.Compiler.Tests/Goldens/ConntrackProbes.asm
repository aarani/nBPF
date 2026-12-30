object Nbpf.Compiler.Fixtures.ConntrackProbes

ConntrackProbes.OnLookup:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x10)
    1: w6 = w1
    2: call ConntrackProbes.Mine
    3: r1 = r0
    4: if w1 == 0x0 goto +0x4
    5: r1 = global[sizes] ll
    7: w2 = w6
    8: lock *(u64 *)(r1 + 0x0) += r2
    9: w0 = 0x0
   10: exit
        ; insn 2: Call ConntrackProbes.Mine
        ; insn 5: GlobalData sizes

ConntrackProbes.OnReturn:  ; 9 slots, stack 0 bytes (0 spilled)
    0: call ConntrackProbes.Mine
    1: r1 = r0
    2: if w1 == 0x0 goto +0x4
    3: r1 = global[returns] ll
    5: r2 = 0x1
    6: lock *(u64 *)(r1 + 0x0) += r2
    7: w0 = 0x0
    8: exit
        ; insn 0: Call ConntrackProbes.Mine
        ; insn 3: GlobalData returns

ConntrackProbes.Mine:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
