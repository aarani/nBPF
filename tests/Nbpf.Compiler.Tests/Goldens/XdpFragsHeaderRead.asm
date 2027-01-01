object Nbpf.Compiler.Fixtures.XdpFragsHeaderRead

XdpFragsHeaderRead.AfterBytesWereStored:  ; 45 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x7
    6: r1 = *(u64 *)(r7 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r1
    8: r1 = *(u64 *)(r7 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r1
   10: w1 = *(u32 *)(r7 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x2
   14: exit
   15: *(u32 *)(r10 - 0x28) = 0x0
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x28
   20: call 0x1
   21: r8 = r0
   22: if r8 == 0x0 goto +0x14
   23: w1 = *(u32 *)(r10 - 0xc)
   24: r1 = be32 r1
   25: *(u32 *)(r8 + 0x0) = w1
   26: *(u32 *)(r10 - 0x20) = 0x4030201
   27: r1 = r6
   28: r2 = 0x1a
   29: r3 = r10
   30: r3 += -0x20
   31: r4 = 0x4
   32: call 0xbe
   33: if r0 != 0x0 goto +0x9
   34: w1 = *(u32 *)(r10 - 0xc)
   35: r1 = be32 r1
   36: *(u32 *)(r8 + 0x4) = w1
   37: w1 = *(u32 *)(r7 + 0x1a)
   38: r1 = be32 r1
   39: *(u32 *)(r8 + 0x8) = w1
   40: *(u32 *)(r8 + 0xc) = 0x1
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 16: MapFd seen
