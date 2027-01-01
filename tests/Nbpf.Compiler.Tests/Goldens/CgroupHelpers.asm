object Nbpf.Compiler.Fixtures.CgroupHelpers

CgroupHelpers.Connect:  ; 42 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: *(u16 *)(r10 - 0x10) = 0x2
    4: *(u32 *)(r10 - 0xc) = 0x200007f
    5: r1 = r6
    6: r2 = r10
    7: r2 += -0x10
    8: r3 = 0x10
    9: call 0x40
   10: r2 = r0
   11: r1 = 0x0
   12: call CgroupHelpers.Set
   13: *(u32 *)(r10 - 0x18) = 0x5
   14: r1 = r6
   15: r2 = 0x1
   16: r3 = 0xc
   17: r4 = r10
   18: r4 += -0x18
   19: r5 = 0x4
   20: call 0x31
   21: r2 = r0
   22: r1 = 0x1
   23: call CgroupHelpers.Set
   24: *(u32 *)(r10 - 0x20) = 0x0
   25: r1 = r6
   26: r2 = 0x1
   27: r3 = 0xc
   28: r4 = r10
   29: r4 += -0x20
   30: r5 = 0x4
   31: call 0x39
   32: r2 = r0
   33: r1 = 0x2
   34: call CgroupHelpers.Set
   35: w2 = *(u32 *)(r10 - 0x20)
   36: r2 <<= 0x20
   37: r2 s>>= 0x20
   38: r1 = 0x3
   39: call CgroupHelpers.Set
   40: w0 = 0x1
   41: exit
        ; insn 12: Call CgroupHelpers.Set
        ; insn 23: Call CgroupHelpers.Set
        ; insn 34: Call CgroupHelpers.Set
        ; insn 39: Call CgroupHelpers.Set

CgroupHelpers.Sysctl:  ; 51 slots, stack 104 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x20) = 0x0
    2: *(u64 *)(r10 - 0x18) = 0x0
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u64 *)(r10 - 0x8) = 0x0
    5: r1 = r6
    6: r2 = r10
    7: r2 += -0x20
    8: r3 = 0x20
    9: r4 = 0x1
   10: call 0x65
   11: r2 = r0
   12: r1 = 0x4
   13: call CgroupHelpers.Set
   14: *(u64 *)(r10 - 0x40) = 0x0
   15: *(u64 *)(r10 - 0x38) = 0x0
   16: *(u64 *)(r10 - 0x30) = 0x0
   17: *(u64 *)(r10 - 0x28) = 0x0
   18: r1 = r6
   19: r2 = r10
   20: r2 += -0x40
   21: r3 = 0x20
   22: call 0x66
   23: r2 = r0
   24: r1 = 0x5
   25: call CgroupHelpers.Set
   26: w1 = *(u32 *)(r6 + 0x0)
   27: if w1 == 0x0 goto +0x15
   28: *(u64 *)(r10 - 0x60) = 0x0
   29: *(u64 *)(r10 - 0x58) = 0x0
   30: *(u64 *)(r10 - 0x50) = 0x0
   31: *(u64 *)(r10 - 0x48) = 0x0
   32: r1 = r6
   33: r2 = r10
   34: r2 += -0x60
   35: r3 = 0x20
   36: call 0x67
   37: r2 = r0
   38: r1 = 0x6
   39: call CgroupHelpers.Set
   40: *(u8 *)(r10 - 0x68) = 0x37
   41: r1 = r6
   42: r2 = r10
   43: r2 += -0x68
   44: r3 = 0x1
   45: call 0x68
   46: r2 = r0
   47: r1 = 0x7
   48: call CgroupHelpers.Set
   49: w0 = 0x1
   50: exit
        ; insn 13: Call CgroupHelpers.Set
        ; insn 25: Call CgroupHelpers.Set
        ; insn 39: Call CgroupHelpers.Set
        ; insn 48: Call CgroupHelpers.Set

CgroupHelpers.Set:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
