object Nbpf.Compiler.Fixtures.MeasuredExecutions

MeasuredExecutions.Execute:  ; 49 slots, stack 24 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x23
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x1e
   17: *(u32 *)(r10 - 0x18) = 0x0
   18: r1 = map[answers] ll
   20: r2 = r10
   21: r2 += -0x18
   22: call 0x1
   23: r7 = r0
   24: *(u32 *)(r10 - 0x18) = 0x0
   25: r1 = map[digests] ll
   27: r2 = r10
   28: r2 += -0x18
   29: call 0x1
   30: r1 = r0
   31: if r7 == 0x0 goto +0xd
   32: if r1 == 0x0 goto +0xc
   33: r2 = r6
   34: r2 += 0x40
   35: r2 = *(u64 *)(r2 + 0x0)
   36: r2 += 0x20
   37: r2 = *(u64 *)(r2 + 0x0)
   38: r0 = r1
   39: r1 = r2
   40: r2 = r0
   41: r3 = 0x40
   42: call 0xa1
   43: r1 = r0
   44: *(u64 *)(r7 + 0x0) = r1
   45: w0 = 0x0
   46: exit
   47: w0 = 0x0
   48: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: MapFd answers
        ; insn 25: MapFd digests
        ; insn 34: CoreFieldOffset linux_binprm.file
        ; insn 36: CoreFieldOffset file.f_inode
