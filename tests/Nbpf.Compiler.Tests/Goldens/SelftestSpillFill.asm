object Nbpf.Compiler.Fixtures.SelftestSpillFill

SelftestSpillFill.BoundedScalarKeptAcrossCalls:  ; 50 slots, stack 24 bytes (24 spilled)
    0: *(u64 *)(r10 - 0x8) = r1
    1: call 0x7
    2: r1 = r0
    3: r0 = r1
    4: *(u64 *)(r10 - 0x10) = r0
    5: r0 = *(u64 *)(r10 - 0x10)
    6: w0 &= 0x28
    7: *(u64 *)(r10 - 0x10) = r0
    8: call 0x7
    9: r8 = r0
   10: call 0x7
   11: r9 = r0
   12: call 0x7
   13: r6 = r0
   14: call 0x7
   15: r7 = r0
   16: call 0x7
   17: *(u64 *)(r10 - 0x18) = r0
   18: call 0x7
   19: r1 = r0
   20: r2 = r8
   21: w2 ^= w9
   22: w2 ^= w6
   23: w2 ^= w7
   24: r0 = *(u64 *)(r10 - 0x18)
   25: w2 ^= w0
   26: w2 ^= w1
   27: r0 = *(u64 *)(r10 - 0x8)
   28: w1 = *(u32 *)(r0 + 0x4c)
   29: r0 = *(u64 *)(r10 - 0x10)
   30: w3 = w0
   31: r1 += r3
   32: r3 = 0x1
   33: r4 = r1
   34: r4 += r3
   35: r0 = *(u64 *)(r10 - 0x8)
   36: w3 = *(u32 *)(r0 + 0x50)
   37: if r4 <= r3 goto +0x4
   38: r0 = *(u64 *)(r10 - 0x8)
   39: w3 = *(u32 *)(r0 + 0x0)
   40: w0 = w3
   41: exit
   42: w1 = *(u8 *)(r1 + 0x0)
   43: w2 &= 0x0
   44: w1 += w2
   45: r0 = *(u64 *)(r10 - 0x8)
   46: w2 = *(u32 *)(r0 + 0x0)
   47: w1 += w2
   48: w0 = w1
   49: exit
