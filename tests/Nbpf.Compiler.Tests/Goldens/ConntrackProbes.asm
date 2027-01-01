object Nbpf.Compiler.Fixtures.ConntrackProbes

ConntrackProbes.OnLookup:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x10)
    1: w6 = w1
    2: call ConntrackProbes.Mine
    3: if w0 == 0x0 goto +0x3
    4: r1 = global[sizes] ll
    6: lock *(u64 *)(r1 + 0x0) += r6
    7: w0 = 0x0
    8: exit
        ; insn 2: Call ConntrackProbes.Mine
        ; insn 4: GlobalData sizes

ConntrackProbes.OnReturn:  ; 8 slots, stack 0 bytes (0 spilled)
    0: call ConntrackProbes.Mine
    1: if w0 == 0x0 goto +0x4
    2: r1 = global[returns] ll
    4: r2 = 0x1
    5: lock *(u64 *)(r1 + 0x0) += r2
    6: w0 = 0x0
    7: exit
        ; insn 0: Call ConntrackProbes.Mine
        ; insn 2: GlobalData returns

ConntrackProbes.Mine:  ; 21 slots, stack 16 bytes (0 spilled)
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
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
