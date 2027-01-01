object Nbpf.Compiler.Fixtures.SelftestSpillFill

SelftestSpillFill.BoundedScalarKeptAcrossCalls:  ; 39 slots, stack 24 bytes (24 spilled)
    0: r6 = r1
    1: call 0x7
    2: r7 = r0
    3: w7 &= 0x28
    4: call 0x7
    5: r8 = r0
    6: call 0x7
    7: r9 = r0
    8: call 0x7
    9: *(u64 *)(r10 - 0x8) = r0
   10: call 0x7
   11: *(u64 *)(r10 - 0x10) = r0
   12: call 0x7
   13: *(u64 *)(r10 - 0x18) = r0
   14: call 0x7
   15: r1 = r0
   16: w8 ^= w9
   17: r0 = *(u64 *)(r10 - 0x8)
   18: w8 ^= w0
   19: r0 = *(u64 *)(r10 - 0x10)
   20: w8 ^= w0
   21: r0 = *(u64 *)(r10 - 0x18)
   22: w8 ^= w0
   23: w8 ^= w1
   24: w1 = *(u32 *)(r6 + 0x4c)
   25: w2 = w7
   26: r1 += r2
   27: r2 = r1
   28: r2 += 0x1
   29: w3 = *(u32 *)(r6 + 0x50)
   30: if r2 <= r3 goto +0x2
   31: w0 = *(u32 *)(r6 + 0x0)
   32: exit
   33: w0 = *(u8 *)(r1 + 0x0)
   34: w8 &= 0x0
   35: w0 += w8
   36: w2 = *(u32 *)(r6 + 0x0)
   37: w0 += w2
   38: exit
