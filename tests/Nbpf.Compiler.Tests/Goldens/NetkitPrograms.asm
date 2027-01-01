object Nbpf.Compiler.Fixtures.NetkitPrograms

NetkitPrograms.FromPrimary:  ; 32 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x4c)
    1: w3 = *(u32 *)(r1 + 0x50)
    2: r4 = r2
    3: r4 += 0xd
    4: if r4 > r3 goto +0x19
    5: w3 = *(u8 *)(r2 + 0xc)
    6: if w3 != 0x88 goto +0x17
    7: r6 = r2
    8: w1 = *(u32 *)(r1 + 0x50)
    9: r2 = r6
   10: r2 += 0xf
   11: if r2 > r1 goto +0x12
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r1 = r0
   19: if r1 == 0x0 goto +0x4
   20: r2 = *(u64 *)(r1 + 0x0)
   21: r3 = 0x1
   22: r2 += r3
   23: *(u64 *)(r1 + 0x0) = r2
   24: w1 = *(u8 *)(r6 + 0xe)
   25: if w1 == 0xdd goto +0x2
   26: w0 = 0x0
   27: exit
   28: w0 = 0x2
   29: exit
   30: w0 = -0x1
   31: exit
        ; insn 13: MapFd seen

NetkitPrograms.FromPeer:  ; 32 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x4c)
    1: w3 = *(u32 *)(r1 + 0x50)
    2: r4 = r2
    3: r4 += 0xd
    4: if r4 > r3 goto +0x19
    5: w3 = *(u8 *)(r2 + 0xc)
    6: if w3 != 0x88 goto +0x17
    7: r6 = r2
    8: w1 = *(u32 *)(r1 + 0x50)
    9: r2 = r6
   10: r2 += 0xf
   11: if r2 > r1 goto +0x12
   12: *(u32 *)(r10 - 0x8) = 0x1
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r1 = r0
   19: if r1 == 0x0 goto +0x4
   20: r2 = *(u64 *)(r1 + 0x0)
   21: r3 = 0x1
   22: r2 += r3
   23: *(u64 *)(r1 + 0x0) = r2
   24: w1 = *(u8 *)(r6 + 0xe)
   25: if w1 == 0xdd goto +0x2
   26: w0 = 0x0
   27: exit
   28: w0 = 0x2
   29: exit
   30: w0 = -0x1
   31: exit
        ; insn 13: MapFd seen
