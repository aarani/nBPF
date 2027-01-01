object Nbpf.Compiler.Fixtures.FentryTest

FentryTest.Argument:  ; 29 slots, stack 24 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r6 <<= 0x20
    2: r6 s>>= 0x20
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u64 *)(r10 - 0x8) = 0x0
    5: r1 = r10
    6: r1 += -0x10
    7: r2 = 0x10
    8: call 0x10
    9: r1 = *(u64 *)(r10 - 0x10)
   10: r2 = global[ExpectedLow] ll
   12: r2 = *(u64 *)(r2 + 0x0)
   13: if r1 != r2 goto +0xd
   14: r1 = *(u64 *)(r10 - 0x8)
   15: r2 = global[ExpectedHigh] ll
   17: r2 = *(u64 *)(r2 + 0x0)
   18: if r1 != r2 goto +0x8
   19: *(u32 *)(r10 - 0x18) = 0x0
   20: r1 = map[seen] ll
   22: r2 = r10
   23: r2 += -0x18
   24: call 0x1
   25: if r0 == 0x0 goto +0x1
   26: *(u64 *)(r0 + 0x0) = r6
   27: w0 = 0x0
   28: exit
        ; insn 10: GlobalData ExpectedLow
        ; insn 15: GlobalData ExpectedHigh
        ; insn 20: MapFd seen

FentryTest.Result:  ; 32 slots, stack 24 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = *(u64 *)(r1 + 0x8)
    2: w6 *= 0x64
    3: w6 += w1
    4: r6 <<= 0x20
    5: r6 s>>= 0x20
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: r1 = r10
    9: r1 += -0x10
   10: r2 = 0x10
   11: call 0x10
   12: r1 = *(u64 *)(r10 - 0x10)
   13: r2 = global[ExpectedLow] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0xd
   17: r1 = *(u64 *)(r10 - 0x8)
   18: r2 = global[ExpectedHigh] ll
   20: r2 = *(u64 *)(r2 + 0x0)
   21: if r1 != r2 goto +0x8
   22: *(u32 *)(r10 - 0x18) = 0x1
   23: r1 = map[seen] ll
   25: r2 = r10
   26: r2 += -0x18
   27: call 0x1
   28: if r0 == 0x0 goto +0x1
   29: *(u64 *)(r0 + 0x0) = r6
   30: w0 = 0x0
   31: exit
        ; insn 13: GlobalData ExpectedLow
        ; insn 18: GlobalData ExpectedHigh
        ; insn 23: MapFd seen

FentryTest.Null:  ; 33 slots, stack 24 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r1 += 0x0
    2: r1 = *(u64 *)(r1 + 0x0)
    3: if r1 == 0x0 goto +0x2
    4: r6 = 0x1
    5: goto +0x1
    6: r6 = 0x64
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: r1 = r10
   10: r1 += -0x10
   11: r2 = 0x10
   12: call 0x10
   13: r1 = *(u64 *)(r10 - 0x10)
   14: r2 = global[ExpectedLow] ll
   16: r2 = *(u64 *)(r2 + 0x0)
   17: if r1 != r2 goto +0xd
   18: r1 = *(u64 *)(r10 - 0x8)
   19: r2 = global[ExpectedHigh] ll
   21: r2 = *(u64 *)(r2 + 0x0)
   22: if r1 != r2 goto +0x8
   23: *(u32 *)(r10 - 0x18) = 0x2
   24: r1 = map[seen] ll
   26: r2 = r10
   27: r2 += -0x18
   28: call 0x1
   29: if r0 == 0x0 goto +0x1
   30: *(u64 *)(r0 + 0x0) = r6
   31: w0 = 0x0
   32: exit
        ; insn 1: CoreFieldOffset bpf_fentry_test_t.a
        ; insn 14: GlobalData ExpectedLow
        ; insn 19: GlobalData ExpectedHigh
        ; insn 24: MapFd seen
