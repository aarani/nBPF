object Nbpf.Compiler.Fixtures.PacketRewrite

PacketRewrite.Rewrite:  ; 65 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x22
    4: if r3 > r2 goto +0x14
    5: r3 = r6
    6: r3 += 0x36
    7: if r3 > r2 goto +0x11
    8: w2 = *(u8 *)(r6 + 0x0)
    9: w3 = *(u8 *)(r6 + 0x6)
   10: *(u8 *)(r6 + 0x0) = w3
   11: *(u8 *)(r6 + 0x6) = w2
   12: w2 = *(u8 *)(r6 + 0x16)
   13: w2 -= 0x1
   14: *(u8 *)(r6 + 0x16) = w2
   15: *(u16 *)(r6 + 0x10) = 0x3412
   16: *(u32 *)(r6 + 0x1a) = 0x100a8c0
   17: w2 = *(u8 *)(r6 + 0xe)
   18: w2 &= 0xf0
   19: w2 |= 0x6
   20: *(u8 *)(r6 + 0xe) = w2
   21: r2 = r6
   22: r2 += 0x36
   23: w1 = *(u32 *)(r1 + 0x4)
   24: if r2 <= r1 goto +0x2
   25: w0 = 0x2
   26: exit
   27: *(u16 *)(r6 + 0x24) = 0x901f
   28: w1 = *(u8 *)(r6 + 0x2f)
   29: w1 &= 0xfe
   30: w1 |= 0x1
   31: *(u8 *)(r6 + 0x2f) = w1
   32: w1 = *(u8 *)(r6 + 0x2f)
   33: w1 &= 0xef
   34: *(u8 *)(r6 + 0x2f) = w1
   35: *(u32 *)(r10 - 0x8) = 0x0
   36: r1 = map[after] ll
   38: r2 = r10
   39: r2 += -0x8
   40: call 0x1
   41: if r0 == 0x0 goto +0x15
   42: w1 = *(u8 *)(r6 + 0x0)
   43: *(u8 *)(r0 + 0x8) = w1
   44: w1 = *(u8 *)(r6 + 0x6)
   45: *(u8 *)(r0 + 0x9) = w1
   46: w1 = *(u8 *)(r6 + 0x16)
   47: *(u8 *)(r0 + 0xa) = w1
   48: w1 = *(u16 *)(r6 + 0x10)
   49: r1 = be16 r1
   50: *(u16 *)(r0 + 0x4) = w1
   51: w1 = *(u32 *)(r6 + 0x1a)
   52: r1 = be32 r1
   53: *(u32 *)(r0 + 0x0) = w1
   54: w1 = *(u8 *)(r6 + 0xe)
   55: *(u8 *)(r0 + 0xb) = w1
   56: w1 = *(u16 *)(r6 + 0x24)
   57: r1 = be16 r1
   58: *(u16 *)(r0 + 0x6) = w1
   59: w1 = *(u8 *)(r6 + 0x2f)
   60: *(u8 *)(r0 + 0xc) = w1
   61: *(u8 *)(r0 + 0xd) = 0x1
   62: goto -0x26
   63: w0 = 0x0
   64: exit
        ; insn 36: MapFd after
