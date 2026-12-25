object Nbpf.Compiler.Fixtures.TypedSockets

TypedSockets.Find:  ; 47 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0xc) = 0x100007f
    3: r2 = global[ListenPort] ll
    5: w2 = *(u16 *)(r2 + 0x0)
    6: *(u16 *)(r10 - 0x6) = w2
    7: r2 = -0x1
    8: r3 = 0x0
    9: r4 = r2
   10: r5 = r3
   11: r2 = r10
   12: r2 += -0x10
   13: r3 = 0xc
   14: call 0x54
   15: r6 = r0
   16: if r6 == 0x0 goto +0x1c
   17: w1 = *(u32 *)(r6 + 0x2c)
   18: w1 = w1
   19: r2 = r1
   20: r1 = 0x0
   21: call TypedSockets.Store
   22: w1 = *(u32 *)(r6 + 0x48)
   23: w1 = w1
   24: r2 = r1
   25: r1 = 0x1
   26: call TypedSockets.Store
   27: r1 = r6
   28: call 0x60
   29: r1 = r0
   30: if r1 == 0x0 goto +0xa
   31: w1 = *(u32 *)(r1 + 0x0)
   32: w2 = 0x1
   33: if w1 > 0x0 goto +0x1
   34: w2 = 0x0
   35: w1 = w2
   36: r1 <<= 0x20
   37: r1 s>>= 0x20
   38: r2 = r1
   39: r1 = 0x2
   40: call TypedSockets.Store
   41: r1 = r6
   42: call 0x56
   43: w0 = 0x0
   44: exit
   45: w0 = 0x0
   46: exit
        ; insn 3: GlobalData ListenPort
        ; insn 21: Call TypedSockets.Store
        ; insn 26: Call TypedSockets.Store
        ; insn 40: Call TypedSockets.Store

TypedSockets.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
