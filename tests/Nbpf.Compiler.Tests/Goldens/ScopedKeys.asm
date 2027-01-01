object Nbpf.Compiler.Fixtures.ScopedKeys

ScopedKeys.Count:  ; 40 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r1 = map[counts] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 != 0x0 goto +0x7
    8: *(u32 *)(r10 - 0x8) = 0x2
    9: r1 = map[counts] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: r6 = r0
   15: if r6 == 0x0 goto +0x3
   16: r1 = *(u64 *)(r6 + 0x0)
   17: r1 += 0x1
   18: *(u64 *)(r6 + 0x0) = r1
   19: *(u32 *)(r10 - 0x8) = 0x1
   20: r1 = map[recent] ll
   22: r2 = r10
   23: r2 += -0x8
   24: call 0x1
   25: r6 = r0
   26: if r6 != 0x0 goto +0x7
   27: *(u32 *)(r10 - 0x8) = 0x2
   28: r1 = map[recent] ll
   30: r2 = r10
   31: r2 += -0x8
   32: call 0x1
   33: r6 = r0
   34: if r6 == 0x0 goto +0x3
   35: r1 = *(u64 *)(r6 + 0x0)
   36: r1 += 0x1
   37: *(u64 *)(r6 + 0x0) = r1
   38: w0 = 0x2
   39: exit
        ; insn 1: MapFd counts
        ; insn 9: MapFd counts
        ; insn 20: MapFd recent
        ; insn 28: MapFd recent
