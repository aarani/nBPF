object Nbpf.Compiler.Fixtures.TypedEvents

TypedEvents.Copies:  ; 53 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x1
    5: if r4 > r3 goto +0x5
    6: r3 = r2
    7: w1 = *(u32 *)(r1 + 0x4)
    8: r4 = r3
    9: r4 += 0x2
   10: if r4 <= r1 goto +0x2
   11: w0 = 0x2
   12: exit
   13: r1 = global[seen] ll
   15: r1 = *(u64 *)(r1 + 0x0)
   16: r4 = 0x1
   17: r1 += r4
   18: r4 = global[seen] ll
   20: *(u64 *)(r4 + 0x0) = r1
   21: w1 = *(u8 *)(r2 + 0x0)
   22: r4 = global[MinFirst] ll
   24: w4 = *(u8 *)(r4 + 0x0)
   25: if w1 s>= w4 goto +0x2
   26: w0 = 0x2
   27: exit
   28: r1 = global[seen] ll
   30: r1 = *(u64 *)(r1 + 0x0)
   31: w1 = w1
   32: *(u32 *)(r10 - 0x8) = w1
   33: r1 = global[Tag] ll
   35: w1 = *(u16 *)(r1 + 0x0)
   36: *(u16 *)(r10 - 0x4) = w1
   37: w1 = *(u8 *)(r2 + 0x0)
   38: *(u8 *)(r10 - 0x2) = w1
   39: w1 = *(u8 *)(r3 + 0x1)
   40: *(u8 *)(r10 - 0x1) = w1
   41: r1 = 0x0
   42: r4 = r1
   43: r1 = map[events] ll
   45: r2 = r10
   46: r2 += -0x8
   47: r3 = 0x8
   48: call 0x82
   49: r1 = r0
   50: if r1 == 0x0 goto +0x0
   51: w0 = 0x1
   52: exit
        ; insn 13: GlobalData seen
        ; insn 18: GlobalData seen
        ; insn 22: GlobalData MinFirst
        ; insn 28: GlobalData seen
        ; insn 33: GlobalData Tag
        ; insn 43: MapFd events

TypedEvents.Reserves:  ; 59 slots, stack 0 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x5
    5: r7 = r6
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r2 = r7
    8: r2 += 0x2
    9: if r2 <= r1 goto +0x2
   10: w0 = 0x2
   11: exit
   12: r1 = global[seen] ll
   14: r1 = *(u64 *)(r1 + 0x0)
   15: r2 = 0x1
   16: r1 += r2
   17: r2 = global[seen] ll
   19: *(u64 *)(r2 + 0x0) = r1
   20: r1 = map[events] ll
   22: r2 = 0x8
   23: r3 = 0x0
   24: call 0x83
   25: r8 = r0
   26: if r8 == 0x0 goto +0x1e
   27: w1 = *(u8 *)(r6 + 0x0)
   28: r2 = global[MinFirst] ll
   30: w2 = *(u8 *)(r2 + 0x0)
   31: if w1 s>= w2 goto +0x6
   32: r1 = 0x0
   33: r2 = r1
   34: r1 = r8
   35: call 0x85
   36: w0 = 0x2
   37: exit
   38: r1 = global[seen] ll
   40: r1 = *(u64 *)(r1 + 0x0)
   41: w1 = w1
   42: *(u32 *)(r8 + 0x0) = w1
   43: r1 = global[Tag] ll
   45: w1 = *(u16 *)(r1 + 0x0)
   46: *(u16 *)(r8 + 0x4) = w1
   47: w1 = *(u8 *)(r6 + 0x0)
   48: *(u8 *)(r8 + 0x6) = w1
   49: w1 = *(u8 *)(r7 + 0x1)
   50: *(u8 *)(r8 + 0x7) = w1
   51: r1 = 0x0
   52: r2 = r1
   53: r1 = r8
   54: call 0x84
   55: w0 = 0x1
   56: exit
   57: w0 = 0x0
   58: exit
        ; insn 12: GlobalData seen
        ; insn 17: GlobalData seen
        ; insn 20: MapFd events
        ; insn 28: GlobalData MinFirst
        ; insn 38: GlobalData seen
        ; insn 43: GlobalData Tag
