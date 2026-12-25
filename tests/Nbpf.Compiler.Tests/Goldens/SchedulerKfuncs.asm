object Nbpf.Compiler.Fixtures.SchedulerKfuncs

Queueing.SelectCpu:  ; 15 slots, stack 8 bytes (0 spilled)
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

Queueing.Enqueue:  ; 21 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r7 = *(u64 *)(r1 + 0x8)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[calls] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: r1 = r0
    9: if r1 == 0x0 goto +0x2
   10: r2 = 0x1
   11: lock *(u64 *)(r1 + 0x0) += r2
   12: r1 = 0x2a
   13: r2 = 0x1312d00
   14: r3 = r2
   15: r2 = r1
   16: r1 = r6
   17: r4 = r7
   18: call kfunc scx_bpf_dsq_insert
   19: r0 = 0x0
   20: exit
        ; insn 3: MapFd calls
        ; insn 18: Kfunc scx_bpf_dsq_insert

Queueing.Dispatch:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2a
    1: call kfunc scx_bpf_dsq_move_to_local
    2: r0 = 0x0
    3: exit
        ; insn 1: Kfunc scx_bpf_dsq_move_to_local

Queueing.Init:  ; 40 slots, stack 32 bytes (0 spilled)
    0: r1 = 0x2a
    1: r2 = -0x1
    2: call kfunc scx_bpf_create_dsq
    3: r6 = r0
    4: if w6 == 0x0 goto +0x21
    5: w1 = w6
    6: r1 <<= 0x20
    7: r1 s>>= 0x20
    8: r2 = global[__str1] ll
   10: *(u64 *)(r10 - 0x8) = r1
   11: r1 = r2
   12: r2 = r10
   13: r2 += -0x8
   14: r3 = 0x8
   15: call kfunc scx_bpf_error_bstr
   16: r1 = global[__str3] ll
   18: *(u64 *)(r10 - 0x10) = 0x0
   19: r2 = r10
   20: r2 += -0x10
   21: r3 = 0x8
   22: call kfunc scx_bpf_error_bstr
   23: r1 = global[__str3] ll
   25: *(u64 *)(r10 - 0x18) = 0x0
   26: r2 = r10
   27: r2 += -0x18
   28: r3 = 0x8
   29: call kfunc scx_bpf_dump_bstr
   30: r1 = 0x1
   31: r2 = global[__str3] ll
   33: *(u64 *)(r10 - 0x20) = 0x0
   34: r3 = r10
   35: r3 += -0x20
   36: r4 = 0x8
   37: call kfunc scx_bpf_exit_bstr
   38: w0 = w6
   39: exit
        ; insn 2: Kfunc scx_bpf_create_dsq
        ; insn 8: GlobalData __str1
        ; insn 15: Kfunc scx_bpf_error_bstr
        ; insn 16: GlobalData __str3
        ; insn 22: Kfunc scx_bpf_error_bstr
        ; insn 23: GlobalData __str3
        ; insn 29: Kfunc scx_bpf_dump_bstr
        ; insn 31: GlobalData __str3
        ; insn 37: Kfunc scx_bpf_exit_bstr
