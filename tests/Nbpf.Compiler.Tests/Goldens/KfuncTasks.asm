object Nbpf.Compiler.Fixtures.KfuncTasks

KfuncTasks.OnTest:  ; 51 slots, stack 32 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x25
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x20
   17: call 0xe
   18: r6 = r0
   19: r6 >>= 0x20
   20: call kfunc bpf_rcu_read_lock
   21: r1 = r6
   22: call kfunc bpf_task_from_pid
   23: r7 = r0
   24: call kfunc bpf_rcu_read_unlock
   25: if r7 == 0x0 goto +0x17
   26: *(u32 *)(r10 - 0x20) = 0x0
   27: r1 = map[seen] ll
   29: r2 = r10
   30: r2 += -0x20
   31: call 0x1
   32: r8 = r0
   33: if r8 == 0x0 goto +0xd
   34: r3 = r7
   35: r3 += 0xaf4
   36: r1 = r10
   37: r1 += -0x18
   38: r2 = 0x4
   39: call 0x71
   40: w1 = *(u32 *)(r10 - 0x18)
   41: w2 = 0x1
   42: if w1 == w6 goto +0x1
   43: w2 = 0x0
   44: r2 <<= 0x20
   45: r2 s>>= 0x20
   46: *(u64 *)(r8 + 0x0) = r2
   47: r1 = r7
   48: call kfunc bpf_task_release
   49: w0 = 0x0
   50: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 20: Kfunc bpf_rcu_read_lock
        ; insn 22: Kfunc bpf_task_from_pid
        ; insn 24: Kfunc bpf_rcu_read_unlock
        ; insn 27: MapFd seen
        ; insn 35: CoreFieldOffset task_struct.tgid
        ; insn 48: Kfunc bpf_task_release
