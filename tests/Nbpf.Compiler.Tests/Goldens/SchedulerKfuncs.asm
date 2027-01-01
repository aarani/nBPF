object Nbpf.Compiler.Fixtures.SchedulerKfuncs

Queueing.SelectCpu:  ; 11 slots, stack 8 bytes (0 spilled)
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

Queueing.Enqueue:  ; 18 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r7 = *(u64 *)(r1 + 0x8)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[calls] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x2
    9: r1 = 0x1
   10: lock *(u64 *)(r0 + 0x0) += r1
   11: r1 = r6
   12: r4 = r7
   13: r2 = 0x2a
   14: r3 = 0x1312d00
   15: call kfunc scx_bpf_dsq_insert
   16: r0 = 0x0
   17: exit
        ; insn 3: MapFd calls
        ; insn 15: Kfunc scx_bpf_dsq_insert

Queueing.Dispatch:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2a
    1: call kfunc scx_bpf_dsq_move_to_local
    2: r0 = 0x0
    3: exit
        ; insn 1: Kfunc scx_bpf_dsq_move_to_local

Queueing.Init:  ; 39 slots, stack 32 bytes (0 spilled)
    0: r1 = 0x2a
    1: r2 = -0x1
    2: call kfunc scx_bpf_create_dsq
    3: r6 = r0
    4: if w6 == 0x0 goto +0x20
    5: r2 = r6
    6: r2 <<= 0x20
    7: r2 s>>= 0x20
    8: r1 = global[__str1] ll
   10: *(u64 *)(r10 - 0x8) = r2
   11: r2 = r10
   12: r2 += -0x8
   13: r3 = 0x8
   14: call kfunc scx_bpf_error_bstr
   15: r1 = global[__str3] ll
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: r2 = r10
   19: r2 += -0x10
   20: r3 = 0x8
   21: call kfunc scx_bpf_error_bstr
   22: r1 = global[__str3] ll
   24: *(u64 *)(r10 - 0x18) = 0x0
   25: r2 = r10
   26: r2 += -0x18
   27: r3 = 0x8
   28: call kfunc scx_bpf_dump_bstr
   29: r2 = global[__str3] ll
   31: *(u64 *)(r10 - 0x20) = 0x0
   32: r1 = 0x1
   33: r3 = r10
   34: r3 += -0x20
   35: r4 = 0x8
   36: call kfunc scx_bpf_exit_bstr
   37: w0 = w6
   38: exit
        ; insn 2: Kfunc scx_bpf_create_dsq
        ; insn 8: GlobalData __str1
        ; insn 14: Kfunc scx_bpf_error_bstr
        ; insn 15: GlobalData __str3
        ; insn 21: Kfunc scx_bpf_error_bstr
        ; insn 22: GlobalData __str3
        ; insn 28: Kfunc scx_bpf_dump_bstr
        ; insn 29: GlobalData __str3
        ; insn 36: Kfunc scx_bpf_exit_bstr
