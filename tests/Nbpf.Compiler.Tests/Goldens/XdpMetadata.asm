object Nbpf.Compiler.Fixtures.XdpMetadata

XdpMetadata.Tag:  ; 56 slots, stack 0 bytes (0 spilled)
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
   17: if r1 != 0x0 goto +0x24
   18: w1 = *(u32 *)(r6 + 0x8)
   19: w2 = *(u32 *)(r6 + 0x0)
   20: r3 = r1
   21: r3 += 0x8
   22: if r3 <= r2 goto +0x2
   23: w0 = 0x2
   24: exit
   25: r2 = r1
   26: *(u32 *)(r2 + 0x0) = 0x6e627066
   27: r8 = r1
   28: r1 = 0x8
   29: r2 = r8
   30: r2 += r1
   31: w1 = *(u32 *)(r6 + 0x0)
   32: if r2 <= r1 goto +0x2
   33: w0 = 0x2
   34: exit
   35: r1 = 0x4
   36: r2 = r8
   37: r2 += r1
   38: *(u32 *)(r2 + 0x0) = w7
   39: w1 = *(u32 *)(r8 + 0x0)
   40: w1 = w1
   41: r2 = r1
   42: r1 = 0x0
   43: call XdpMetadata.Set
   44: r1 = 0x4
   45: r2 = r8
   46: r2 += r1
   47: w1 = *(u32 *)(r2 + 0x0)
   48: w1 = w1
   49: r2 = r1
   50: r1 = 0x1
   51: call XdpMetadata.Set
   52: w0 = 0x2
   53: exit
   54: w0 = 0x2
   55: exit
        ; insn 43: Call XdpMetadata.Set
        ; insn 51: Call XdpMetadata.Set

XdpMetadata.ReadTag:  ; 39 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x8c)
    1: w3 = *(u32 *)(r1 + 0x4c)
    2: r4 = r2
    3: r6 = r4
    4: r6 += 0x8
    5: if r6 > r3 goto +0x1f
    6: r3 = *(u64 *)(r4 + 0x0)
    7: *(u64 *)(r10 - 0x8) = r3
    8: goto +0x2
    9: w0 = 0x0
   10: exit
   11: r6 = r2
   12: r2 = 0x4
   13: r3 = r6
   14: r3 += r2
   15: w1 = *(u32 *)(r1 + 0x4c)
   16: if r3 <= r1 goto +0x2
   17: w0 = 0x0
   18: exit
   19: r1 = *(u64 *)(r10 - 0x8)
   20: w1 = w1
   21: w1 = w1
   22: r2 = r1
   23: r1 = 0x2
   24: call XdpMetadata.Set
   25: r1 = *(u64 *)(r10 - 0x8)
   26: r1 >>= 0x20
   27: r2 = r1
   28: r1 = 0x3
   29: call XdpMetadata.Set
   30: w1 = *(u32 *)(r6 + 0x0)
   31: w1 = w1
   32: r2 = r1
   33: r1 = 0x4
   34: call XdpMetadata.Set
   35: w0 = 0x0
   36: exit
   37: *(u64 *)(r10 - 0x8) = 0x0
   38: goto -0x1e
        ; insn 24: Call XdpMetadata.Set
        ; insn 29: Call XdpMetadata.Set
        ; insn 34: Call XdpMetadata.Set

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
