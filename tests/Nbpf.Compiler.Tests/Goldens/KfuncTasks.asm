object Nbpf.Compiler.Fixtures.KfuncTasks

KfuncTasks.OnTest:  ; 58 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x2c
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x27
   17: call 0xe
   18: r1 = r0
   19: r1 >>= 0x20
   20: w6 = w1
   21: call kfunc bpf_rcu_read_lock
   22: r1 = r6
   23: call kfunc bpf_task_from_pid
   24: r7 = r0
   25: call kfunc bpf_rcu_read_unlock
   26: if r7 == 0x0 goto +0x1b
   27: *(u32 *)(r10 - 0x20) = 0x0
   28: r1 = map[seen] ll
   30: r2 = r10
   31: r2 += -0x20
   32: call 0x1
   33: r8 = r0
   34: if r8 == 0x0 goto +0xf
   35: r1 = r7
   36: r1 += 0xaf4
   37: r3 = r1
   38: r1 = r10
   39: r1 += -0x18
   40: r2 = 0x4
   41: call 0x71
   42: w1 = *(u32 *)(r10 - 0x18)
   43: w2 = 0x1
   44: if w1 == w6 goto +0x1
   45: w2 = 0x0
   46: w1 = w2
   47: r1 <<= 0x20
   48: r1 s>>= 0x20
   49: *(u64 *)(r8 + 0x0) = r1
   50: r1 = r7
   51: call kfunc bpf_task_release
   52: w0 = 0x0
   53: exit
   54: w0 = 0x0
   55: exit
   56: w0 = 0x0
   57: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 21: Kfunc bpf_rcu_read_lock
        ; insn 23: Kfunc bpf_task_from_pid
        ; insn 25: Kfunc bpf_rcu_read_unlock
        ; insn 28: MapFd seen
        ; insn 36: CoreFieldOffset task_struct.tgid
        ; insn 51: Kfunc bpf_task_release
