object Nbpf.Compiler.Fixtures.SchedulerSuffixedKfuncs

Suffixed.SelectCpu:  ; 15 slots, stack 8 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r3 = *(u64 *)(r1 + 0x8)
    2: w3 = w3
    3: r1 = *(u64 *)(r1 + 0x10)
    4: *(u8 *)(r10 - 0x8) = 0x0
    5: r0 = r1
    6: r1 = r2
    7: r2 = r3
    8: r3 = r0
    9: r4 = r10
   10: r4 += -0x8
   11: call kfunc scx_bpf_select_cpu_dfl
   12: r1 = r0
   13: w0 = w1
   14: exit
        ; insn 11: Kfunc scx_bpf_select_cpu_dfl

Suffixed.Enqueue:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r1 = *(u64 *)(r1 + 0x8)
    2: r3 = 0x2a
    3: r4 = 0x1312d00
    4: r0 = r1
    5: r1 = r2
    6: r2 = r3
    7: r3 = r4
    8: r4 = r0
    9: call kfunc scx_bpf_dsq_insert___v2
   10: r1 = r0
   11: if w1 == 0x0 goto +0xa
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: r1 = map[calls] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r1 = r0
   19: if r1 == 0x0 goto +0x2
   20: r2 = 0x1
   21: lock *(u64 *)(r1 + 0x0) += r2
   22: r0 = 0x0
   23: exit
        ; insn 9: Kfunc scx_bpf_dsq_insert___v2
        ; insn 13: MapFd calls

Suffixed.Dispatch:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: w6 = w1
    2: r1 = 0x2a
    3: call kfunc scx_bpf_dsq_move_to_local
    4: if w6 s>= 0x0 goto +0x1
    5: call kfunc scx_bpf_reenqueue_local___v2
    6: r0 = 0x0
    7: exit
        ; insn 3: Kfunc scx_bpf_dsq_move_to_local
        ; insn 5: Kfunc scx_bpf_reenqueue_local___v2

Suffixed.Init:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2a
    1: r2 = -0x1
    2: call kfunc scx_bpf_create_dsq
    3: r1 = r0
    4: w0 = w1
    5: exit
        ; insn 2: Kfunc scx_bpf_create_dsq
