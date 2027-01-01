object Nbpf.Compiler.Fixtures.ContextAccessorPrograms

ContextAccessorPrograms.Addresses:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x58)
    2: if w1 != 0xa goto +0x6
    3: w2 = *(u32 *)(r6 + 0x70)
    4: r1 = 0x0
    5: call ContextAccessorPrograms.Set
    6: w2 = *(u32 *)(r6 + 0x80)
    7: r1 = 0x1
    8: call ContextAccessorPrograms.Set
    9: w0 = 0x1
   10: exit
        ; insn 5: Call ContextAccessorPrograms.Set
        ; insn 8: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Connect6:  ; 21 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x40)
    2: if r7 == 0x0 goto +0x6
    3: w2 = *(u32 *)(r7 + 0x4)
    4: r1 = 0x2
    5: call ContextAccessorPrograms.Set
    6: w2 = *(u32 *)(r7 + 0xc)
    7: r1 = 0x3
    8: call ContextAccessorPrograms.Set
    9: w1 = *(u32 *)(r6 + 0x8)
   10: if w1 != 0x0 goto +0x8
   11: w1 = *(u32 *)(r6 + 0xc)
   12: if w1 != 0x0 goto +0x6
   13: w1 = *(u32 *)(r6 + 0x10)
   14: if w1 != 0x0 goto +0x4
   15: w1 = *(u32 *)(r6 + 0x14)
   16: if w1 != 0x2000000 goto +0x2
   17: w1 = 0x1000000
   18: *(u32 *)(r6 + 0x14) = w1
   19: w0 = 0x1
   20: exit
        ; insn 5: Call ContextAccessorPrograms.Set
        ; insn 8: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Established:  ; 33 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: if w1 == 0x4 goto +0x2
    3: w0 = 0x1
    4: exit
    5: r1 = *(u64 *)(r6 + 0xc0)
    6: r2 = *(u64 *)(r6 + 0xc8)
    7: r3 = r1
    8: r3 += 0x2
    9: if r3 > r2 goto +0x4
   10: w2 = *(u16 *)(r1 + 0x0)
   11: r2 = be16 r2
   12: r1 = 0x4
   13: call ContextAccessorPrograms.Set
   14: r1 = *(u64 *)(r6 + 0xb8)
   15: if r1 == 0x0 goto +0x3
   16: w2 = *(u32 *)(r1 + 0x4)
   17: r1 = 0x5
   18: call ContextAccessorPrograms.Set
   19: w1 = 0x1234
   20: *(u32 *)(r6 + 0x4) = w1
   21: w2 = *(u32 *)(r6 + 0x4)
   22: r1 = 0x6
   23: call ContextAccessorPrograms.Set
   24: w2 = *(u32 *)(r6 + 0x4)
   25: r1 = 0x7
   26: call ContextAccessorPrograms.Set
   27: w2 = *(u32 *)(r6 + 0x10)
   28: w1 = *(u32 *)(r6 + 0x8)
   29: w2 += w1
   30: r1 = 0x8
   31: call ContextAccessorPrograms.Set
   32: goto -0x1e
        ; insn 13: Call ContextAccessorPrograms.Set
        ; insn 18: Call ContextAccessorPrograms.Set
        ; insn 23: Call ContextAccessorPrograms.Set
        ; insn 26: Call ContextAccessorPrograms.Set
        ; insn 31: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Message:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x48)
    1: if r1 == 0x0 goto +0x3
    2: w2 = *(u32 *)(r1 + 0x4)
    3: r1 = 0x9
    4: call ContextAccessorPrograms.Set
    5: w0 = 0x1
    6: exit
        ; insn 4: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Selected:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: if r1 == 0x0 goto +0x4
    2: w2 = *(u32 *)(r1 + 0x4)
    3: r1 = 0xb
    4: call ContextAccessorPrograms.Set
    5: goto +0x3
    6: r1 = 0xa
    7: r2 = 0x1
    8: call ContextAccessorPrograms.Set
    9: w0 = 0x1
   10: exit
        ; insn 4: Call ContextAccessorPrograms.Set
        ; insn 8: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Option:  ; 20 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x18)
    2: if w1 != 0x1 goto +0xf
    3: w1 = *(u32 *)(r6 + 0x1c)
    4: if w1 != 0x24 goto +0xd
    5: r1 = *(u64 *)(r6 + 0x0)
    6: if r1 == 0x0 goto +0x3
    7: w2 = *(u32 *)(r1 + 0x4)
    8: r1 = 0xc
    9: call ContextAccessorPrograms.Set
   10: r1 = *(u64 *)(r6 + 0x8)
   11: r2 = r1
   12: r2 += 0x4
   13: r3 = *(u64 *)(r6 + 0x10)
   14: if r2 > r3 goto +0x3
   15: w2 = *(u32 *)(r1 + 0x0)
   16: r1 = 0xd
   17: call ContextAccessorPrograms.Set
   18: w0 = 0x1
   19: exit
        ; insn 9: Call ContextAccessorPrograms.Set
        ; insn 17: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Set:  ; 11 slots, stack 8 bytes (0 spilled)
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
