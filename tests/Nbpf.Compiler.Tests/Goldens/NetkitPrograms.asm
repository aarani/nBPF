object Nbpf.Compiler.Fixtures.NetkitPrograms

NetkitPrograms.FromPrimary:  ; 29 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x4c)
    1: w2 = *(u32 *)(r1 + 0x50)
    2: r3 = r6
    3: r3 += 0xd
    4: if r3 > r2 goto +0x16
    5: w2 = *(u8 *)(r6 + 0xc)
    6: if w2 != 0x88 goto +0x14
    7: w1 = *(u32 *)(r1 + 0x50)
    8: r2 = r6
    9: r2 += 0xf
   10: if r2 > r1 goto +0x10
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: r1 = map[seen] ll
   14: r2 = r10
   15: r2 += -0x8
   16: call 0x1
   17: if r0 == 0x0 goto +0x3
   18: r1 = *(u64 *)(r0 + 0x0)
   19: r1 += 0x1
   20: *(u64 *)(r0 + 0x0) = r1
   21: w1 = *(u8 *)(r6 + 0xe)
   22: if w1 == 0xdd goto +0x2
   23: w0 = 0x0
   24: exit
   25: w0 = 0x2
   26: exit
   27: w0 = -0x1
   28: exit
        ; insn 12: MapFd seen

NetkitPrograms.FromPeer:  ; 29 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x4c)
    1: w2 = *(u32 *)(r1 + 0x50)
    2: r3 = r6
    3: r3 += 0xd
    4: if r3 > r2 goto +0x16
    5: w2 = *(u8 *)(r6 + 0xc)
    6: if w2 != 0x88 goto +0x14
    7: w1 = *(u32 *)(r1 + 0x50)
    8: r2 = r6
    9: r2 += 0xf
   10: if r2 > r1 goto +0x10
   11: *(u32 *)(r10 - 0x8) = 0x1
   12: r1 = map[seen] ll
   14: r2 = r10
   15: r2 += -0x8
   16: call 0x1
   17: if r0 == 0x0 goto +0x3
   18: r1 = *(u64 *)(r0 + 0x0)
   19: r1 += 0x1
   20: *(u64 *)(r0 + 0x0) = r1
   21: w1 = *(u8 *)(r6 + 0xe)
   22: if w1 == 0xdd goto +0x2
   23: w0 = 0x0
   24: exit
   25: w0 = 0x2
   26: exit
   27: w0 = -0x1
   28: exit
        ; insn 12: MapFd seen
