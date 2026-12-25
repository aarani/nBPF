object Nbpf.Compiler.Fixtures.XdpMetadata

XdpMetadata.Tag:  ; 55 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0xe
    5: if r3 > r2 goto +0x4
    6: w1 = *(u16 *)(r1 + 0xc)
    7: w1 = w1
    8: r1 = be16 r1
    9: if w1 == 0x88b5 goto +0x2
   10: w0 = 0x2
   11: exit
   12: w7 = *(u32 *)(r6 + 0xc)
   13: r1 = r6
   14: r2 = -0x8
   15: call 0x36
   16: r1 = r0
   17: if r1 != 0x0 goto +0x23
   18: w1 = *(u32 *)(r6 + 0x8)
   19: w2 = *(u32 *)(r6 + 0x0)
   20: r3 = r1
   21: r3 += 0x8
   22: if r3 <= r2 goto +0x2
   23: w0 = 0x2
   24: exit
   25: *(u32 *)(r1 + 0x0) = 0x6e627066
   26: w8 = *(u32 *)(r6 + 0x8)
   27: r1 = 0x8
   28: r2 = r8
   29: r2 += r1
   30: w1 = *(u32 *)(r6 + 0x0)
   31: if r2 <= r1 goto +0x2
   32: w0 = 0x2
   33: exit
   34: r1 = 0x4
   35: r2 = r8
   36: r2 += r1
   37: *(u32 *)(r2 + 0x0) = w7
   38: w1 = *(u32 *)(r8 + 0x0)
   39: w1 = w1
   40: r2 = r1
   41: r1 = 0x0
   42: call XdpMetadata.Set
   43: r1 = 0x4
   44: r2 = r8
   45: r2 += r1
   46: w1 = *(u32 *)(r2 + 0x0)
   47: w1 = w1
   48: r2 = r1
   49: r1 = 0x1
   50: call XdpMetadata.Set
   51: w0 = 0x2
   52: exit
   53: w0 = 0x2
   54: exit
        ; insn 42: Call XdpMetadata.Set
        ; insn 50: Call XdpMetadata.Set

XdpMetadata.ReadTag:  ; 38 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x8c)
    1: w3 = *(u32 *)(r1 + 0x4c)
    2: r4 = r2
    3: r4 += 0x8
    4: if r4 > r3 goto +0x1f
    5: r2 = *(u64 *)(r2 + 0x0)
    6: *(u64 *)(r10 - 0x8) = r2
    7: goto +0x2
    8: w0 = 0x0
    9: exit
   10: w6 = *(u32 *)(r1 + 0x8c)
   11: r2 = 0x4
   12: r3 = r6
   13: r3 += r2
   14: w1 = *(u32 *)(r1 + 0x4c)
   15: if r3 <= r1 goto +0x2
   16: w0 = 0x0
   17: exit
   18: r1 = *(u64 *)(r10 - 0x8)
   19: w1 = w1
   20: w1 = w1
   21: r2 = r1
   22: r1 = 0x2
   23: call XdpMetadata.Set
   24: r1 = *(u64 *)(r10 - 0x8)
   25: r1 >>= 0x20
   26: r2 = r1
   27: r1 = 0x3
   28: call XdpMetadata.Set
   29: w1 = *(u32 *)(r6 + 0x0)
   30: w1 = w1
   31: r2 = r1
   32: r1 = 0x4
   33: call XdpMetadata.Set
   34: w0 = 0x0
   35: exit
   36: *(u64 *)(r10 - 0x8) = 0x0
   37: goto -0x1e
        ; insn 23: Call XdpMetadata.Set
        ; insn 28: Call XdpMetadata.Set
        ; insn 33: Call XdpMetadata.Set

XdpMetadata.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
