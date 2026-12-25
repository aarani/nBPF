object Nbpf.Compiler.Fixtures.RefuseOpenByHook

RefuseOpenByHook.Count:  ; 15 slots, stack 8 bytes (0 spilled)
    0: call RefuseOpenByHook.IsTheTest
    1: r1 = r0
    2: if w1 == 0x0 goto +0xa
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r1 = map[asked] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x1
    9: r1 = r0
   10: if r1 == 0x0 goto +0x2
   11: r2 = 0x1
   12: lock *(u64 *)(r1 + 0x0) += r2
   13: w0 = 0x0
   14: exit
        ; insn 0: Call RefuseOpenByHook.IsTheTest
        ; insn 4: MapFd asked

RefuseOpenByHook.Open:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = *(u64 *)(r6 + 0x8)
    2: w7 = w1
    3: if w7 != 0x0 goto +0x9
    4: call RefuseOpenByHook.IsTheTest
    5: r1 = r0
    6: if w1 == 0x0 goto +0x2
    7: r1 = *(u64 *)(r6 + 0x0)
    8: if r1 != 0x0 goto +0x2
    9: w0 = 0x0
   10: exit
   11: w0 = -0xd
   12: exit
   13: w0 = w7
   14: exit
        ; insn 4: Call RefuseOpenByHook.IsTheTest

RefuseOpenByHook.Freed:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit

RefuseOpenByHook.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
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
