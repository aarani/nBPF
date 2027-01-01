object Nbpf.Compiler.Fixtures.ClockSamples

ClockSamples.Sample:  ; 61 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x2f
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x2a
   17: *(u32 *)(r10 - 0x30) = 0x0
   18: r1 = map[seen] ll
   20: r2 = r10
   21: r2 += -0x30
   22: call 0x1
   23: if r0 == 0x0 goto +0x2
   24: r1 = 0x1
   25: lock *(u64 *)(r0 + 0x0) += r1
   26: r1 = 0x1
   27: if w1 != 0x0 goto +0x2
   28: r2 = *(u64 *)(r6 + 0x100)
   29: goto +0x1
   30: r2 = *(u64 *)(r6 + 0x80)
   31: r1 = 0x1
   32: call ClockSamples.Store
   33: r1 = 0x1
   34: if w1 != 0x0 goto +0x2
   35: r2 = *(u64 *)(r6 + 0xf8)
   36: goto +0x1
   37: r2 = *(u64 *)(r6 + 0x98)
   38: r1 = 0x2
   39: call ClockSamples.Store
   40: r1 = 0x1
   41: if w1 != 0x0 goto +0x2
   42: r2 = *(u64 *)(r6 + 0x110)
   43: goto +0x1
   44: r2 = *(u64 *)(r6 + 0xa8)
   45: r1 = 0x3
   46: call ClockSamples.Store
   47: *(u64 *)(r10 - 0x28) = 0x0
   48: *(u64 *)(r10 - 0x20) = 0x0
   49: *(u64 *)(r10 - 0x18) = 0x0
   50: r1 = r6
   51: r2 = r10
   52: r2 += -0x28
   53: r3 = 0x18
   54: call 0x38
   55: if r0 != 0x0 goto +0x3
   56: r2 = *(u64 *)(r10 - 0x28)
   57: r1 = 0x4
   58: call ClockSamples.Store
   59: w0 = 0x0
   60: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: MapFd seen
        ; insn 26: CoreFieldExists pt_regs.di
        ; insn 32: Call ClockSamples.Store
        ; insn 33: CoreFieldExists pt_regs.di
        ; insn 39: Call ClockSamples.Store
        ; insn 40: CoreFieldExists pt_regs.di
        ; insn 46: Call ClockSamples.Store
        ; insn 58: Call ClockSamples.Store

ClockSamples.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
