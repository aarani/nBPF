object Nbpf.Compiler.Fixtures.LoopRelookup

LoopRelookup.Run:  ; 35 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[slots] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: w2 = 0x1
    8: if r1 == 0x0 goto +0x18
    9: r6 = r1
   10: r7 = r2
   11: r1 = *(u64 *)(r6 + 0x0)
   12: r2 = 0x1
   13: r1 += r2
   14: *(u64 *)(r6 + 0x0) = r1
   15: *(u32 *)(r10 - 0x8) = w7
   16: r1 = map[slots] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x1
   21: r1 = r0
   22: if r1 == 0x0 goto +0x8
   23: r2 = r7
   24: w2 += 0x1
   25: if w2 > 0x4 goto +0x3
   26: r6 = r1
   27: r7 = r2
   28: goto -0x12
   29: w0 = 0x2
   30: exit
   31: w0 = 0x1
   32: exit
   33: w0 = 0x0
   34: exit
        ; insn 1: MapFd slots
        ; insn 16: MapFd slots
