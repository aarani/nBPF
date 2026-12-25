object Nbpf.Compiler.Fixtures.SleepableArm64

SleepableArm64.OnGetpgid:  ; 42 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x1d
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: if r1 != r2 goto +0x18
   16: r1 = 0x0
   17: *(u64 *)(r10 - 0x18) = r1
   18: *(u32 *)(r10 - 0x20) = 0x0
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x20
   23: call 0x1
   24: r6 = r0
   25: r1 = global[Address] ll
   27: r1 = *(u64 *)(r1 + 0x0)
   28: r3 = r1
   29: r1 = r10
   30: r1 += -0x18
   31: r2 = 0x8
   32: call 0x94
   33: r1 = r0
   34: if r1 != 0x0 goto +0x3
   35: if r6 == 0x0 goto +0x2
   36: r1 = *(u64 *)(r10 - 0x18)
   37: *(u64 *)(r6 + 0x0) = r1
   38: w0 = 0x0
   39: exit
   40: w0 = 0x0
   41: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 19: MapFd seen
        ; insn 25: GlobalData Address
