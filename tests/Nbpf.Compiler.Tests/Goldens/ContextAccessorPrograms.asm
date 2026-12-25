object Nbpf.Compiler.Fixtures.ContextAccessorPrograms

ContextAccessorPrograms.Addresses:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x58)
    2: if w1 != 0xa goto +0xa
    3: w1 = *(u32 *)(r6 + 0x70)
    4: w1 = w1
    5: r2 = r1
    6: r1 = 0x0
    7: call ContextAccessorPrograms.Set
    8: w1 = *(u32 *)(r6 + 0x80)
    9: w1 = w1
   10: r2 = r1
   11: r1 = 0x1
   12: call ContextAccessorPrograms.Set
   13: w0 = 0x1
   14: exit
        ; insn 7: Call ContextAccessorPrograms.Set
        ; insn 12: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Connect6:  ; 30 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x40)
    2: if r7 == 0x0 goto +0xa
    3: w1 = *(u32 *)(r7 + 0x4)
    4: w1 = w1
    5: r2 = r1
    6: r1 = 0x2
    7: call ContextAccessorPrograms.Set
    8: w1 = *(u32 *)(r7 + 0xc)
    9: w1 = w1
   10: r2 = r1
   11: r1 = 0x3
   12: call ContextAccessorPrograms.Set
   13: w1 = *(u32 *)(r6 + 0x8)
   14: if w1 != 0x0 goto +0xd
   15: w1 = *(u32 *)(r6 + 0xc)
   16: if w1 != 0x0 goto +0xb
   17: w1 = *(u32 *)(r6 + 0x10)
   18: if w1 != 0x0 goto +0x9
   19: w1 = *(u32 *)(r6 + 0x14)
   20: w2 = 0x2
   21: w2 = w2
   22: r2 = be32 r2
   23: if w1 != w2 goto +0x4
   24: w1 = 0x1
   25: w1 = w1
   26: r1 = be32 r1
   27: *(u32 *)(r6 + 0x14) = w1
   28: w0 = 0x1
   29: exit
        ; insn 7: Call ContextAccessorPrograms.Set
        ; insn 12: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Established:  ; 49 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: if w1 == 0x4 goto +0x2
    3: w0 = 0x1
    4: exit
    5: r1 = *(u64 *)(r6 + 0xc0)
    6: r2 = *(u64 *)(r6 + 0xc8)
    7: r3 = r1
    8: r3 += 0x2
    9: if r3 > r2 goto +0x25
   10: w1 = *(u16 *)(r1 + 0x0)
   11: *(u16 *)(r10 - 0x8) = w1
   12: w1 = *(u16 *)(r10 - 0x8)
   13: w1 = w1
   14: r1 = be16 r1
   15: w1 = w1
   16: r2 = r1
   17: r1 = 0x4
   18: call ContextAccessorPrograms.Set
   19: r1 = *(u64 *)(r6 + 0xb8)
   20: if r1 == 0x0 goto +0x5
   21: w1 = *(u32 *)(r1 + 0x4)
   22: w1 = w1
   23: r2 = r1
   24: r1 = 0x5
   25: call ContextAccessorPrograms.Set
   26: w1 = 0x1234
   27: *(u32 *)(r6 + 0x4) = w1
   28: w1 = *(u32 *)(r6 + 0x4)
   29: w1 = w1
   30: r2 = r1
   31: r1 = 0x6
   32: call ContextAccessorPrograms.Set
   33: w1 = *(u32 *)(r6 + 0x4)
   34: w1 = w1
   35: r2 = r1
   36: r1 = 0x7
   37: call ContextAccessorPrograms.Set
   38: w1 = *(u32 *)(r6 + 0x10)
   39: w2 = *(u32 *)(r6 + 0x8)
   40: w1 += w2
   41: w1 = w1
   42: r2 = r1
   43: r1 = 0x8
   44: call ContextAccessorPrograms.Set
   45: w0 = 0x1
   46: exit
   47: *(u16 *)(r10 - 0x8) = 0x0
   48: goto -0x1e
        ; insn 18: Call ContextAccessorPrograms.Set
        ; insn 25: Call ContextAccessorPrograms.Set
        ; insn 32: Call ContextAccessorPrograms.Set
        ; insn 37: Call ContextAccessorPrograms.Set
        ; insn 44: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Message:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x48)
    1: if r1 == 0x0 goto +0x5
    2: w1 = *(u32 *)(r1 + 0x4)
    3: w1 = w1
    4: r2 = r1
    5: r1 = 0x9
    6: call ContextAccessorPrograms.Set
    7: w0 = 0x1
    8: exit
        ; insn 6: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Selected:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: if r1 == 0x0 goto +0x6
    2: w1 = *(u32 *)(r1 + 0x4)
    3: w1 = w1
    4: r2 = r1
    5: r1 = 0xb
    6: call ContextAccessorPrograms.Set
    7: goto +0x4
    8: r1 = 0x1
    9: r2 = r1
   10: r1 = 0xa
   11: call ContextAccessorPrograms.Set
   12: w0 = 0x1
   13: exit
        ; insn 6: Call ContextAccessorPrograms.Set
        ; insn 11: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Option:  ; 27 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x18)
    2: if w1 != 0x1 goto +0x16
    3: w1 = *(u32 *)(r6 + 0x1c)
    4: if w1 != 0x24 goto +0x14
    5: r1 = *(u64 *)(r6 + 0x0)
    6: if r1 == 0x0 goto +0x5
    7: w1 = *(u32 *)(r1 + 0x4)
    8: w1 = w1
    9: r2 = r1
   10: r1 = 0xc
   11: call ContextAccessorPrograms.Set
   12: r1 = *(u64 *)(r6 + 0x8)
   13: r2 = 0x4
   14: r3 = r1
   15: r3 += r2
   16: r2 = *(u64 *)(r6 + 0x10)
   17: if r3 > r2 goto +0x5
   18: w1 = *(u32 *)(r1 + 0x0)
   19: w1 = w1
   20: r2 = r1
   21: r1 = 0xd
   22: call ContextAccessorPrograms.Set
   23: w0 = 0x1
   24: exit
   25: w0 = 0x1
   26: exit
        ; insn 11: Call ContextAccessorPrograms.Set
        ; insn 22: Call ContextAccessorPrograms.Set

ContextAccessorPrograms.Set:  ; 12 slots, stack 8 bytes (0 spilled)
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
