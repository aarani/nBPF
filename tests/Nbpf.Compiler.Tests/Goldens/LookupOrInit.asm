object Nbpf.Compiler.Fixtures.LookupOrInit

LookupOrInit.Count:  ; 37 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[counts] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r6 = r1
    9: goto +0x13
   10: r1 = 0x0
   11: *(u64 *)(r10 - 0x10) = r1
   12: r1 = 0x0
   13: r4 = r1
   14: r1 = map[counts] ll
   16: r2 = r10
   17: r2 += -0x8
   18: r3 = r10
   19: r3 += -0x10
   20: call 0x2
   21: r1 = map[counts] ll
   23: r2 = r10
   24: r2 += -0x8
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0x7
   28: r6 = r1
   29: r1 = *(u64 *)(r6 + 0x0)
   30: r2 = 0x1
   31: r1 += r2
   32: *(u64 *)(r6 + 0x0) = r1
   33: w0 = 0x1
   34: exit
   35: w0 = 0x0
   36: exit
        ; insn 1: MapFd counts
        ; insn 14: MapFd counts
        ; insn 21: MapFd counts

LookupOrInit.CountBoth:  ; 41 slots, stack 24 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[tallies] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r6 = r1
    9: goto +0x13
   10: *(u64 *)(r10 - 0x18) = 0x0
   11: *(u64 *)(r10 - 0x10) = 0x0
   12: r1 = 0x0
   13: r4 = r1
   14: r1 = map[tallies] ll
   16: r2 = r10
   17: r2 += -0x8
   18: r3 = r10
   19: r3 += -0x18
   20: call 0x2
   21: r1 = map[tallies] ll
   23: r2 = r10
   24: r2 += -0x8
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0xb
   28: r6 = r1
   29: r1 = *(u64 *)(r6 + 0x0)
   30: r2 = 0x1
   31: r1 += r2
   32: *(u64 *)(r6 + 0x0) = r1
   33: r1 = *(u64 *)(r6 + 0x8)
   34: r2 = 0x2
   35: r1 += r2
   36: *(u64 *)(r6 + 0x8) = r1
   37: w0 = 0x1
   38: exit
   39: w0 = 0x0
   40: exit
        ; insn 1: MapFd tallies
        ; insn 14: MapFd tallies
        ; insn 21: MapFd tallies
