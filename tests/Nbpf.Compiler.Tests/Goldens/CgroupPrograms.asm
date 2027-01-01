object Nbpf.Compiler.Fixtures.CgroupPrograms

CgroupPrograms.Egress:  ; 25 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x0
    2: call CgroupPrograms.Count
    3: *(u8 *)(r10 - 0x8) = 0x0
    4: *(u16 *)(r10 - 0x10) = 0x0
    5: r1 = r6
    6: r2 = 0x9
    7: r3 = r10
    8: r3 += -0x8
    9: r4 = 0x1
   10: call 0x1a
   11: r1 = r6
   12: r2 = 0x16
   13: r3 = r10
   14: r3 += -0x10
   15: r4 = 0x2
   16: call 0x1a
   17: w1 = *(u8 *)(r10 - 0x8)
   18: if w1 != 0x11 goto +0x4
   19: w1 = *(u16 *)(r10 - 0x10)
   20: if w1 != 0x900 goto +0x2
   21: w0 = 0x0
   22: exit
   23: w0 = 0x1
   24: exit
        ; insn 2: Call CgroupPrograms.Count

CgroupPrograms.Create:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x1
    2: call CgroupPrograms.Count
    3: w1 = *(u32 *)(r6 + 0x4)
    4: if w1 != 0x2 goto +0x2
    5: w1 = 0x6
    6: *(u32 *)(r6 + 0x14) = w1
    7: w0 = 0x1
    8: exit
        ; insn 2: Call CgroupPrograms.Count

CgroupPrograms.Connect:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x2
    2: call CgroupPrograms.Count
    3: w1 = *(u32 *)(r6 + 0x18)
    4: w1 &= 0xffff
    5: if w1 != 0xa00f goto +0x2
    6: w2 = 0xa10f
    7: *(u32 *)(r6 + 0x18) = w2
    8: w2 = 0x1
    9: if w1 == 0xa20f goto +0x1
   10: w2 = 0x0
   11: w0 = 0x1
   12: if w2 == 0x0 goto +0x1
   13: w0 = 0x0
   14: exit
        ; insn 2: Call CgroupPrograms.Count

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

CgroupPrograms.Sysctl:  ; 8 slots, stack 0 bytes (0 spilled)
    0: w1 = *(u32 *)(r1 + 0x0)
    1: if w1 != 0x0 goto +0x4
    2: r1 = 0x3
    3: call CgroupPrograms.Count
    4: w0 = 0x1
    5: exit
    6: w0 = 0x0
    7: exit
        ; insn 3: Call CgroupPrograms.Count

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

CgroupPrograms.Count:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x3
    7: r1 = *(u64 *)(r0 + 0x0)
    8: r1 += 0x1
    9: *(u64 *)(r0 + 0x0) = r1
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd seen
