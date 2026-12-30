object Nbpf.Compiler.Fixtures.Subprograms

Subprograms.KeepsValuesAcrossCalls:  ; 77 slots, stack 40 bytes (16 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0xf
    4: if r3 > r1 goto +0x43
    5: r1 = *(u64 *)(r2 + 0x0)
    6: *(u64 *)(r10 - 0x10) = r1
    7: w1 = *(u32 *)(r2 + 0x8)
    8: *(u32 *)(r10 - 0x8) = w1
    9: w1 = *(u16 *)(r2 + 0xc)
   10: *(u16 *)(r10 - 0x4) = w1
   11: w1 = *(u8 *)(r2 + 0xe)
   12: *(u8 *)(r10 - 0x2) = w1
   13: goto +0x2
   14: w0 = 0x2
   15: exit
   16: *(u32 *)(r10 - 0x18) = 0x0
   17: r1 = map[result] ll
   19: r2 = r10
   20: r2 += -0x18
   21: call 0x1
   22: *(u64 *)(r10 - 0x20) = r0
   23: r0 = *(u64 *)(r10 - 0x20)
   24: if r0 == 0x0 goto +0x2d
   25: w7 = *(u8 *)(r10 - 0xd)
   26: w1 = *(u8 *)(r10 - 0xc)
   27: w1 <<= 0x8
   28: w7 |= w1
   29: w1 = *(u8 *)(r10 - 0xb)
   30: w2 = *(u8 *)(r10 - 0xa)
   31: w2 <<= 0x8
   32: w1 |= w2
   33: w1 <<= 0x10
   34: w7 |= w1
   35: w8 = *(u8 *)(r10 - 0xf)
   36: w1 = *(u8 *)(r10 - 0xe)
   37: w1 <<= 0x8
   38: w8 |= w1
   39: w0 = *(u8 *)(r10 - 0x10)
   40: *(u64 *)(r10 - 0x28) = r0
   41: r1 = r7
   42: r2 = r8
   43: call Subprograms.Mix
   44: r6 = r0
   45: r1 = r6
   46: r2 = *(u64 *)(r10 - 0x28)
   47: call Subprograms.Mix
   48: r9 = r0
   49: r1 = r9
   50: r2 = r7
   51: call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0
   52: r1 = r0
   53: w2 = w6
   54: r2 <<= 0x20
   55: w3 = w9
   56: r2 |= r3
   57: w1 = w1
   58: r3 = 0x7
   59: r1 *= r3
   60: w3 = w8
   61: r1 += r3
   62: r0 = *(u64 *)(r10 - 0x28)
   63: w3 = w0
   64: r1 += r3
   65: r2 ^= r1
   66: r0 = *(u64 *)(r10 - 0x20)
   67: *(u64 *)(r0 + 0x0) = r2
   68: w0 = 0x1
   69: exit
   70: w0 = 0x0
   71: exit
   72: *(u64 *)(r10 - 0x10) = 0x0
   73: *(u32 *)(r10 - 0x8) = 0x0
   74: *(u16 *)(r10 - 0x4) = 0x0
   75: *(u8 *)(r10 - 0x2) = 0x0
   76: goto -0x3f
        ; insn 17: MapFd result
        ; insn 43: Call Subprograms.Mix
        ; insn 47: Call Subprograms.Mix
        ; insn 51: Call Subprograms.<KeepsValuesAcrossCalls>g__Again|2_0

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
