object Nbpf.Compiler.Fixtures.HeaderMaps

HeaderMaps.Keep:  ; 58 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0xe
    4: if r1 > r7 goto +0x33
    5: w1 = *(u16 *)(r6 + 0xc)
    6: if w1 != 0x8 goto +0x15
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[ipv4] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: if r0 == 0x0 goto +0x2a
   14: r1 = r6
   15: r1 += 0x22
   16: if r1 > r7 goto +0x7
   17: r1 = *(u64 *)(r6 + 0xe)
   18: *(u64 *)(r0 + 0x0) = r1
   19: r1 = *(u64 *)(r6 + 0x16)
   20: *(u64 *)(r0 + 0x8) = r1
   21: w1 = *(u32 *)(r6 + 0x1e)
   22: *(u32 *)(r0 + 0x10) = w1
   23: goto +0x3
   24: *(u64 *)(r0 + 0x0) = 0x0
   25: *(u64 *)(r0 + 0x8) = 0x0
   26: *(u32 *)(r0 + 0x10) = 0x0
   27: goto +0x1c
   28: w1 = *(u16 *)(r6 + 0xc)
   29: if w1 != 0xdd86 goto +0x1a
   30: *(u32 *)(r10 - 0x8) = 0x0
   31: r1 = map[ipv6] ll
   33: r2 = r10
   34: r2 += -0x8
   35: call 0x1
   36: if r0 == 0x0 goto +0x13
   37: r1 = r6
   38: r1 += 0x36
   39: if r1 > r7 goto +0xb
   40: r1 = *(u64 *)(r6 + 0xe)
   41: *(u64 *)(r0 + 0x0) = r1
   42: r1 = *(u64 *)(r6 + 0x16)
   43: *(u64 *)(r0 + 0x8) = r1
   44: r1 = *(u64 *)(r6 + 0x1e)
   45: *(u64 *)(r0 + 0x10) = r1
   46: r1 = *(u64 *)(r6 + 0x26)
   47: *(u64 *)(r0 + 0x18) = r1
   48: r1 = *(u64 *)(r6 + 0x2e)
   49: *(u64 *)(r0 + 0x20) = r1
   50: goto +0x5
   51: *(u64 *)(r0 + 0x0) = 0x0
   52: *(u64 *)(r0 + 0x8) = 0x0
   53: *(u64 *)(r0 + 0x10) = 0x0
   54: *(u64 *)(r0 + 0x18) = 0x0
   55: *(u64 *)(r0 + 0x20) = 0x0
   56: w0 = 0x2
   57: exit
        ; insn 8: MapFd ipv4
        ; insn 31: MapFd ipv6
