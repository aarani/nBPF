object Nbpf.Compiler.Fixtures.RefuseOpenByHook

RefuseOpenByHook.Count:  ; 13 slots, stack 8 bytes (0 spilled)
    0: call RefuseOpenByHook.IsTheTest
    1: if w0 == 0x0 goto +0x9
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[asked] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x2
    9: r1 = 0x1
   10: lock *(u64 *)(r0 + 0x0) += r1
   11: w0 = 0x0
   12: exit
        ; insn 0: Call RefuseOpenByHook.IsTheTest
        ; insn 3: MapFd asked

RefuseOpenByHook.Open:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = *(u64 *)(r6 + 0x8)
    2: w7 = w1
    3: if w7 != 0x0 goto +0x8
    4: call RefuseOpenByHook.IsTheTest
    5: if w0 == 0x0 goto +0x2
    6: r1 = *(u64 *)(r6 + 0x0)
    7: if r1 != 0x0 goto +0x2
    8: w0 = 0x0
    9: exit
   10: w0 = -0xd
   11: exit
   12: r0 = r7
   13: exit
        ; insn 4: Call RefuseOpenByHook.IsTheTest

RefuseOpenByHook.Freed:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit

RefuseOpenByHook.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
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
