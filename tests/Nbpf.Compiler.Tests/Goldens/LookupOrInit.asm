object Nbpf.Compiler.Fixtures.LookupOrInit

LookupOrInit.Count:  ; 31 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[counts] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 != 0x0 goto +0x10
    8: *(u64 *)(r10 - 0x10) = 0x0
    9: r1 = map[counts] ll
   11: r2 = r10
   12: r2 += -0x8
   13: r3 = r10
   14: r3 += -0x10
   15: r4 = 0x0
   16: call 0x2
   17: r1 = map[counts] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x1
   22: r6 = r0
   23: if r6 == 0x0 goto +0x5
   24: r1 = *(u64 *)(r6 + 0x0)
   25: r1 += 0x1
   26: *(u64 *)(r6 + 0x0) = r1
   27: w0 = 0x1
   28: exit
   29: w0 = 0x0
   30: exit
        ; insn 1: MapFd counts
        ; insn 9: MapFd counts
        ; insn 17: MapFd counts

LookupOrInit.CountBoth:  ; 35 slots, stack 24 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[tallies] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 != 0x0 goto +0x11
    8: *(u64 *)(r10 - 0x18) = 0x0
    9: *(u64 *)(r10 - 0x10) = 0x0
   10: r1 = map[tallies] ll
   12: r2 = r10
   13: r2 += -0x8
   14: r3 = r10
   15: r3 += -0x18
   16: r4 = 0x0
   17: call 0x2
   18: r1 = map[tallies] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x1
   23: r6 = r0
   24: if r6 == 0x0 goto +0x8
   25: r1 = *(u64 *)(r6 + 0x0)
   26: r1 += 0x1
   27: *(u64 *)(r6 + 0x0) = r1
   28: r1 = *(u64 *)(r6 + 0x8)
   29: r1 += 0x2
   30: *(u64 *)(r6 + 0x8) = r1
   31: w0 = 0x1
   32: exit
   33: w0 = 0x0
   34: exit
        ; insn 1: MapFd tallies
        ; insn 10: MapFd tallies
        ; insn 18: MapFd tallies
