object Nbpf.Compiler.Fixtures.ResSpinLockCounts

ResSpinLockCounts.Count:  ; 52 slots, stack 16 bytes (0 spilled)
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
   14: if r6 == 0x0 goto +0x23
   15: if r7 == 0x0 goto +0x22
   16: r1 = r6
   17: call kfunc bpf_res_spin_lock
   18: r1 = r0
   19: if w1 != 0x0 goto +0x1c
   20: w1 = *(u32 *)(r6 + 0x4)
   21: w1 += 0x1
   22: *(u32 *)(r6 + 0x4) = w1
   23: r1 = r6
   24: call kfunc bpf_res_spin_unlock
   25: r1 = 0x0
   26: *(u64 *)(r10 - 0x8) = r1
   27: r1 = r6
   28: r2 = r10
   29: r2 += -0x8
   30: call kfunc bpf_res_spin_lock_irqsave
   31: r1 = r0
   32: if w1 != 0x0 goto +0xd
   33: w1 = *(u32 *)(r6 + 0x4)
   34: w1 += 0x1
   35: *(u32 *)(r6 + 0x4) = w1
   36: r1 = r6
   37: r2 = r10
   38: r2 += -0x8
   39: call kfunc bpf_res_spin_unlock_irqrestore
   40: r1 = *(u64 *)(r7 + 0x0)
   41: r2 = 0x1
   42: r1 += r2
   43: *(u64 *)(r7 + 0x0) = r1
   44: w0 = 0x0
   45: exit
   46: w0 = 0x0
   47: exit
   48: w0 = 0x0
   49: exit
   50: w0 = 0x0
   51: exit
        ; insn 1: MapFd guarded
        ; insn 8: MapFd seen
        ; insn 17: Kfunc bpf_res_spin_lock
        ; insn 24: Kfunc bpf_res_spin_unlock
        ; insn 30: Kfunc bpf_res_spin_lock_irqsave
        ; insn 39: Kfunc bpf_res_spin_unlock_irqrestore
