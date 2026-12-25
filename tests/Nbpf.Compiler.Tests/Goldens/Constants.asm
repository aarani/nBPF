object Nbpf.Compiler.Fixtures.Constants

Constants.Check:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r1 = global[hits] ll
    2: w1 = *(u32 *)(r1 + 0x0)
    3: w1 += 0x1
    4: r2 = global[hits] ll
    6: *(u32 *)(r2 + 0x0) = w1
    7: r1 = global[hits] ll
    9: w1 = *(u32 *)(r1 + 0x0)
   10: if w1 > 0x1900 goto +0x2
   11: w0 = 0x2
   12: exit
   13: w0 = 0x1
   14: exit
        ; insn 0: GlobalData hits
        ; insn 4: GlobalData hits
        ; insn 7: GlobalData hits
