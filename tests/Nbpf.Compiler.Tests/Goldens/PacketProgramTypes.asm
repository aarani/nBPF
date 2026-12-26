object Nbpf.Compiler.Fixtures.PacketProgramTypes

PacketProgramTypes.Filter:  ; 15 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u8 *)(r10 - 0x8) = 0x0
    2: r1 = r6
    3: r2 = 0x0
    4: r3 = r10
    5: r3 += -0x8
    6: r4 = 0x1
    7: call 0x1a
    8: w1 = *(u8 *)(r10 - 0x8)
    9: if w1 == 0xff goto +0x3
   10: w1 = *(u32 *)(r6 + 0x0)
   11: w0 = w1
   12: exit
   13: w0 = 0x0
   14: exit

PacketProgramTypes.Dissect:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x90)
    1: w2 = 0xe
    2: *(u16 *)(r1 + 0x0) = w2
    3: w2 = 0x22
    4: *(u16 *)(r1 + 0x2) = w2
    5: w2 = 0x800
    6: *(u16 *)(r1 + 0x4) = w2
    7: w2 = 0x11
    8: *(u8 *)(r1 + 0x9) = w2
    9: w2 = 0x4d2
   10: w2 = w2
   11: r2 = be16 r2
   12: *(u16 *)(r1 + 0xc) = w2
   13: w0 = 0x0
   14: exit

PacketProgramTypes.Transmit:  ; 19 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x4
    9: r2 = *(u64 *)(r1 + 0x0)
   10: r3 = 0x1
   11: r2 += r3
   12: *(u64 *)(r1 + 0x0) = r2
   13: w1 = *(u32 *)(r6 + 0x0)
   14: if w1 > 0x7d0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: w0 = 0x2
   18: exit
        ; insn 2: MapFd seen
