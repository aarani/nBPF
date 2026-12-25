object Nbpf.Compiler.Fixtures.TypedEvents

TypedEvents.Copies:  ; 63 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x1
    5: if r4 > r3 goto +0x35
    6: w2 = *(u8 *)(r2 + 0x0)
    7: *(u8 *)(r10 - 0x8) = w2
    8: w2 = *(u32 *)(r1 + 0x0)
    9: w1 = *(u32 *)(r1 + 0x4)
   10: r2 += 0x1
   11: r3 = r2
   12: r3 += 0x1
   13: if r3 > r1 goto +0x2f
   14: w1 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x10) = w1
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: r1 = global[seen] ll
   21: r1 = *(u64 *)(r1 + 0x0)
   22: r2 = 0x1
   23: r1 += r2
   24: r2 = global[seen] ll
   26: *(u64 *)(r2 + 0x0) = r1
   27: w1 = *(u8 *)(r10 - 0x8)
   28: r2 = global[MinFirst] ll
   30: w2 = *(u8 *)(r2 + 0x0)
   31: if w1 s>= w2 goto +0x2
   32: w0 = 0x2
   33: exit
   34: r1 = global[seen] ll
   36: r1 = *(u64 *)(r1 + 0x0)
   37: w1 = w1
   38: *(u32 *)(r10 - 0x18) = w1
   39: r1 = global[Tag] ll
   41: w1 = *(u16 *)(r1 + 0x0)
   42: *(u16 *)(r10 - 0x14) = w1
   43: w1 = *(u8 *)(r10 - 0x8)
   44: *(u8 *)(r10 - 0x12) = w1
   45: w1 = *(u8 *)(r10 - 0x10)
   46: *(u8 *)(r10 - 0x11) = w1
   47: r1 = 0x0
   48: r4 = r1
   49: r1 = map[events] ll
   51: r2 = r10
   52: r2 += -0x18
   53: r3 = 0x8
   54: call 0x82
   55: r1 = r0
   56: if r1 == 0x0 goto +0x0
   57: w0 = 0x1
   58: exit
   59: *(u8 *)(r10 - 0x8) = 0x0
   60: goto -0x2c
   61: *(u8 *)(r10 - 0x10) = 0x0
   62: goto -0x2e
        ; insn 19: GlobalData seen
        ; insn 24: GlobalData seen
        ; insn 28: GlobalData MinFirst
        ; insn 34: GlobalData seen
        ; insn 39: GlobalData Tag
        ; insn 49: MapFd events

TypedEvents.Reserves:  ; 69 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x3c
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
    8: w1 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r3 = r2
   11: r3 += 0x1
   12: if r3 > r1 goto +0x36
   13: w1 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w1
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: r1 = global[seen] ll
   20: r1 = *(u64 *)(r1 + 0x0)
   21: r2 = 0x1
   22: r1 += r2
   23: r2 = global[seen] ll
   25: *(u64 *)(r2 + 0x0) = r1
   26: r1 = map[events] ll
   28: r2 = 0x8
   29: r3 = 0x0
   30: call 0x83
   31: r6 = r0
   32: if r6 == 0x0 goto +0x1e
   33: w1 = *(u8 *)(r10 - 0x8)
   34: r2 = global[MinFirst] ll
   36: w2 = *(u8 *)(r2 + 0x0)
   37: if w1 s>= w2 goto +0x6
   38: r1 = 0x0
   39: r2 = r1
   40: r1 = r6
   41: call 0x85
   42: w0 = 0x2
   43: exit
   44: r1 = global[seen] ll
   46: r1 = *(u64 *)(r1 + 0x0)
   47: w1 = w1
   48: *(u32 *)(r6 + 0x0) = w1
   49: r1 = global[Tag] ll
   51: w1 = *(u16 *)(r1 + 0x0)
   52: *(u16 *)(r6 + 0x4) = w1
   53: w1 = *(u8 *)(r10 - 0x8)
   54: *(u8 *)(r6 + 0x6) = w1
   55: w1 = *(u8 *)(r10 - 0x10)
   56: *(u8 *)(r6 + 0x7) = w1
   57: r1 = 0x0
   58: r2 = r1
   59: r1 = r6
   60: call 0x84
   61: w0 = 0x1
   62: exit
   63: w0 = 0x0
   64: exit
   65: *(u8 *)(r10 - 0x8) = 0x0
   66: goto -0x33
   67: *(u8 *)(r10 - 0x10) = 0x0
   68: goto -0x35
        ; insn 18: GlobalData seen
        ; insn 23: GlobalData seen
        ; insn 26: MapFd events
        ; insn 34: GlobalData MinFirst
        ; insn 44: GlobalData seen
        ; insn 49: GlobalData Tag
