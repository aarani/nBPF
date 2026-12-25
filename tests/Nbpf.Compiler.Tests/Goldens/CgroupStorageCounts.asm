object Nbpf.Compiler.Fixtures.CgroupStorageCounts

CgroupStorageCounts.Count:  ; 42 slots, stack 8 bytes (0 spilled)
    0: r1 = map[shared] ll
    2: r2 = 0x0
    3: call 0x51
    4: r6 = r0
    5: if r6 == 0x0 goto +0xc
    6: r1 = 0x1
    7: lock *(u64 *)(r6 + 0x0) += r1
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: r1 = r0
   15: if r1 == 0x0 goto +0x2
   16: r2 = *(u64 *)(r6 + 0x0)
   17: *(u64 *)(r1 + 0x0) = r2
   18: r1 = map[perCpu] ll
   20: r2 = 0x0
   21: call 0x51
   22: r1 = r0
   23: if r1 == 0x0 goto +0x10
   24: r2 = *(u64 *)(r1 + 0x0)
   25: r3 = 0x1
   26: r2 += r3
   27: *(u64 *)(r1 + 0x0) = r2
   28: *(u32 *)(r10 - 0x8) = 0x1
   29: r1 = map[seen] ll
   31: r2 = r10
   32: r2 += -0x8
   33: call 0x1
   34: r1 = r0
   35: if r1 == 0x0 goto +0x4
   36: r2 = *(u64 *)(r1 + 0x0)
   37: r3 = 0x1
   38: r2 += r3
   39: *(u64 *)(r1 + 0x0) = r2
   40: w0 = 0x1
   41: exit
        ; insn 0: MapFd shared
        ; insn 9: MapFd seen
        ; insn 18: MapFd perCpu
        ; insn 29: MapFd seen
