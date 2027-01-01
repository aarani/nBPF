object Nbpf.Compiler.Fixtures.ResSpinLockCounts

ResSpinLockCounts.Count:  ; 42 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x10) = 0x0
    1: r1 = map[guarded] ll
    3: r2 = r10
    4: r2 += -0x10
    5: call 0x1
    6: r6 = r0
    7: *(u32 *)(r10 - 0x10) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x10
   12: call 0x1
   13: r7 = r0
   14: if r6 == 0x0 goto +0x19
   15: if r7 == 0x0 goto +0x18
   16: r1 = r6
   17: call kfunc bpf_res_spin_lock
   18: if w0 != 0x0 goto +0x15
   19: w1 = *(u32 *)(r6 + 0x4)
   20: w1 += 0x1
   21: *(u32 *)(r6 + 0x4) = w1
   22: r1 = r6
   23: call kfunc bpf_res_spin_unlock
   24: *(u64 *)(r10 - 0x8) = 0x0
   25: r1 = r6
   26: r2 = r10
   27: r2 += -0x8
   28: call kfunc bpf_res_spin_lock_irqsave
   29: if w0 != 0x0 goto +0xa
   30: w1 = *(u32 *)(r6 + 0x4)
   31: w1 += 0x1
   32: *(u32 *)(r6 + 0x4) = w1
   33: r1 = r6
   34: r2 = r10
   35: r2 += -0x8
   36: call kfunc bpf_res_spin_unlock_irqrestore
   37: r1 = *(u64 *)(r7 + 0x0)
   38: r1 += 0x1
   39: *(u64 *)(r7 + 0x0) = r1
   40: w0 = 0x0
   41: exit
        ; insn 1: MapFd guarded
        ; insn 8: MapFd seen
        ; insn 17: Kfunc bpf_res_spin_lock
        ; insn 23: Kfunc bpf_res_spin_unlock
        ; insn 28: Kfunc bpf_res_spin_lock_irqsave
        ; insn 36: Kfunc bpf_res_spin_unlock_irqrestore
