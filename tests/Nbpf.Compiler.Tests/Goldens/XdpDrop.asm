object Nbpf.Compiler.Fixtures.XdpDrop

XdpDrop.Filter:  ; 53 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0xe
    4: if r3 > r1 goto +0x4
    5: w3 = *(u16 *)(r2 + 0xc)
    6: w3 = w3
    7: r3 = be16 r3
    8: if w3 == 0x800 goto +0x2
    9: w0 = 0x2
   10: exit
   11: r3 = r2
   12: r3 += 0x22
   13: if r3 > r1 goto +0x2
   14: w3 = *(u8 *)(r2 + 0x17)
   15: if w3 == 0x11 goto +0x2
   16: w0 = 0x2
   17: exit
   18: w3 = *(u8 *)(r2 + 0xe)
   19: w3 &= 0xf
   20: w3 = w3
   21: w3 &= 0xff
   22: w3 *= 0x4
   23: w3 += 0xe
   24: if w3 > 0xfff7 goto +0x5
   25: w3 = w3
   26: r2 += r3
   27: r3 = r2
   28: r3 += 0x8
   29: if r3 <= r1 goto +0x2
   30: w0 = 0x2
   31: exit
   32: w1 = *(u16 *)(r2 + 0x2)
   33: w1 = w1
   34: r1 = be16 r1
   35: r2 = global[BlockedPort] ll
   37: w2 = *(u16 *)(r2 + 0x0)
   38: if w1 == w2 goto +0x2
   39: w0 = 0x2
   40: exit
   41: *(u32 *)(r10 - 0x8) = 0x0
   42: r1 = map[drops] ll
   44: r2 = r10
   45: r2 += -0x8
   46: call 0x1
   47: r1 = r0
   48: if r1 == 0x0 goto +0x2
   49: r2 = 0x1
   50: lock *(u64 *)(r1 + 0x0) += r2
   51: w0 = 0x1
   52: exit
        ; insn 35: GlobalData BlockedPort
        ; insn 42: MapFd drops
