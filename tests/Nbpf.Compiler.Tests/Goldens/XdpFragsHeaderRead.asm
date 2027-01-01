object Nbpf.Compiler.Fixtures.XdpFragsHeaderRead

XdpFragsHeaderRead.AfterBytesWereStored:  ; 40 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 <= r1 goto +0x2
    6: w0 = 0x2
    7: exit
    8: w1 = *(u32 *)(r7 + 0x1a)
    9: *(u32 *)(r10 - 0x10) = w1
   10: *(u32 *)(r10 - 0x18) = 0x0
   11: r1 = map[seen] ll
   13: r2 = r10
   14: r2 += -0x18
   15: call 0x1
   16: r8 = r0
   17: if r8 == 0x0 goto +0x14
   18: w1 = *(u32 *)(r7 + 0x1a)
   19: r1 = be32 r1
   20: *(u32 *)(r8 + 0x0) = w1
   21: *(u32 *)(r10 - 0x8) = 0x4030201
   22: r1 = r6
   23: r2 = 0x1a
   24: r3 = r10
   25: r3 += -0x8
   26: r4 = 0x4
   27: call 0xbe
   28: if r0 != 0x0 goto +0x9
   29: w1 = *(u32 *)(r10 - 0x10)
   30: r1 = be32 r1
   31: *(u32 *)(r8 + 0x4) = w1
   32: w1 = *(u32 *)(r7 + 0x1a)
   33: r1 = be32 r1
   34: *(u32 *)(r8 + 0x8) = w1
   35: *(u32 *)(r8 + 0xc) = 0x1
   36: w0 = 0x1
   37: exit
   38: w0 = 0x0
   39: exit
        ; insn 11: MapFd seen
