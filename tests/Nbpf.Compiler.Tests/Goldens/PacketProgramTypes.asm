object Nbpf.Compiler.Fixtures.PacketProgramTypes

PacketProgramTypes.Filter:  ; 14 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u8 *)(r10 - 0x8) = 0x0
    2: r1 = r6
    3: r2 = 0x0
    4: r3 = r10
    5: r3 += -0x8
    6: r4 = 0x1
    7: call 0x1a
    8: w1 = *(u8 *)(r10 - 0x8)
    9: if w1 == 0xff goto +0x2
   10: w0 = *(u32 *)(r6 + 0x0)
   11: exit
   12: w0 = 0x0
   13: exit

PacketProgramTypes.Dissect:  ; 13 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x90)
    1: w2 = 0xe
    2: *(u16 *)(r1 + 0x0) = w2
    3: w2 = 0x22
    4: *(u16 *)(r1 + 0x2) = w2
    5: w2 = 0x800
    6: *(u16 *)(r1 + 0x4) = w2
    7: w2 = 0x11
    8: *(u8 *)(r1 + 0x9) = w2
    9: w2 = 0xd204
   10: *(u16 *)(r1 + 0xc) = w2
   11: w0 = 0x0
   12: exit

PacketProgramTypes.Transmit:  ; 17 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x3
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r1 += 0x1
   10: *(u64 *)(r0 + 0x0) = r1
   11: w1 = *(u32 *)(r6 + 0x0)
   12: if w1 > 0x7d0 goto +0x2
   13: w0 = 0x0
   14: exit
   15: w0 = 0x2
   16: exit
        ; insn 2: MapFd seen
