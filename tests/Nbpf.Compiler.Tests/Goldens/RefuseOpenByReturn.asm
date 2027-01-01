object Nbpf.Compiler.Fixtures.RefuseOpenByReturn

RefuseOpenByReturn.Open:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r1 = *(u64 *)(r6 + 0x8)
    3: w8 = w1
    4: if w8 != 0x0 goto +0x12
    5: call RefuseOpenByReturn.IsTheTest
    6: if w0 == 0x0 goto +0xe
    7: if r7 == 0x0 goto +0xd
    8: r1 = *(u64 *)(r6 + 0x8)
    9: if w1 != 0x0 goto +0xb
   10: *(u32 *)(r10 - 0x8) = 0x0
   11: r1 = map[refused] ll
   13: r2 = r10
   14: r2 += -0x8
   15: call 0x1
   16: if r0 == 0x0 goto +0x2
   17: r1 = 0x1
   18: lock *(u64 *)(r0 + 0x0) += r1
   19: w0 = -0x1
   20: exit
   21: w0 = 0x0
   22: exit
   23: r0 = r8
   24: exit
        ; insn 5: Call RefuseOpenByReturn.IsTheTest
        ; insn 11: MapFd refused

RefuseOpenByReturn.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
