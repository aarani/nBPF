object Nbpf.Compiler.Fixtures.ScopedKeys

ScopedKeys.Count:  ; 48 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r1 = map[counts] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r6 = r1
    9: goto +0x8
   10: *(u32 *)(r10 - 0x8) = 0x2
   11: r1 = map[counts] ll
   13: r2 = r10
   14: r2 += -0x8
   15: call 0x1
   16: r1 = r0
   17: r6 = r1
   18: if r6 == 0x0 goto +0x4
   19: r1 = *(u64 *)(r6 + 0x0)
   20: r2 = 0x1
   21: r1 += r2
   22: *(u64 *)(r6 + 0x0) = r1
   23: *(u32 *)(r10 - 0x8) = 0x1
   24: r1 = map[recent] ll
   26: r2 = r10
   27: r2 += -0x8
   28: call 0x1
   29: r1 = r0
   30: if r1 == 0x0 goto +0x2
   31: r6 = r1
   32: goto +0x8
   33: *(u32 *)(r10 - 0x8) = 0x2
   34: r1 = map[recent] ll
   36: r2 = r10
   37: r2 += -0x8
   38: call 0x1
   39: r1 = r0
   40: r6 = r1
   41: if r6 == 0x0 goto +0x4
   42: r1 = *(u64 *)(r6 + 0x0)
   43: r2 = 0x1
   44: r1 += r2
   45: *(u64 *)(r6 + 0x0) = r1
   46: w0 = 0x2
   47: exit
        ; insn 1: MapFd counts
        ; insn 11: MapFd counts
        ; insn 24: MapFd recent
        ; insn 34: MapFd recent
