object Nbpf.Compiler.Fixtures.CgroupHelpers

CgroupHelpers.Connect:  ; 50 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: *(u16 *)(r10 - 0x10) = 0x2
    4: w1 = 0x7f000002
    5: w1 = w1
    6: r1 = be32 r1
    7: *(u32 *)(r10 - 0xc) = w1
    8: r1 = r6
    9: r2 = r10
   10: r2 += -0x10
   11: r3 = 0x10
   12: call 0x40
   13: r1 = r0
   14: r2 = r1
   15: r1 = 0x0
   16: call CgroupHelpers.Set
   17: *(u32 *)(r10 - 0x18) = 0x5
   18: r1 = r6
   19: r2 = 0x1
   20: r3 = 0xc
   21: r4 = r10
   22: r4 += -0x18
   23: r5 = 0x4
   24: call 0x31
   25: r1 = r0
   26: r2 = r1
   27: r1 = 0x1
   28: call CgroupHelpers.Set
   29: *(u32 *)(r10 - 0x20) = 0x0
   30: r1 = r6
   31: r2 = 0x1
   32: r3 = 0xc
   33: r4 = r10
   34: r4 += -0x20
   35: r5 = 0x4
   36: call 0x39
   37: r1 = r0
   38: r2 = r1
   39: r1 = 0x2
   40: call CgroupHelpers.Set
   41: w1 = *(u32 *)(r10 - 0x20)
   42: w1 = w1
   43: r1 <<= 0x20
   44: r1 s>>= 0x20
   45: r2 = r1
   46: r1 = 0x3
   47: call CgroupHelpers.Set
   48: w0 = 0x1
   49: exit
        ; insn 16: Call CgroupHelpers.Set
        ; insn 28: Call CgroupHelpers.Set
        ; insn 40: Call CgroupHelpers.Set
        ; insn 47: Call CgroupHelpers.Set

CgroupHelpers.Sysctl:  ; 57 slots, stack 104 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x20) = 0x0
    2: *(u64 *)(r10 - 0x18) = 0x0
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u64 *)(r10 - 0x8) = 0x0
    5: r1 = 0x1
    6: r4 = r1
    7: r1 = r6
    8: r2 = r10
    9: r2 += -0x20
   10: r3 = 0x20
   11: call 0x65
   12: r1 = r0
   13: r2 = r1
   14: r1 = 0x4
   15: call CgroupHelpers.Set
   16: *(u64 *)(r10 - 0x40) = 0x0
   17: *(u64 *)(r10 - 0x38) = 0x0
   18: *(u64 *)(r10 - 0x30) = 0x0
   19: *(u64 *)(r10 - 0x28) = 0x0
   20: r1 = r6
   21: r2 = r10
   22: r2 += -0x40
   23: r3 = 0x20
   24: call 0x66
   25: r1 = r0
   26: r2 = r1
   27: r1 = 0x5
   28: call CgroupHelpers.Set
   29: w1 = *(u32 *)(r6 + 0x0)
   30: if w1 == 0x0 goto +0x18
   31: *(u64 *)(r10 - 0x60) = 0x0
   32: *(u64 *)(r10 - 0x58) = 0x0
   33: *(u64 *)(r10 - 0x50) = 0x0
   34: *(u64 *)(r10 - 0x48) = 0x0
   35: r1 = r6
   36: r2 = r10
   37: r2 += -0x60
   38: r3 = 0x20
   39: call 0x67
   40: r1 = r0
   41: r2 = r1
   42: r1 = 0x6
   43: call CgroupHelpers.Set
   44: *(u8 *)(r10 - 0x68) = 0x0
   45: *(u8 *)(r10 - 0x68) = 0x37
   46: r1 = r6
   47: r2 = r10
   48: r2 += -0x68
   49: r3 = 0x1
   50: call 0x68
   51: r1 = r0
   52: r2 = r1
   53: r1 = 0x7
   54: call CgroupHelpers.Set
   55: w0 = 0x1
   56: exit
        ; insn 15: Call CgroupHelpers.Set
        ; insn 28: Call CgroupHelpers.Set
        ; insn 43: Call CgroupHelpers.Set
        ; insn 54: Call CgroupHelpers.Set

CgroupHelpers.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
