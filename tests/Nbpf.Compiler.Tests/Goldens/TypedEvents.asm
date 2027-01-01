object Nbpf.Compiler.Fixtures.TypedEvents

TypedEvents.Copies:  ; 45 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w3 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x1
    5: if r4 > r3 goto +0x10
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r3 = r2
    8: r3 += 0x2
    9: if r3 > r1 goto +0xc
   10: r1 = global[seen] ll
   12: r1 = *(u64 *)(r1 + 0x0)
   13: r1 += 0x1
   14: r3 = global[seen] ll
   16: *(u64 *)(r3 + 0x0) = r1
   17: w1 = *(u8 *)(r2 + 0x0)
   18: r3 = global[MinFirst] ll
   20: w3 = *(u8 *)(r3 + 0x0)
   21: if w1 s>= w3 goto +0x2
   22: w0 = 0x2
   23: exit
   24: r1 = global[seen] ll
   26: r1 = *(u64 *)(r1 + 0x0)
   27: *(u32 *)(r10 - 0x8) = w1
   28: r1 = global[Tag] ll
   30: w1 = *(u16 *)(r1 + 0x0)
   31: *(u16 *)(r10 - 0x4) = w1
   32: w1 = *(u8 *)(r2 + 0x0)
   33: *(u8 *)(r10 - 0x2) = w1
   34: w1 = *(u8 *)(r2 + 0x1)
   35: *(u8 *)(r10 - 0x1) = w1
   36: r1 = map[events] ll
   38: r2 = r10
   39: r2 += -0x8
   40: r3 = 0x8
   41: r4 = 0x0
   42: call 0x82
   43: w0 = 0x1
   44: exit
        ; insn 10: GlobalData seen
        ; insn 14: GlobalData seen
        ; insn 18: GlobalData MinFirst
        ; insn 24: GlobalData seen
        ; insn 28: GlobalData Tag
        ; insn 36: MapFd events

TypedEvents.Reserves:  ; 53 slots, stack 0 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r2 = r6
    7: r2 += 0x2
    8: if r2 <= r1 goto +0x2
    9: w0 = 0x2
   10: exit
   11: r1 = global[seen] ll
   13: r1 = *(u64 *)(r1 + 0x0)
   14: r1 += 0x1
   15: r2 = global[seen] ll
   17: *(u64 *)(r2 + 0x0) = r1
   18: r1 = map[events] ll
   20: r2 = 0x8
   21: r3 = 0x0
   22: call 0x83
   23: r7 = r0
   24: if r7 == 0x0 goto +0x1a
   25: w1 = *(u8 *)(r6 + 0x0)
   26: r2 = global[MinFirst] ll
   28: w2 = *(u8 *)(r2 + 0x0)
   29: if w1 s>= w2 goto +0x4
   30: r1 = r7
   31: r2 = 0x0
   32: call 0x85
   33: goto -0x19
   34: r1 = global[seen] ll
   36: r1 = *(u64 *)(r1 + 0x0)
   37: *(u32 *)(r7 + 0x0) = w1
   38: r1 = global[Tag] ll
   40: w1 = *(u16 *)(r1 + 0x0)
   41: *(u16 *)(r7 + 0x4) = w1
   42: w1 = *(u8 *)(r6 + 0x0)
   43: *(u8 *)(r7 + 0x6) = w1
   44: w1 = *(u8 *)(r6 + 0x1)
   45: *(u8 *)(r7 + 0x7) = w1
   46: r1 = r7
   47: r2 = 0x0
   48: call 0x84
   49: w0 = 0x1
   50: exit
   51: w0 = 0x0
   52: exit
        ; insn 11: GlobalData seen
        ; insn 15: GlobalData seen
        ; insn 18: MapFd events
        ; insn 26: GlobalData MinFirst
        ; insn 34: GlobalData seen
        ; insn 38: GlobalData Tag
