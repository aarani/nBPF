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

FilterReplacement.Left:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x8)
    1: r2 = global[exits] ll
    3: r3 = 0x1
    4: lock *(u64 *)(r2 + 0x0) += r3
    5: r1 <<= 0x20
    6: r1 s>>= 0x20
    7: r2 = global[lastReturn] ll
    9: *(u64 *)(r2 + 0x0) = r1
   10: w0 = 0x0
   11: exit
        ; insn 1: GlobalData exits
        ; insn 7: GlobalData lastReturn
