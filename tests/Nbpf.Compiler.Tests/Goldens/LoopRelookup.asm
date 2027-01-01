object Nbpf.Compiler.Fixtures.LoopRelookup

LoopRelookup.Run:  ; 28 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[slots] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: w7 = 0x1
    8: if r6 == 0x0 goto +0x11
    9: r1 = *(u64 *)(r6 + 0x0)
   10: r1 += 0x1
   11: *(u64 *)(r6 + 0x0) = r1
   12: *(u32 *)(r10 - 0x8) = w7
   13: r1 = map[slots] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r6 = r0
   19: if r6 == 0x0 goto +0x4
   20: w7 += 0x1
   21: if w7 <= 0x4 goto -0xd
   22: w0 = 0x2
   23: exit
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 1: MapFd slots
        ; insn 13: MapFd slots
