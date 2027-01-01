object Nbpf.Compiler.Fixtures.KfuncMemory

KfuncMemory.OnTest:  ; 47 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x22
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: if r1 != r2 goto +0x1d
   16: *(u32 *)(r10 - 0x18) = 0x0
   17: r1 = map[masks] ll
   19: r2 = r10
   20: r2 += -0x18
   21: call 0x1
   22: r6 = r0
   23: if r6 == 0x0 goto +0x15
   24: r1 = r6
   25: call kfunc bpf_cpumask_weight
   26: w2 = w0
   27: r1 = 0x0
   28: call KfuncMemory.Store
   29: r2 = r6
   30: r1 = 0x0
   31: call kfunc bpf_cpumask_test_cpu
   32: w2 = 0x1
   33: if w0 > 0x0 goto +0x1
   34: w2 = 0x0
   35: r2 <<= 0x20
   36: r2 s>>= 0x20
   37: r1 = 0x1
   38: call KfuncMemory.Store
   39: r1 = r6
   40: call kfunc bpf_cpumask_first
   41: w2 = w0
   42: r2 += 0x1
   43: r1 = 0x2
   44: call KfuncMemory.Store
   45: w0 = 0x0
   46: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 17: MapFd masks
        ; insn 25: Kfunc bpf_cpumask_weight
        ; insn 28: Call KfuncMemory.Store
        ; insn 31: Kfunc bpf_cpumask_test_cpu
        ; insn 38: Call KfuncMemory.Store
        ; insn 40: Kfunc bpf_cpumask_first
        ; insn 44: Call KfuncMemory.Store

KfuncMemory.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
