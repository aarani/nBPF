object Nbpf.Compiler.Fixtures.RefuseOpenByReturn

RefuseOpenByReturn.Open:  ; 44 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r1 = *(u64 *)(r6 + 0x8)
    3: w8 = w1
    4: if w8 != 0x0 goto +0x25
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u64 *)(r10 - 0x8) = 0x0
    7: r1 = r10
    8: r1 += -0x10
    9: r2 = 0x10
   10: call 0x10
   11: r1 = *(u64 *)(r10 - 0x10)
   12: r2 = global[ExpectedLow] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: if r1 != r2 goto +0x8
   16: r1 = *(u64 *)(r10 - 0x8)
   17: r2 = global[ExpectedHigh] ll
   19: r2 = *(u64 *)(r2 + 0x0)
   20: w3 = 0x1
   21: if r1 == r2 goto +0x1
   22: w3 = 0x0
   23: goto +0x1
   24: w3 = 0x0
   25: if w3 == 0x0 goto +0xe
   26: if r7 == 0x0 goto +0xd
   27: r1 = *(u64 *)(r6 + 0x8)
   28: if w1 != 0x0 goto +0xb
   29: *(u32 *)(r10 - 0x18) = 0x0
   30: r1 = map[refused] ll
   32: r2 = r10
   33: r2 += -0x18
   34: call 0x1
   35: if r0 == 0x0 goto +0x2
   36: r1 = 0x1
   37: lock *(u64 *)(r0 + 0x0) += r1
   38: w0 = -0x1
   39: exit
   40: w0 = 0x0
   41: exit
   42: r0 = r8
   43: exit
        ; insn 12: GlobalData ExpectedLow
        ; insn 17: GlobalData ExpectedHigh
        ; insn 30: MapFd refused
