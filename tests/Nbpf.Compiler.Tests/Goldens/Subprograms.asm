object Nbpf.Compiler.Fixtures.Subprograms

Subprograms.KeepsValuesAcrossCalls:  ; 44 slots, stack 24 bytes (16 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0xf
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[result] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: *(u64 *)(r10 - 0x10) = r0
   14: if r0 == 0x0 goto +0x1b
   15: w8 = *(u32 *)(r6 + 0x3)
   16: w9 = *(u16 *)(r6 + 0x1)
   17: w0 = *(u8 *)(r6 + 0x0)
   18: *(u64 *)(r10 - 0x18) = r0
   19: r1 = r8
   20: r2 = r9
   21: call Subprograms.Mix
   22: r7 = r0
   23: r1 = r7
   24: r2 = *(u64 *)(r10 - 0x18)
   25: call Subprograms.Mix
   26: r6 = r0
   27: r1 = r6
   28: r2 = r8
   29: call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0
   30: r1 = r0
   31: r7 <<= 0x20
   32: r7 |= r6
   33: r1 *= 0x7
   34: r1 += r9
   35: r0 = *(u64 *)(r10 - 0x18)
   36: r1 += r0
   37: r7 ^= r1
   38: r0 = *(u64 *)(r10 - 0x10)
   39: *(u64 *)(r0 + 0x0) = r7
   40: w0 = 0x1
   41: exit
   42: w0 = 0x0
   43: exit
        ; insn 8: MapFd result
        ; insn 21: Call Subprograms.Mix
        ; insn 25: Call Subprograms.Mix
        ; insn 29: Call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0

Subprograms.Mix:  ; 5 slots, stack 0 bytes (0 spilled)
    0: w1 *= 0x1f
    1: w2 += 0x7
    2: w1 ^= w2
    3: w0 = w1
    4: exit

Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0:  ; 2 slots, stack 0 bytes (0 spilled)
    0: call Subprograms.Mix
    1: exit
        ; insn 0: Call Subprograms.Mix
