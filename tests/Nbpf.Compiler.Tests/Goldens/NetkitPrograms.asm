object Nbpf.Compiler.Fixtures.NetkitPrograms

NetkitPrograms.FromPrimary:  ; 42 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x4c)
    1: w3 = *(u32 *)(r1 + 0x50)
    2: r4 = r2
    3: r4 += 0xc
    4: r6 = r4
    5: r6 += 0x1
    6: if r6 > r3 goto +0x1f
    7: w3 = *(u8 *)(r4 + 0x0)
    8: *(u8 *)(r10 - 0x8) = w3
    9: w3 = *(u8 *)(r10 - 0x8)
   10: if w3 != 0x88 goto +0x19
   11: w1 = *(u32 *)(r1 + 0x50)
   12: r2 += 0xe
   13: r3 = r2
   14: r3 += 0x1
   15: if r3 > r1 goto +0x18
   16: w1 = *(u8 *)(r2 + 0x0)
   17: *(u8 *)(r10 - 0x10) = w1
   18: *(u32 *)(r10 - 0x18) = 0x0
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x18
   23: call 0x1
   24: r1 = r0
   25: if r1 == 0x0 goto +0x4
   26: r2 = *(u64 *)(r1 + 0x0)
   27: r3 = 0x1
   28: r2 += r3
   29: *(u64 *)(r1 + 0x0) = r2
   30: w1 = *(u8 *)(r10 - 0x10)
   31: if w1 == 0xdd goto +0x2
   32: w0 = 0x0
   33: exit
   34: w0 = 0x2
   35: exit
   36: w0 = -0x1
   37: exit
   38: *(u8 *)(r10 - 0x8) = 0x0
   39: goto -0x4
   40: *(u8 *)(r10 - 0x10) = 0x0
   41: goto -0x6
        ; insn 19: MapFd seen

NetkitPrograms.FromPeer:  ; 42 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x4c)
    1: w3 = *(u32 *)(r1 + 0x50)
    2: r4 = r2
    3: r4 += 0xc
    4: r6 = r4
    5: r6 += 0x1
    6: if r6 > r3 goto +0x1f
    7: w3 = *(u8 *)(r4 + 0x0)
    8: *(u8 *)(r10 - 0x8) = w3
    9: w3 = *(u8 *)(r10 - 0x8)
   10: if w3 != 0x88 goto +0x19
   11: w1 = *(u32 *)(r1 + 0x50)
   12: r2 += 0xe
   13: r3 = r2
   14: r3 += 0x1
   15: if r3 > r1 goto +0x18
   16: w1 = *(u8 *)(r2 + 0x0)
   17: *(u8 *)(r10 - 0x10) = w1
   18: *(u32 *)(r10 - 0x18) = 0x1
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x18
   23: call 0x1
   24: r1 = r0
   25: if r1 == 0x0 goto +0x4
   26: r2 = *(u64 *)(r1 + 0x0)
   27: r3 = 0x1
   28: r2 += r3
   29: *(u64 *)(r1 + 0x0) = r2
   30: w1 = *(u8 *)(r10 - 0x10)
   31: if w1 == 0xdd goto +0x2
   32: w0 = 0x0
   33: exit
   34: w0 = 0x2
   35: exit
   36: w0 = -0x1
   37: exit
   38: *(u8 *)(r10 - 0x8) = 0x0
   39: goto -0x4
   40: *(u8 *)(r10 - 0x10) = 0x0
   41: goto -0x6
        ; insn 19: MapFd seen
