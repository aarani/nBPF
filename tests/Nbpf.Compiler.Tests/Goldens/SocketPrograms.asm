object Nbpf.Compiler.Fixtures.SocketPrograms

SocketPrograms.Events:  ; 9 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: if w2 != 0x4 goto +0x5
    2: w1 = *(u32 *)(r1 + 0x40)
    3: w1 = w1
    4: r2 = r1
    5: r1 = 0x0
    6: call SocketPrograms.Set
    7: w0 = 0x1
    8: exit
        ; insn 6: Call SocketPrograms.Set

SocketPrograms.Message:  ; 7 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x44)
    1: w1 = w1
    2: r2 = r1
    3: r1 = 0x1
    4: call SocketPrograms.Set
    5: w0 = 0x1
    6: exit
        ; insn 4: Call SocketPrograms.Set

SocketPrograms.Parse:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x0)
    1: w0 = w1
    2: exit

SocketPrograms.Verdict:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w1 = w1
    3: r2 = r1
    4: r1 = 0x3
    5: call SocketPrograms.Set
    6: w1 = *(u32 *)(r6 + 0x0)
    7: if w1 > 0x400 goto +0x2
    8: w0 = 0x1
    9: exit
   10: w0 = 0x0
   11: exit
        ; insn 5: Call SocketPrograms.Set

SocketPrograms.Choose:  ; 7 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x18)
    1: w1 = w1
    2: r2 = r1
    3: r1 = 0x2
    4: call SocketPrograms.Set
    5: w0 = 0x1
    6: exit
        ; insn 4: Call SocketPrograms.Set

SocketPrograms.Lookup:  ; 6 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x3c)
    1: if w1 != 0x1004 goto +0x2
    2: w0 = 0x0
    3: exit
    4: w0 = 0x1
    5: exit

SocketPrograms.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
