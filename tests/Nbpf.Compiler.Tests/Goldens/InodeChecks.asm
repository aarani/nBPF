object Nbpf.Compiler.Fixtures.InodeChecks

InodeChecks.OnOpen:  ; 48 slots, stack 24 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x22
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x1d
   17: r1 = r6
   18: r1 += 0x20
   19: r1 = *(u64 *)(r1 + 0x0)
   20: r2 = r1
   21: r1 = map[perInode] ll
   23: r3 = 0x0
   24: r4 = 0x1
   25: call 0x91
   26: r6 = r0
   27: if r6 == 0x0 goto +0x10
   28: r1 = *(u64 *)(r6 + 0x0)
   29: r2 = 0x1
   30: r1 += r2
   31: *(u64 *)(r6 + 0x0) = r1
   32: *(u32 *)(r10 - 0x18) = 0x0
   33: r1 = map[seen] ll
   35: r2 = r10
   36: r2 += -0x18
   37: call 0x1
   38: r1 = r0
   39: if r1 == 0x0 goto +0x2
   40: r2 = *(u64 *)(r6 + 0x0)
   41: *(u64 *)(r1 + 0x0) = r2
   42: w0 = 0x0
   43: exit
   44: w0 = 0x0
   45: exit
   46: w0 = 0x0
   47: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: CoreFieldOffset file.f_inode
        ; insn 21: MapFd perInode
        ; insn 33: MapFd seen
