object Nbpf.Compiler.Fixtures.KfuncMemory

KfuncMemory.OnTest:  ; 59 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x2e
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: if r1 != r2 goto +0x29
   16: *(u32 *)(r10 - 0x18) = 0x0
   17: r1 = map[masks] ll
   19: r2 = r10
   20: r2 += -0x18
   21: call 0x1
   22: r6 = r0
   23: if r6 == 0x0 goto +0x1f
   24: r1 = r6
   25: call kfunc bpf_cpumask_weight
   26: r1 = r0
   27: w1 = w1
   28: r2 = r1
   29: r1 = 0x0
   30: call KfuncMemory.Store
   31: r2 = r6
   32: r1 = 0x0
   33: call kfunc bpf_cpumask_test_cpu
   34: r1 = r0
   35: w2 = 0x1
   36: if w1 > 0x0 goto +0x1
   37: w2 = 0x0
   38: w1 = w2
   39: r1 <<= 0x20
   40: r1 s>>= 0x20
   41: r2 = r1
   42: r1 = 0x1
   43: call KfuncMemory.Store
   44: r1 = r6
   45: call kfunc bpf_cpumask_first
   46: r1 = r0
   47: w1 = w1
   48: r2 = 0x1
   49: r1 += r2
   50: r2 = r1
   51: r1 = 0x2
   52: call KfuncMemory.Store
   53: w0 = 0x0
   54: exit
   55: w0 = 0x0
   56: exit
   57: w0 = 0x0
   58: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 17: MapFd masks
        ; insn 25: Kfunc bpf_cpumask_weight
        ; insn 30: Call KfuncMemory.Store
        ; insn 33: Kfunc bpf_cpumask_test_cpu
        ; insn 43: Call KfuncMemory.Store
        ; insn 45: Kfunc bpf_cpumask_first
        ; insn 52: Call KfuncMemory.Store

KfuncMemory.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
