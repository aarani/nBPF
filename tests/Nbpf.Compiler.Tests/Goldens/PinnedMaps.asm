object Nbpf.Compiler.Fixtures.PinnedMaps

PinnedMaps.Count:  ; 55 slots, stack 32 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = 0x1
    2: *(u64 *)(r10 - 0x10) = r1
    3: r1 = 0x0
    4: r4 = r1
    5: r1 = map[sparse] ll
    7: r2 = r10
    8: r2 += -0x8
    9: r3 = r10
   10: r3 += -0x10
   11: call 0x2
   12: r1 = 0x0
   13: r3 = r1
   14: r1 = map[recent] ll
   16: r2 = r10
   17: r2 += -0x10
   18: call 0x57
   19: r1 = r0
   20: if r1 == 0x0 goto +0x0
   21: r1 = map[shared_counts] ll
   23: r2 = r10
   24: r2 += -0x8
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0x3
   28: r2 = 0x1
   29: lock *(u64 *)(r1 + 0x0) += r2
   30: goto +0xb
   31: r1 = 0x1
   32: *(u64 *)(r10 - 0x18) = r1
   33: r1 = 0x0
   34: r4 = r1
   35: r1 = map[shared_counts] ll
   37: r2 = r10
   38: r2 += -0x8
   39: r3 = r10
   40: r3 += -0x18
   41: call 0x2
   42: w1 = *(u32 *)(r10 - 0x8)
   43: *(u32 *)(r10 - 0x20) = w1
   44: r1 = map[own_count] ll
   46: r2 = r10
   47: r2 += -0x20
   48: call 0x1
   49: r1 = r0
   50: if r1 == 0x0 goto +0x2
   51: r2 = 0x1
   52: lock *(u64 *)(r1 + 0x0) += r2
   53: w0 = 0x2
   54: exit
        ; insn 5: MapFd sparse
        ; insn 14: MapFd recent
        ; insn 21: MapFd shared_counts
        ; insn 35: MapFd shared_counts
        ; insn 44: MapFd own_count
