object Nbpf.Compiler.Fixtures.SleepableArm64

SleepableArm64.OnGetpgid:  ; 37 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x18
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: if r1 != r2 goto +0x13
   16: *(u64 *)(r10 - 0x18) = 0x0
   17: *(u32 *)(r10 - 0x20) = 0x0
   18: r1 = map[seen] ll
   20: r2 = r10
   21: r2 += -0x20
   22: call 0x1
   23: r6 = r0
   24: r1 = global[Address] ll
   26: r3 = *(u64 *)(r1 + 0x0)
   27: r1 = r10
   28: r1 += -0x18
   29: r2 = 0x8
   30: call 0x94
   31: if r0 != 0x0 goto +0x3
   32: if r6 == 0x0 goto +0x2
   33: r1 = *(u64 *)(r10 - 0x18)
   34: *(u64 *)(r6 + 0x0) = r1
   35: w0 = 0x0
   36: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 18: MapFd seen
        ; insn 24: GlobalData Address
