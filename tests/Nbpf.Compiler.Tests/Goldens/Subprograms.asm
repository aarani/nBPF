object Nbpf.Compiler.Fixtures.Subprograms

Subprograms.KeepsValuesAcrossCalls:  ; 51 slots, stack 24 bytes (16 spilled)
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
   14: r0 = *(u64 *)(r10 - 0x10)
   15: if r0 == 0x0 goto +0x21
   16: w8 = *(u32 *)(r6 + 0x3)
   17: w9 = *(u16 *)(r6 + 0x1)
   18: w0 = *(u8 *)(r6 + 0x0)
   19: *(u64 *)(r10 - 0x18) = r0
   20: r1 = r8
   21: r2 = r9
   22: call Subprograms.Mix
   23: r7 = r0
   24: r1 = r7
   25: r2 = *(u64 *)(r10 - 0x18)
   26: call Subprograms.Mix
   27: r6 = r0
   28: r1 = r6
   29: r2 = r8
   30: call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0
   31: r1 = r0
   32: w2 = w7
   33: r2 <<= 0x20
   34: w3 = w6
   35: r2 |= r3
   36: w1 = w1
   37: r3 = 0x7
   38: r1 *= r3
   39: w3 = w9
   40: r1 += r3
   41: r0 = *(u64 *)(r10 - 0x18)
   42: w3 = w0
   43: r1 += r3
   44: r2 ^= r1
   45: r0 = *(u64 *)(r10 - 0x10)
   46: *(u64 *)(r0 + 0x0) = r2
   47: w0 = 0x1
   48: exit
   49: w0 = 0x0
   50: exit
        ; insn 8: MapFd result
        ; insn 22: Call Subprograms.Mix
        ; insn 26: Call Subprograms.Mix
        ; insn 30: Call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0

Subprograms.Mix:  ; 5 slots, stack 0 bytes (0 spilled)
    0: w1 *= 0x1f
    1: w2 += 0x7
    2: w1 ^= w2
    3: w0 = w1
    4: exit

Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0:  ; 4 slots, stack 0 bytes (0 spilled)
    0: call Subprograms.Mix
    1: r1 = r0
    2: w0 = w1
    3: exit
        ; insn 0: Call Subprograms.Mix
