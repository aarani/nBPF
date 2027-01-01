object Nbpf.Compiler.Fixtures.InodeChecks

InodeChecks.OnOpen:  ; 40 slots, stack 24 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x1a
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x15
   17: r6 += 0x20
   18: r2 = *(u64 *)(r6 + 0x0)
   19: r1 = map[perInode] ll
   21: r3 = 0x0
   22: r4 = 0x1
   23: call 0x91
   24: r6 = r0
   25: if r6 == 0x0 goto +0xc
   26: r1 = *(u64 *)(r6 + 0x0)
   27: r1 += 0x1
   28: *(u64 *)(r6 + 0x0) = r1
   29: *(u32 *)(r10 - 0x18) = 0x0
   30: r1 = map[seen] ll
   32: r2 = r10
   33: r2 += -0x18
   34: call 0x1
   35: if r0 == 0x0 goto +0x2
   36: r1 = *(u64 *)(r6 + 0x0)
   37: *(u64 *)(r0 + 0x0) = r1
   38: w0 = 0x0
   39: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 17: CoreFieldOffset file.f_inode
        ; insn 19: MapFd perInode
        ; insn 30: MapFd seen
