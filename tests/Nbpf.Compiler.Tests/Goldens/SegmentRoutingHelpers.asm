object Nbpf.Compiler.Fixtures.SegmentRoutingHelpers

SegmentRoutingHelpers.Tag:  ; 10 slots, stack 8 bytes (0 spilled)
    0: *(u16 *)(r10 - 0x8) = 0x1234
    1: r2 = 0x2e
    2: r3 = r10
    3: r3 += -0x8
    4: r4 = 0x2
    5: call 0x4a
    6: r1 = r0
    7: call SegmentRoutingHelpers.Note
    8: w0 = 0x0
    9: exit
        ; insn 7: Call SegmentRoutingHelpers.Note

SegmentRoutingHelpers.Pad:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: r2 = 0x50
    3: r3 = 0x8
    4: call 0x4b
    5: r7 = r0
    6: if r7 != 0x0 goto +0xd
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: *(u8 *)(r10 - 0x8) = 0x4
    9: *(u8 *)(r10 - 0x7) = 0x6
   10: r1 = r6
   11: r2 = 0x50
   12: r3 = r10
   13: r3 += -0x8
   14: r4 = 0x8
   15: call 0x4a
   16: r1 = r0
   17: call SegmentRoutingHelpers.Note
   18: w0 = 0x0
   19: exit
   20: r1 = r7
   21: call SegmentRoutingHelpers.Note
   22: w0 = 0x2
   23: exit
        ; insn 17: Call SegmentRoutingHelpers.Note
        ; insn 21: Call SegmentRoutingHelpers.Note

SegmentRoutingHelpers.CrossConnect:  ; 20 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u8 *)(r10 - 0x10) = 0xfd
    3: *(u8 *)(r10 - 0xe) = 0x2
    4: *(u8 *)(r10 - 0xd) = 0x14
    5: *(u8 *)(r10 - 0xb) = 0x3
    6: *(u8 *)(r10 - 0x1) = 0x3
    7: r2 = 0x2
    8: r3 = r10
    9: r3 += -0x10
   10: r4 = 0x10
   11: call 0x4c
   12: r6 = r0
   13: r1 = r6
   14: call SegmentRoutingHelpers.Note
   15: if r6 != 0x0 goto +0x2
   16: w0 = 0x7
   17: exit
   18: w0 = 0x2
   19: exit
        ; insn 14: Call SegmentRoutingHelpers.Note

SegmentRoutingHelpers.Note:  ; 15 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x4
    9: r2 = 0x1
   10: r3 = r6
   11: r3 += r2
   12: *(u64 *)(r1 + 0x0) = r3
   13: r0 = 0x0
   14: exit
        ; insn 2: MapFd seen
