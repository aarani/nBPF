object Nbpf.Compiler.Fixtures.CgroupStorageCounts

CgroupStorageCounts.Count:  ; 37 slots, stack 8 bytes (0 spilled)
    0: r1 = map[shared] ll
    2: r2 = 0x0
    3: call 0x51
    4: r6 = r0
    5: if r6 == 0x0 goto +0xb
    6: r1 = 0x1
    7: lock *(u64 *)(r6 + 0x0) += r1
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: if r0 == 0x0 goto +0x2
   15: r1 = *(u64 *)(r6 + 0x0)
   16: *(u64 *)(r0 + 0x0) = r1
   17: r1 = map[perCpu] ll
   19: r2 = 0x0
   20: call 0x51
   21: if r0 == 0x0 goto +0xd
   22: r1 = *(u64 *)(r0 + 0x0)
   23: r1 += 0x1
   24: *(u64 *)(r0 + 0x0) = r1
   25: *(u32 *)(r10 - 0x8) = 0x1
   26: r1 = map[seen] ll
   28: r2 = r10
   29: r2 += -0x8
   30: call 0x1
   31: if r0 == 0x0 goto +0x3
   32: r1 = *(u64 *)(r0 + 0x0)
   33: r1 += 0x1
   34: *(u64 *)(r0 + 0x0) = r1
   35: w0 = 0x1
   36: exit
        ; insn 0: MapFd shared
        ; insn 9: MapFd seen
        ; insn 17: MapFd perCpu
        ; insn 26: MapFd seen
