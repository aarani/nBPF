object Nbpf.Compiler.Fixtures.StreamWithoutArguments

StreamWithoutArguments.Line:  ; 13 slots, stack 8 bytes (0 spilled)
    0: r2 = global[__str0] ll
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = 0x1
    4: r3 = r10
    5: r3 += -0x8
    6: r4 = 0x8
    7: call kfunc bpf_stream_vprintk
    8: if w0 != 0x0 goto +0x2
    9: w0 = 0x2
   10: exit
   11: w0 = 0x1
   12: exit
        ; insn 0: GlobalData __str0
        ; insn 7: Kfunc bpf_stream_vprintk
