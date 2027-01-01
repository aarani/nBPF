object Nbpf.Compiler.Fixtures.SchedulerSuffixedKfuncs

Suffixed.SelectCpu:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r4 = *(u64 *)(r1 + 0x0)
    1: r2 = *(u64 *)(r1 + 0x8)
    2: w2 = w2
    3: r3 = *(u64 *)(r1 + 0x10)
    4: *(u8 *)(r10 - 0x8) = 0x0
    5: r1 = r4
    6: r4 = r10
    7: r4 += -0x8
    8: call kfunc scx_bpf_select_cpu_dfl
    9: w0 = w0
   10: exit
        ; insn 8: Kfunc scx_bpf_select_cpu_dfl

Suffixed.Enqueue:  ; 18 slots, stack 8 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r4 = *(u64 *)(r1 + 0x8)
    2: r1 = r2
    3: r2 = 0x2a
    4: r3 = 0x1312d00
    5: call kfunc scx_bpf_dsq_insert___v2
    6: if w0 == 0x0 goto +0x9
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[calls] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: if r0 == 0x0 goto +0x2
   14: r1 = 0x1
   15: lock *(u64 *)(r0 + 0x0) += r1
   16: r0 = 0x0
   17: exit
        ; insn 5: Kfunc scx_bpf_dsq_insert___v2
        ; insn 8: MapFd calls

Suffixed.Dispatch:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = 0x2a
    2: call kfunc scx_bpf_dsq_move_to_local
    3: if w6 s>= 0x0 goto +0x1
    4: call kfunc scx_bpf_reenqueue_local___v2
    5: r0 = 0x0
    6: exit
        ; insn 2: Kfunc scx_bpf_dsq_move_to_local
        ; insn 4: Kfunc scx_bpf_reenqueue_local___v2

Suffixed.Init:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2a
    1: r2 = -0x1
    2: call kfunc scx_bpf_create_dsq
    3: w0 = w0
    4: exit
        ; insn 2: Kfunc scx_bpf_create_dsq
