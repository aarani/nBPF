object Nbpf.Compiler.Fixtures.SocketPrograms

SocketPrograms.Events:  ; 13 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: if w2 != 0x4 goto +0x9
    2: w6 = *(u32 *)(r1 + 0x40)
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r1 = map[seen] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x1
    9: if r0 == 0x0 goto +0x1
   10: *(u64 *)(r0 + 0x0) = r6
   11: w0 = 0x1
   12: exit
        ; insn 4: MapFd seen

SocketPrograms.Message:  ; 11 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x44)
    1: *(u32 *)(r10 - 0x8) = 0x1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: w0 = 0x1
   10: exit
        ; insn 2: MapFd seen

SocketPrograms.Parse:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = *(u32 *)(r1 + 0x0)
    1: exit

SocketPrograms.Verdict:  ; 16 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: *(u32 *)(r10 - 0x8) = 0x3
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x1
    9: *(u64 *)(r0 + 0x0) = r7
   10: w1 = *(u32 *)(r6 + 0x0)
   11: if w1 > 0x400 goto +0x2
   12: w0 = 0x1
   13: exit
   14: w0 = 0x0
   15: exit
        ; insn 3: MapFd seen

SocketPrograms.Choose:  ; 11 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x18)
    1: *(u32 *)(r10 - 0x8) = 0x2
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: w0 = 0x1
   10: exit
        ; insn 2: MapFd seen

SocketPrograms.Lookup:  ; 6 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x3c)
    1: if w1 != 0x1004 goto +0x2
    2: w0 = 0x0
    3: exit
    4: w0 = 0x1
    5: exit
