object Nbpf.Compiler.Fixtures.RefuseOpenByReturn

RefuseOpenByReturn.Open:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r1 = *(u64 *)(r6 + 0x8)
    3: w8 = w1
    4: if w8 != 0x0 goto +0x15
    5: call RefuseOpenByReturn.IsTheTest
    6: r1 = r0
    7: if w1 == 0x0 goto +0x10
    8: if r7 == 0x0 goto +0xf
    9: r1 = *(u64 *)(r6 + 0x8)
   10: w1 = w1
   11: if w1 != 0x0 goto +0xc
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: r1 = map[refused] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r1 = r0
   19: if r1 == 0x0 goto +0x2
   20: r2 = 0x1
   21: lock *(u64 *)(r1 + 0x0) += r2
   22: w0 = -0x1
   23: exit
   24: w0 = 0x0
   25: exit
   26: w0 = w8
   27: exit
        ; insn 5: Call RefuseOpenByReturn.IsTheTest
        ; insn 13: MapFd refused

RefuseOpenByReturn.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
