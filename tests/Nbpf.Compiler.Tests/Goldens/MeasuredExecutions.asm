object Nbpf.Compiler.Fixtures.MeasuredExecutions

MeasuredExecutions.Execute:  ; 42 slots, stack 24 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x1c
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x17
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
   30: if r7 == 0x0 goto +0x9
   31: if r0 == 0x0 goto +0x8
   32: r6 += 0x40
   33: r1 = *(u64 *)(r6 + 0x0)
   34: r1 += 0x20
   35: r1 = *(u64 *)(r1 + 0x0)
   36: r2 = r0
   37: r3 = 0x40
   38: call 0xa1
   39: *(u64 *)(r7 + 0x0) = r0
   40: w0 = 0x0
   41: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: MapFd answers
        ; insn 25: MapFd digests
        ; insn 32: CoreFieldOffset linux_binprm.file
        ; insn 34: CoreFieldOffset file.f_inode
