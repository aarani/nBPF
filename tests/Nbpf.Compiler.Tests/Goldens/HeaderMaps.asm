object Nbpf.Compiler.Fixtures.HeaderMaps

HeaderMaps.Keep:  ; 66 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0xe
    4: if r1 <= r7 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u16 *)(r6 + 0xc)
    8: w1 = w1
    9: r1 = be16 r1
   10: if w1 != 0x800 goto +0x16
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: r1 = map[ipv4] ll
   14: r2 = r10
   15: r2 += -0x8
   16: call 0x1
   17: r1 = r0
   18: if r1 == 0x0 goto +0x2d
   19: r2 = r6
   20: r2 += 0x22
   21: if r2 > r7 goto +0x7
   22: r2 = *(u64 *)(r6 + 0xe)
   23: *(u64 *)(r1 + 0x0) = r2
   24: r2 = *(u64 *)(r6 + 0x16)
   25: *(u64 *)(r1 + 0x8) = r2
   26: w2 = *(u32 *)(r6 + 0x1e)
   27: *(u32 *)(r1 + 0x10) = w2
   28: goto +0x3
   29: *(u64 *)(r1 + 0x0) = 0x0
   30: *(u64 *)(r1 + 0x8) = 0x0
   31: *(u32 *)(r1 + 0x10) = 0x0
   32: goto +0x1f
   33: w1 = *(u16 *)(r6 + 0xc)
   34: w1 = w1
   35: r1 = be16 r1
   36: if w1 != 0x86dd goto +0x1b
   37: *(u32 *)(r10 - 0x8) = 0x0
   38: r1 = map[ipv6] ll
   40: r2 = r10
   41: r2 += -0x8
   42: call 0x1
   43: r1 = r0
   44: if r1 == 0x0 goto +0x13
   45: r2 = r6
   46: r2 += 0x36
   47: if r2 > r7 goto +0xb
   48: r2 = *(u64 *)(r6 + 0xe)
   49: *(u64 *)(r1 + 0x0) = r2
   50: r2 = *(u64 *)(r6 + 0x16)
   51: *(u64 *)(r1 + 0x8) = r2
   52: r2 = *(u64 *)(r6 + 0x1e)
   53: *(u64 *)(r1 + 0x10) = r2
   54: r2 = *(u64 *)(r6 + 0x26)
   55: *(u64 *)(r1 + 0x18) = r2
   56: r2 = *(u64 *)(r6 + 0x2e)
   57: *(u64 *)(r1 + 0x20) = r2
   58: goto +0x5
   59: *(u64 *)(r1 + 0x0) = 0x0
   60: *(u64 *)(r1 + 0x8) = 0x0
   61: *(u64 *)(r1 + 0x10) = 0x0
   62: *(u64 *)(r1 + 0x18) = 0x0
   63: *(u64 *)(r1 + 0x20) = 0x0
   64: w0 = 0x2
   65: exit
        ; insn 12: MapFd ipv4
        ; insn 38: MapFd ipv6
