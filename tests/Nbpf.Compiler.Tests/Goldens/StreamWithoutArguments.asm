object Nbpf.Compiler.Fixtures.StreamWithoutArguments

StreamWithoutArguments.Line:  ; 15 slots, stack 8 bytes (0 spilled)
    0: r1 = global[__str0] ll
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r2 = r1
    4: r1 = 0x1
    5: r3 = r10
    6: r3 += -0x8
    7: r4 = 0x8
    8: call kfunc bpf_stream_vprintk
    9: r1 = r0
   10: if w1 != 0x0 goto +0x2
   11: w0 = 0x2
   12: exit
   13: w0 = 0x1
   14: exit
        ; insn 0: GlobalData __str0
        ; insn 8: Kfunc bpf_stream_vprintk
