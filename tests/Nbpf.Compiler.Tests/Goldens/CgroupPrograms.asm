object Nbpf.Compiler.Fixtures.CgroupPrograms

CgroupPrograms.Egress:  ; 27 slots, stack 16 bytes (0 spilled)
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
   18: if w1 != 0x11 goto +0x6
   19: w1 = *(u16 *)(r10 - 0x10)
   20: w1 = w1
   21: r1 = be16 r1
   22: if w1 != 0x9 goto +0x2
   23: w0 = 0x0
   24: exit
   25: w0 = 0x1
   26: exit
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

CgroupPrograms.Connect:  ; 21 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x2
    2: call CgroupPrograms.Count
    3: w1 = *(u32 *)(r6 + 0x18)
    4: w1 = w1
    5: w1 &= 0xffff
    6: w1 = w1
    7: r1 = be16 r1
    8: if w1 != 0xfa0 goto +0x4
    9: w2 = 0xfa1
   10: w2 = w2
   11: r2 = be16 r2
   12: *(u32 *)(r6 + 0x18) = w2
   13: w2 = 0x1
   14: if w1 == 0xfa2 goto +0x1
   15: w2 = 0x0
   16: w1 = 0x1
   17: if w2 == 0x0 goto +0x1
   18: w1 = 0x0
   19: w0 = w1
   20: exit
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

CgroupPrograms.SetOption:  ; 27 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x18)
    1: if w2 != 0x1 goto +0x15
    2: w2 = *(u32 *)(r1 + 0x1c)
    3: if w2 != 0x24 goto +0x13
    4: r2 = *(u64 *)(r1 + 0x8)
    5: r1 = *(u64 *)(r1 + 0x10)
    6: r3 = r2
    7: r3 += 0x4
    8: if r3 > r1 goto +0x10
    9: w1 = *(u32 *)(r2 + 0x0)
   10: *(u32 *)(r10 - 0x8) = w1
   11: goto +0x2
   12: w0 = 0x1
   13: exit
   14: w1 = *(u32 *)(r10 - 0x8)
   15: w2 = 0x1
   16: if w1 == 0xbad goto +0x1
   17: w2 = 0x0
   18: w1 = 0x1
   19: if w2 == 0x0 goto +0x1
   20: w1 = 0x0
   21: w0 = w1
   22: exit
   23: w0 = 0x1
   24: exit
   25: *(u32 *)(r10 - 0x8) = 0x0
   26: goto -0xf

CgroupPrograms.Count:  ; 14 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x4
    8: r2 = *(u64 *)(r1 + 0x0)
    9: r3 = 0x1
   10: r2 += r3
   11: *(u64 *)(r1 + 0x0) = r2
   12: r0 = 0x0
   13: exit
        ; insn 1: MapFd seen
