object Nbpf.Compiler.Fixtures.SkLookupSteering

SkLookupSteering.Steer:  ; 50 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x3c)
    2: if w7 == 0x1bb goto +0x1
    3: if w7 != 0x20fb goto +0x2c
    4: *(u32 *)(r10 - 0x8) = 0x0
    5: r1 = map[answers] ll
    7: r2 = r10
    8: r2 += -0x8
    9: call 0x1
   10: r8 = r0
   11: if r8 == 0x0 goto +0x24
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: r1 = map[listeners] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: r9 = r0
   19: if r9 == 0x0 goto +0x1c
   20: r1 = r6
   21: r2 = r9
   22: r3 = 0x0
   23: call 0x7c
   24: *(u64 *)(r8 + 0x0) = r0
   25: r1 = r6
   26: r2 = r9
   27: r3 = 0x0
   28: call 0x7c
   29: *(u64 *)(r8 + 0x8) = r0
   30: r1 = r6
   31: r2 = r9
   32: r3 = 0x3
   33: call 0x7c
   34: *(u64 *)(r8 + 0x10) = r0
   35: if w7 != 0x20fb goto +0xa
   36: r1 = r6
   37: r2 = 0x0
   38: r3 = 0x1
   39: call 0x7c
   40: *(u64 *)(r8 + 0x18) = r0
   41: r1 = *(u64 *)(r6 + 0x0)
   42: if r1 != 0x0 goto +0x3
   43: r1 = *(u64 *)(r8 + 0x20)
   44: r1 += 0x1
   45: *(u64 *)(r8 + 0x20) = r1
   46: r1 = r9
   47: call 0x56
   48: w0 = 0x1
   49: exit
        ; insn 5: MapFd answers
        ; insn 13: MapFd listeners
