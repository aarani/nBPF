object Nbpf.Compiler.Fixtures.XdpFragsHeaderRead

XdpFragsHeaderRead.AfterBytesWereStored:  ; 58 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x30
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
   22: if r8 == 0x0 goto +0x1d
   23: w1 = *(u32 *)(r10 - 0xc)
   24: w1 = w1
   25: r1 = be32 r1
   26: *(u32 *)(r8 + 0x0) = w1
   27: w1 = 0x1020304
   28: w1 = w1
   29: r1 = be32 r1
   30: *(u32 *)(r10 - 0x20) = w1
   31: r1 = r6
   32: r2 = 0x1a
   33: r3 = r10
   34: r3 += -0x20
   35: r4 = 0x4
   36: call 0xbe
   37: r1 = r0
   38: if r1 != 0x0 goto +0xb
   39: w1 = *(u32 *)(r10 - 0xc)
   40: w1 = w1
   41: r1 = be32 r1
   42: *(u32 *)(r8 + 0x4) = w1
   43: w1 = *(u32 *)(r7 + 0x1a)
   44: w1 = w1
   45: r1 = be32 r1
   46: *(u32 *)(r8 + 0x8) = w1
   47: *(u32 *)(r8 + 0xc) = 0x1
   48: w0 = 0x1
   49: exit
   50: w0 = 0x0
   51: exit
   52: w0 = 0x0
   53: exit
   54: *(u64 *)(r10 - 0x18) = 0x0
   55: *(u64 *)(r10 - 0x10) = 0x0
   56: *(u32 *)(r10 - 0x8) = 0x0
   57: goto -0x2d
        ; insn 16: MapFd seen
