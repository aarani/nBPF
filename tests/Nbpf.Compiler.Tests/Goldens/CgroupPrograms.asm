object Nbpf.Compiler.Fixtures.CgroupPrograms

CgroupPrograms.Egress:  ; 33 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x18) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x18
    6: call 0x1
    7: if r0 == 0x0 goto +0x3
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r1 += 0x1
   10: *(u64 *)(r0 + 0x0) = r1
   11: *(u8 *)(r10 - 0x8) = 0x0
   12: *(u16 *)(r10 - 0x10) = 0x0
   13: r1 = r6
   14: r2 = 0x9
   15: r3 = r10
   16: r3 += -0x8
   17: r4 = 0x1
   18: call 0x1a
   19: r1 = r6
   20: r2 = 0x16
   21: r3 = r10
   22: r3 += -0x10
   23: r4 = 0x2
   24: call 0x1a
   25: w1 = *(u8 *)(r10 - 0x8)
   26: if w1 != 0x11 goto +0x4
   27: w1 = *(u16 *)(r10 - 0x10)
   28: if w1 != 0x900 goto +0x2
   29: w0 = 0x0
   30: exit
   31: w0 = 0x1
   32: exit
        ; insn 2: MapFd seen

CgroupPrograms.Create:  ; 17 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x3
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r1 += 0x1
   10: *(u64 *)(r0 + 0x0) = r1
   11: w1 = *(u32 *)(r6 + 0x4)
   12: if w1 != 0x2 goto +0x2
   13: w1 = 0x6
   14: *(u32 *)(r6 + 0x14) = w1
   15: w0 = 0x1
   16: exit
        ; insn 2: MapFd seen

CgroupPrograms.Connect:  ; 23 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x2
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x3
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r1 += 0x1
   10: *(u64 *)(r0 + 0x0) = r1
   11: w1 = *(u32 *)(r6 + 0x18)
   12: w1 &= 0xffff
   13: if w1 != 0xa00f goto +0x2
   14: w2 = 0xa10f
   15: *(u32 *)(r6 + 0x18) = w2
   16: w2 = 0x1
   17: if w1 == 0xa20f goto +0x1
   18: w2 = 0x0
   19: w0 = 0x1
   20: if w2 == 0x0 goto +0x1
   21: w0 = 0x0
   22: exit
        ; insn 2: MapFd seen

CgroupPrograms.Device:  ; 11 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w2 &= 0xffff
    2: if w2 != 0x2 goto +0x6
    3: w2 = *(u32 *)(r1 + 0x4)
    4: if w2 != 0x1 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x8)
    6: if w1 != 0x9 goto +0x2
    7: w0 = 0x0
    8: exit
    9: w0 = 0x1
   10: exit

CgroupPrograms.Sysctl:  ; 16 slots, stack 8 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x0)
    1: if w1 != 0x0 goto +0xc
    2: *(u32 *)(r10 - 0x8) = 0x3
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x3
    9: r1 = *(u64 *)(r0 + 0x0)
   10: r1 += 0x1
   11: *(u64 *)(r0 + 0x0) = r1
   12: w0 = 0x1
   13: exit
   14: w0 = 0x0
   15: exit
        ; insn 3: MapFd seen

CgroupPrograms.SetOption:  ; 19 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x18)
    1: if w2 != 0x1 goto +0xf
    2: w2 = *(u32 *)(r1 + 0x1c)
    3: if w2 != 0x24 goto +0xd
    4: r2 = *(u64 *)(r1 + 0x8)
    5: r1 = *(u64 *)(r1 + 0x10)
    6: r3 = r2
    7: r3 += 0x4
    8: if r3 > r1 goto +0x8
    9: w1 = *(u32 *)(r2 + 0x0)
   10: w2 = 0x1
   11: if w1 == 0xbad goto +0x1
   12: w2 = 0x0
   13: w0 = 0x1
   14: if w2 == 0x0 goto +0x1
   15: w0 = 0x0
   16: exit
   17: w0 = 0x1
   18: exit
