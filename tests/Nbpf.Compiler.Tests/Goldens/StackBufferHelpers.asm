object Nbpf.Compiler.Fixtures.StackBufferHelpers

StackBufferHelpers.Checksums:  ; 56 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x20) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x20
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x20) = 0x1
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x20
   13: call 0x1
   14: r8 = r0
   15: if r7 == 0x0 goto +0x24
   16: if r8 == 0x0 goto +0x23
   17: w1 = *(u32 *)(r6 + 0x0)
   18: w2 = *(u32 *)(r6 + 0x4)
   19: r3 = r1
   20: r3 += 0x8
   21: if r3 > r2 goto +0x20
   22: r1 = *(u64 *)(r1 + 0x0)
   23: *(u64 *)(r10 - 0x8) = r1
   24: goto +0x2
   25: w0 = 0x2
   26: exit
   27: r1 = 0x0
   28: r2 = 0x0
   29: r3 = r10
   30: r3 += -0x8
   31: r4 = 0x8
   32: r5 = 0x1234
   33: call 0x1c
   34: r6 = r0
   35: w1 = *(u32 *)(r10 - 0x8)
   36: *(u32 *)(r10 - 0x10) = w1
   37: w1 = *(u32 *)(r10 - 0x4)
   38: *(u32 *)(r10 - 0x18) = w1
   39: r1 = r10
   40: r1 += -0x10
   41: r2 = 0x4
   42: r3 = r10
   43: r3 += -0x18
   44: r4 = 0x4
   45: r5 = 0x0
   46: call 0x1c
   47: r1 = r0
   48: *(u64 *)(r7 + 0x0) = r6
   49: *(u64 *)(r8 + 0x0) = r1
   50: w0 = 0x1
   51: exit
   52: w0 = 0x0
   53: exit
   54: *(u64 *)(r10 - 0x8) = 0x0
   55: goto -0x1f
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
