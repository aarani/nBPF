object Nbpf.Compiler.Fixtures.PinnedMaps

PinnedMaps.Count:  ; 46 slots, stack 32 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x1
    2: r1 = map[sparse] ll
    4: r2 = r10
    5: r2 += -0x8
    6: r3 = r10
    7: r3 += -0x10
    8: r4 = 0x0
    9: call 0x2
   10: r1 = map[recent] ll
   12: r2 = r10
   13: r2 += -0x10
   14: r3 = 0x0
   15: call 0x57
   16: r1 = map[shared_counts] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x1
   21: if r0 == 0x0 goto +0x3
   22: r1 = 0x1
   23: lock *(u64 *)(r0 + 0x0) += r1
   24: goto +0x9
   25: *(u64 *)(r10 - 0x18) = 0x1
   26: r1 = map[shared_counts] ll
   28: r2 = r10
   29: r2 += -0x8
   30: r3 = r10
   31: r3 += -0x18
   32: r4 = 0x0
   33: call 0x2
   34: w1 = *(u32 *)(r10 - 0x8)
   35: *(u32 *)(r10 - 0x20) = w1
   36: r1 = map[own_count] ll
   38: r2 = r10
   39: r2 += -0x20
   40: call 0x1
   41: if r0 == 0x0 goto +0x2
   42: r1 = 0x1
   43: lock *(u64 *)(r0 + 0x0) += r1
   44: w0 = 0x2
   45: exit
        ; insn 2: MapFd sparse
        ; insn 10: MapFd recent
        ; insn 16: MapFd shared_counts
        ; insn 26: MapFd shared_counts
        ; insn 36: MapFd own_count
