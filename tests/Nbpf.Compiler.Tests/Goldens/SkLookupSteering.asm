object Nbpf.Compiler.Fixtures.SkLookupSteering

SkLookupSteering.Steer:  ; 66 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x3c)
    2: if w7 == 0x1bb goto +0x3
    3: if w7 == 0x20fb goto +0x2
    4: w0 = 0x1
    5: exit
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: r1 = map[answers] ll
    9: r2 = r10
   10: r2 += -0x8
   11: call 0x1
   12: r8 = r0
   13: if r8 == 0x0 goto +0x32
   14: *(u32 *)(r10 - 0x8) = 0x0
   15: r1 = map[listeners] ll
   17: r2 = r10
   18: r2 += -0x8
   19: call 0x1
   20: r9 = r0
   21: if r9 == 0x0 goto +0x28
   22: r1 = 0x0
   23: r2 = r9
   24: r3 = r1
   25: r1 = r6
   26: call 0x7c
   27: r1 = r0
   28: *(u64 *)(r8 + 0x0) = r1
   29: r1 = 0x0
   30: r2 = r9
   31: r3 = r1
   32: r1 = r6
   33: call 0x7c
   34: r1 = r0
   35: *(u64 *)(r8 + 0x8) = r1
   36: r1 = 0x3
   37: r2 = r9
   38: r3 = r1
   39: r1 = r6
   40: call 0x7c
   41: r1 = r0
   42: *(u64 *)(r8 + 0x10) = r1
   43: if w7 != 0x20fb goto +0xe
   44: r1 = 0x1
   45: r3 = r1
   46: r1 = r6
   47: r2 = 0x0
   48: call 0x7c
   49: r1 = r0
   50: *(u64 *)(r8 + 0x18) = r1
   51: r1 = *(u64 *)(r6 + 0x0)
   52: if r1 == 0x0 goto +0x1
   53: goto +0x4
   54: r1 = *(u64 *)(r8 + 0x20)
   55: r2 = 0x1
   56: r1 += r2
   57: *(u64 *)(r8 + 0x20) = r1
   58: r1 = r9
   59: call 0x56
   60: w0 = 0x1
   61: exit
   62: w0 = 0x1
   63: exit
   64: w0 = 0x1
   65: exit
        ; insn 7: MapFd answers
        ; insn 15: MapFd listeners
