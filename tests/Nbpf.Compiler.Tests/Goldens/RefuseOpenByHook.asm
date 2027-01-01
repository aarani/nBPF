object Nbpf.Compiler.Fixtures.RefuseOpenByHook

RefuseOpenByHook.Count:  ; 32 slots, stack 24 bytes (0 spilled)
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
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: goto +0x1
   19: w3 = 0x0
   20: if w3 == 0x0 goto +0x9
   21: *(u32 *)(r10 - 0x18) = 0x0
   22: r1 = map[asked] ll
   24: r2 = r10
   25: r2 += -0x18
   26: call 0x1
   27: if r0 == 0x0 goto +0x2
   28: r1 = 0x1
   29: lock *(u64 *)(r0 + 0x0) += r1
   30: w0 = 0x0
   31: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 22: MapFd asked

RefuseOpenByHook.Open:  ; 33 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: r1 = *(u64 *)(r6 + 0x8)
    2: w7 = w1
    3: if w7 != 0x0 goto +0x1b
    4: *(u64 *)(r10 - 0x10) = 0x0
    5: *(u64 *)(r10 - 0x8) = 0x0
    6: r1 = r10
    7: r1 += -0x10
    8: r2 = 0x10
    9: call 0x10
   10: r1 = *(u64 *)(r10 - 0x10)
   11: r2 = global[ExpectedLow] ll
   13: r2 = *(u64 *)(r2 + 0x0)
   14: if r1 != r2 goto +0x8
   15: r1 = *(u64 *)(r10 - 0x8)
   16: r2 = global[ExpectedHigh] ll
   18: r2 = *(u64 *)(r2 + 0x0)
   19: w3 = 0x1
   20: if r1 == r2 goto +0x1
   21: w3 = 0x0
   22: goto +0x1
   23: w3 = 0x0
   24: if w3 == 0x0 goto +0x2
   25: r1 = *(u64 *)(r6 + 0x0)
   26: if r1 != 0x0 goto +0x2
   27: w0 = 0x0
   28: exit
   29: w0 = -0xd
   30: exit
   31: r0 = r7
   32: exit
        ; insn 11: GlobalData ExpectedLow
        ; insn 16: GlobalData ExpectedHigh

RefuseOpenByHook.Freed:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit
