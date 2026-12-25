object Nbpf.Compiler.Fixtures.XdpDrop

XdpDrop.Filter:  ; 81 slots, stack 56 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r4 = r3
    4: r4 += 0xe
    5: if r4 > r1 goto +0x41
    6: r4 = *(u64 *)(r3 + 0x0)
    7: *(u64 *)(r10 - 0x10) = r4
    8: w4 = *(u32 *)(r3 + 0x8)
    9: *(u32 *)(r10 - 0x8) = w4
   10: w3 = *(u16 *)(r3 + 0xc)
   11: *(u16 *)(r10 - 0x4) = w3
   12: w3 = *(u16 *)(r10 - 0x4)
   13: w3 = w3
   14: r3 = be16 r3
   15: if w3 == 0x800 goto +0x2
   16: w0 = 0x2
   17: exit
   18: r3 = r2
   19: r3 += 0xe
   20: r4 = r3
   21: r4 += 0x14
   22: if r4 > r1 goto +0x34
   23: r4 = *(u64 *)(r3 + 0x0)
   24: *(u64 *)(r10 - 0x28) = r4
   25: r4 = *(u64 *)(r3 + 0x8)
   26: *(u64 *)(r10 - 0x20) = r4
   27: w3 = *(u32 *)(r3 + 0x10)
   28: *(u32 *)(r10 - 0x18) = w3
   29: w3 = *(u8 *)(r10 - 0x1f)
   30: if w3 == 0x11 goto +0x2
   31: w0 = 0x2
   32: exit
   33: w3 = *(u8 *)(r10 - 0x28)
   34: w3 &= 0xf
   35: w3 = w3
   36: w3 &= 0xff
   37: w3 *= 0x4
   38: w3 += 0xe
   39: if w3 > 0xfff7 goto +0x27
   40: w3 = w3
   41: r2 += r3
   42: r3 = r2
   43: r3 += 0x8
   44: if r3 > r1 goto +0x22
   45: r1 = *(u64 *)(r2 + 0x0)
   46: *(u64 *)(r10 - 0x30) = r1
   47: goto +0x2
   48: w0 = 0x2
   49: exit
   50: w1 = *(u16 *)(r10 - 0x2e)
   51: w1 = w1
   52: r1 = be16 r1
   53: r2 = global[BlockedPort] ll
   55: w2 = *(u16 *)(r2 + 0x0)
   56: if w1 == w2 goto +0x2
   57: w0 = 0x2
   58: exit
   59: *(u32 *)(r10 - 0x38) = 0x0
   60: r1 = map[drops] ll
   62: r2 = r10
   63: r2 += -0x38
   64: call 0x1
   65: r1 = r0
   66: if r1 == 0x0 goto +0x2
   67: r2 = 0x1
   68: lock *(u64 *)(r1 + 0x0) += r2
   69: w0 = 0x1
   70: exit
   71: *(u64 *)(r10 - 0x10) = 0x0
   72: *(u32 *)(r10 - 0x8) = 0x0
   73: *(u16 *)(r10 - 0x4) = 0x0
   74: goto -0x3b
   75: *(u64 *)(r10 - 0x28) = 0x0
   76: *(u64 *)(r10 - 0x20) = 0x0
   77: *(u32 *)(r10 - 0x18) = 0x0
   78: goto -0x30
   79: *(u64 *)(r10 - 0x30) = 0x0
   80: goto -0x21
        ; insn 53: GlobalData BlockedPort
        ; insn 60: MapFd drops
