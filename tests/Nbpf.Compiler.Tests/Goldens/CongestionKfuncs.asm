object Nbpf.Compiler.Fixtures.CongestionKfuncs

Reno.Init:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd calls

Reno.CongAvoid:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r4 = *(u64 *)(r1 + 0x0)
    1: r2 = *(u64 *)(r1 + 0x8)
    2: w2 = w2
    3: r1 = *(u64 *)(r1 + 0x10)
    4: w3 = w1
    5: r1 = r4
    6: call kfunc tcp_reno_cong_avoid
    7: r0 = 0x0
    8: exit
        ; insn 6: Kfunc tcp_reno_cong_avoid

Reno.Ssthresh:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call kfunc tcp_reno_ssthresh
    2: w0 = w0
    3: exit
        ; insn 1: Kfunc tcp_reno_ssthresh

Reno.UndoCwnd:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call kfunc tcp_reno_undo_cwnd
    2: w0 = w0
    3: exit
        ; insn 1: Kfunc tcp_reno_undo_cwnd
