object Nbpf.Compiler.Fixtures.ClockSamples

ClockSamples.Sample:  ; 72 slots, stack 48 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x3a
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x35
   17: *(u32 *)(r10 - 0x30) = 0x0
   18: r1 = map[seen] ll
   20: r2 = r10
   21: r2 += -0x30
   22: call 0x1
   23: r1 = r0
   24: if r1 == 0x0 goto +0x2
   25: r2 = 0x1
   26: lock *(u64 *)(r1 + 0x0) += r2
   27: r1 = 0x1
   28: if w1 != 0x0 goto +0x2
   29: r1 = *(u64 *)(r6 + 0x100)
   30: goto +0x2
   31: r2 = *(u64 *)(r6 + 0x80)
   32: r1 = r2
   33: r2 = r1
   34: r1 = 0x1
   35: call ClockSamples.Store
   36: r1 = 0x1
   37: if w1 != 0x0 goto +0x2
   38: r1 = *(u64 *)(r6 + 0xf8)
   39: goto +0x2
   40: r2 = *(u64 *)(r6 + 0x98)
   41: r1 = r2
   42: r2 = r1
   43: r1 = 0x2
   44: call ClockSamples.Store
   45: r1 = 0x1
   46: if w1 != 0x0 goto +0x2
   47: r1 = *(u64 *)(r6 + 0x110)
   48: goto +0x2
   49: r2 = *(u64 *)(r6 + 0xa8)
   50: r1 = r2
   51: r2 = r1
   52: r1 = 0x3
   53: call ClockSamples.Store
   54: *(u64 *)(r10 - 0x28) = 0x0
   55: *(u64 *)(r10 - 0x20) = 0x0
   56: *(u64 *)(r10 - 0x18) = 0x0
   57: r1 = r6
   58: r2 = r10
   59: r2 += -0x28
   60: r3 = 0x18
   61: call 0x38
   62: r1 = r0
   63: if r1 != 0x0 goto +0x4
   64: r1 = *(u64 *)(r10 - 0x28)
   65: r2 = r1
   66: r1 = 0x4
   67: call ClockSamples.Store
   68: w0 = 0x0
   69: exit
   70: w0 = 0x0
   71: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: MapFd seen
        ; insn 27: CoreFieldExists pt_regs.di
        ; insn 35: Call ClockSamples.Store
        ; insn 36: CoreFieldExists pt_regs.di
        ; insn 44: Call ClockSamples.Store
        ; insn 45: CoreFieldExists pt_regs.di
        ; insn 53: Call ClockSamples.Store
        ; insn 67: Call ClockSamples.Store

ClockSamples.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
