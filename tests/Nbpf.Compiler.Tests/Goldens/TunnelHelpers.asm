object Nbpf.Compiler.Fixtures.TunnelHelpers

TunnelHelpers.Encapsulate:  ; 35 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x20) = 0x0
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: *(u8 *)(r10 - 0x20) = 0x45
    5: w2 = *(u32 *)(r1 + 0x0)
    6: w2 += 0x1c
    7: w2 &= 0xffff
    8: r2 = be16 r2
    9: *(u16 *)(r10 - 0x1e) = w2
   10: *(u16 *)(r10 - 0xc) = 0xc111
   11: *(u16 *)(r10 - 0xa) = 0xc111
   12: w2 = *(u32 *)(r1 + 0x0)
   13: w2 += 0x8
   14: w2 &= 0xffff
   15: r2 = be16 r2
   16: *(u16 *)(r10 - 0x8) = w2
   17: *(u8 *)(r10 - 0x18) = 0x40
   18: *(u8 *)(r10 - 0x17) = 0x11
   19: *(u32 *)(r10 - 0x14) = 0x100007f
   20: *(u32 *)(r10 - 0x10) = 0x100007f
   21: r2 = 0x2
   22: r3 = r10
   23: r3 += -0x20
   24: r4 = 0x1c
   25: call 0x49
   26: r6 = r0
   27: r2 = r6
   28: r1 = 0x0
   29: call TunnelHelpers.Set
   30: if r6 != 0x0 goto +0x2
   31: w0 = 0x80
   32: exit
   33: w0 = 0x2
   34: exit
        ; insn 29: Call TunnelHelpers.Set

TunnelHelpers.Set:  ; 11 slots, stack 8 bytes (0 spilled)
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
