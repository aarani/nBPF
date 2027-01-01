object Nbpf.Compiler.Fixtures.XdpMetadata

XdpMetadata.Tag:  ; 32 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0xe
    5: if r3 > r2 goto +0x18
    6: w1 = *(u16 *)(r1 + 0xc)
    7: if w1 != 0xb588 goto +0x16
    8: w7 = *(u32 *)(r6 + 0xc)
    9: r1 = r6
   10: r2 = -0x8
   11: call 0x36
   12: if r0 != 0x0 goto +0x11
   13: w8 = *(u32 *)(r6 + 0x8)
   14: w1 = *(u32 *)(r6 + 0x0)
   15: r2 = r8
   16: r2 += 0x8
   17: if r2 > r1 goto +0xc
   18: *(u32 *)(r8 + 0x0) = 0x6e627066
   19: r1 = r8
   20: r1 += 0x8
   21: w2 = *(u32 *)(r6 + 0x0)
   22: if r1 > r2 goto +0x7
   23: *(u32 *)(r8 + 0x4) = w7
   24: w2 = *(u32 *)(r8 + 0x0)
   25: r1 = 0x0
   26: call XdpMetadata.Set
   27: w2 = *(u32 *)(r8 + 0x4)
   28: r1 = 0x1
   29: call XdpMetadata.Set
   30: w0 = 0x2
   31: exit
        ; insn 26: Call XdpMetadata.Set
        ; insn 29: Call XdpMetadata.Set

XdpMetadata.ReadTag:  ; 23 slots, stack 0 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x8c)
    1: w2 = *(u32 *)(r1 + 0x4c)
    2: r3 = r6
    3: r3 += 0x8
    4: if r3 > r2 goto +0x4
    5: r2 = r6
    6: r2 += 0x4
    7: w1 = *(u32 *)(r1 + 0x4c)
    8: if r2 <= r1 goto +0x2
    9: w0 = 0x0
   10: exit
   11: r1 = *(u64 *)(r6 + 0x0)
   12: w2 = w1
   13: r1 = 0x2
   14: call XdpMetadata.Set
   15: r2 = *(u64 *)(r6 + 0x0)
   16: r2 >>= 0x20
   17: r1 = 0x3
   18: call XdpMetadata.Set
   19: w2 = *(u32 *)(r6 + 0x0)
   20: r1 = 0x4
   21: call XdpMetadata.Set
   22: goto -0xe
        ; insn 14: Call XdpMetadata.Set
        ; insn 18: Call XdpMetadata.Set
        ; insn 21: Call XdpMetadata.Set

XdpMetadata.Set:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
