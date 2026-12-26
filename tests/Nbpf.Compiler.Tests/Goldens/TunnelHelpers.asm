object Nbpf.Compiler.Fixtures.TunnelHelpers

TunnelHelpers.Encapsulate:  ; 51 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x20) = 0x0
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: *(u8 *)(r10 - 0x20) = 0x45
    5: w2 = *(u32 *)(r1 + 0x0)
    6: w2 += 0x1c
    7: w2 = w2
    8: w2 &= 0xffff
    9: w2 = w2
   10: r2 = be16 r2
   11: *(u16 *)(r10 - 0x1e) = w2
   12: w2 = 0x11c1
   13: w2 = w2
   14: r2 = be16 r2
   15: *(u16 *)(r10 - 0xc) = w2
   16: w2 = 0x11c1
   17: w2 = w2
   18: r2 = be16 r2
   19: *(u16 *)(r10 - 0xa) = w2
   20: w2 = *(u32 *)(r1 + 0x0)
   21: w2 += 0x8
   22: w2 = w2
   23: w2 &= 0xffff
   24: w2 = w2
   25: r2 = be16 r2
   26: *(u16 *)(r10 - 0x8) = w2
   27: *(u8 *)(r10 - 0x18) = 0x40
   28: *(u8 *)(r10 - 0x17) = 0x11
   29: w2 = 0x7f000001
   30: w2 = w2
   31: r2 = be32 r2
   32: *(u32 *)(r10 - 0x14) = w2
   33: w2 = 0x7f000001
   34: w2 = w2
   35: r2 = be32 r2
   36: *(u32 *)(r10 - 0x10) = w2
   37: r2 = 0x2
   38: r3 = r10
   39: r3 += -0x20
   40: r4 = 0x1c
   41: call 0x49
   42: r6 = r0
   43: r2 = r6
   44: r1 = 0x0
   45: call TunnelHelpers.Set
   46: if r6 != 0x0 goto +0x2
   47: w0 = 0x80
   48: exit
   49: w0 = 0x2
   50: exit
        ; insn 45: Call TunnelHelpers.Set

TunnelHelpers.Set:  ; 12 slots, stack 8 bytes (0 spilled)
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
