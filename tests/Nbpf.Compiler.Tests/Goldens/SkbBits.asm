object Nbpf.Compiler.Fixtures.SkbBits

SkbBits.Run:  ; 15 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x5
    8: r1 = 0x0
    9: call SkbBits.PacketType
   10: r1 = r0
   11: w1 = w1
   12: *(u64 *)(r6 + 0x0) = r1
   13: w0 = 0x0
   14: exit
        ; insn 1: MapFd seen
        ; insn 9: Call SkbBits.PacketType

SkbBits.PacketType:  ; 15 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 += 0x80
    2: r2 = 0x1
    3: r3 = r1
    4: r1 = r10
    5: r1 += -0x8
    6: call 0x71
    7: r1 = *(u64 *)(r10 - 0x8)
    8: r2 = 0x3d
    9: r1 <<= r2
   10: r2 = 0x3d
   11: r1 >>= r2
   12: w1 = w1
   13: w0 = w1
   14: exit
        ; insn 1: CoreFieldOffset sk_buff.pkt_type
        ; insn 2: CoreFieldSize sk_buff.pkt_type
        ; insn 8: CoreFieldLShift sk_buff.pkt_type
        ; insn 10: CoreFieldRShift sk_buff.pkt_type
