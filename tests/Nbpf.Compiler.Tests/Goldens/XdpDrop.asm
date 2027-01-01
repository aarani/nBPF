object Nbpf.Compiler.Fixtures.XdpDrop

XdpDrop.Filter:  ; 39 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0xe
    4: if r3 > r1 goto +0x15
    5: w3 = *(u16 *)(r2 + 0xc)
    6: if w3 != 0x8 goto +0x13
    7: r3 = r2
    8: r3 += 0x22
    9: if r3 > r1 goto +0x10
   10: w3 = *(u8 *)(r2 + 0x17)
   11: if w3 != 0x11 goto +0xe
   12: w3 = *(u8 *)(r2 + 0xe)
   13: w3 &= 0xf
   14: w3 *= 0x4
   15: w3 += 0xe
   16: r2 += r3
   17: r3 = r2
   18: r3 += 0x8
   19: if r3 > r1 goto +0x6
   20: w1 = *(u16 *)(r2 + 0x2)
   21: r1 = be16 r1
   22: r2 = global[BlockedPort] ll
   24: w2 = *(u16 *)(r2 + 0x0)
   25: if w1 == w2 goto +0x2
   26: w0 = 0x2
   27: exit
   28: *(u32 *)(r10 - 0x8) = 0x0
   29: r1 = map[drops] ll
   31: r2 = r10
   32: r2 += -0x8
   33: call 0x1
   34: if r0 == 0x0 goto +0x2
   35: r1 = 0x1
   36: lock *(u64 *)(r0 + 0x0) += r1
   37: w0 = 0x1
   38: exit
        ; insn 22: GlobalData BlockedPort
        ; insn 29: MapFd drops
