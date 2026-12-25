object Nbpf.Compiler.Fixtures.FentryTest

FentryTest.Argument:  ; 10 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: w1 = w1
    2: w1 = w1
    3: r1 <<= 0x20
    4: r1 s>>= 0x20
    5: r2 = r1
    6: r1 = 0x0
    7: call FentryTest.Store
    8: w0 = 0x0
    9: exit
        ; insn 7: Call FentryTest.Store

FentryTest.Result:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: w2 = w2
    2: r1 = *(u64 *)(r1 + 0x8)
    3: w1 = w1
    4: w2 *= 0x64
    5: w2 += w1
    6: w1 = w2
    7: r1 <<= 0x20
    8: r1 s>>= 0x20
    9: r2 = r1
   10: r1 = 0x1
   11: call FentryTest.Store
   12: w0 = 0x0
   13: exit
        ; insn 11: Call FentryTest.Store

FentryTest.Null:  ; 13 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r1 += 0x0
    2: r1 = *(u64 *)(r1 + 0x0)
    3: if r1 == 0x0 goto +0x2
    4: r1 = 0x1
    5: goto +0x2
    6: r2 = 0x64
    7: r1 = r2
    8: r2 = r1
    9: r1 = 0x2
   10: call FentryTest.Store
   11: w0 = 0x0
   12: exit
        ; insn 1: CoreFieldOffset bpf_fentry_test_t.a
        ; insn 10: Call FentryTest.Store

FentryTest.Store:  ; 31 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x8) = 0x0
    4: r1 = r10
    5: r1 += -0x10
    6: r2 = 0x10
    7: call 0x10
    8: r1 = *(u64 *)(r10 - 0x10)
    9: r2 = global[ExpectedLow] ll
   11: r2 = *(u64 *)(r2 + 0x0)
   12: if r1 != r2 goto +0x10
   13: r1 = *(u64 *)(r10 - 0x8)
   14: r2 = global[ExpectedHigh] ll
   16: r2 = *(u64 *)(r2 + 0x0)
   17: if r1 != r2 goto +0xb
   18: *(u32 *)(r10 - 0x18) = w6
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x18
   23: call 0x1
   24: r1 = r0
   25: if r1 == 0x0 goto +0x1
   26: *(u64 *)(r1 + 0x0) = r7
   27: r0 = 0x0
   28: exit
   29: r0 = 0x0
   30: exit
        ; insn 9: GlobalData ExpectedLow
        ; insn 14: GlobalData ExpectedHigh
        ; insn 19: MapFd seen
