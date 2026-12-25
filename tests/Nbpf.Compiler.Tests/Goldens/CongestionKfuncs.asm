object Nbpf.Compiler.Fixtures.CongestionKfuncs

Reno.Init:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd calls

Reno.CongAvoid:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r3 = *(u64 *)(r1 + 0x8)
    2: w3 = w3
    3: r1 = *(u64 *)(r1 + 0x10)
    4: w1 = w1
    5: r0 = r1
    6: r1 = r2
    7: r2 = r3
    8: r3 = r0
    9: call kfunc tcp_reno_cong_avoid
   10: r0 = 0x0
   11: exit
        ; insn 9: Kfunc tcp_reno_cong_avoid

Reno.Ssthresh:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call kfunc tcp_reno_ssthresh
    2: r1 = r0
    3: w0 = w1
    4: exit
        ; insn 1: Kfunc tcp_reno_ssthresh

Reno.UndoCwnd:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call kfunc tcp_reno_undo_cwnd
    2: r1 = r0
    3: w0 = w1
    4: exit
        ; insn 1: Kfunc tcp_reno_undo_cwnd
