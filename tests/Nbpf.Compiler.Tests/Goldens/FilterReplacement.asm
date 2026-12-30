object Nbpf.Compiler.Fixtures.FilterReplacement

FilterReplacement.Drop:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = global[replaced] ll
    2: r2 = 0x1
    3: lock *(u64 *)(r1 + 0x0) += r2
    4: w0 = 0x1
    5: exit
        ; insn 0: GlobalData replaced

FilterReplacement.Entered:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = global[entries] ll
    2: r2 = 0x1
    3: lock *(u64 *)(r1 + 0x0) += r2
    4: w0 = 0x0
    5: exit
        ; insn 0: GlobalData entries

FilterReplacement.Left:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x8)
    1: w1 = w1
    2: r2 = global[exits] ll
    4: r3 = 0x1
    5: lock *(u64 *)(r2 + 0x0) += r3
    6: w1 = w1
    7: r1 <<= 0x20
    8: r1 s>>= 0x20
    9: r2 = global[lastReturn] ll
   11: *(u64 *)(r2 + 0x0) = r1
   12: w0 = 0x0
   13: exit
        ; insn 2: GlobalData exits
        ; insn 9: GlobalData lastReturn
