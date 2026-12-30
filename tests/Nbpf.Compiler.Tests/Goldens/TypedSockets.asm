object Nbpf.Compiler.Fixtures.TypedSockets

TypedSockets.Find:  ; 55 slots, stack 40 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x28) = 0x0
    1: *(u64 *)(r10 - 0x20) = 0x0
    2: *(u64 *)(r10 - 0x18) = 0x0
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u32 *)(r10 - 0x8) = 0x0
    5: w2 = 0x7f000001
    6: w2 = w2
    7: r2 = be32 r2
    8: *(u32 *)(r10 - 0x24) = w2
    9: r2 = global[ListenPort] ll
   11: w2 = *(u16 *)(r2 + 0x0)
   12: w2 = w2
   13: r2 = be16 r2
   14: *(u16 *)(r10 - 0x1e) = w2
   15: r2 = -0x1
   16: r3 = 0x0
   17: r4 = r2
   18: r5 = r3
   19: r2 = r10
   20: r2 += -0x28
   21: r3 = 0xc
   22: call 0x54
   23: r6 = r0
   24: if r6 == 0x0 goto +0x1c
   25: w1 = *(u32 *)(r6 + 0x2c)
   26: w1 = w1
   27: r2 = r1
   28: r1 = 0x0
   29: call TypedSockets.Store
   30: w1 = *(u32 *)(r6 + 0x48)
   31: w1 = w1
   32: r2 = r1
   33: r1 = 0x1
   34: call TypedSockets.Store
   35: r1 = r6
   36: call 0x60
   37: r1 = r0
   38: if r1 == 0x0 goto +0xa
   39: w1 = *(u32 *)(r1 + 0x0)
   40: w2 = 0x1
   41: if w1 > 0x0 goto +0x1
   42: w2 = 0x0
   43: w1 = w2
   44: r1 <<= 0x20
   45: r1 s>>= 0x20
   46: r2 = r1
   47: r1 = 0x2
   48: call TypedSockets.Store
   49: r1 = r6
   50: call 0x56
   51: w0 = 0x0
   52: exit
   53: w0 = 0x0
   54: exit
        ; insn 9: GlobalData ListenPort
        ; insn 29: Call TypedSockets.Store
        ; insn 34: Call TypedSockets.Store
        ; insn 48: Call TypedSockets.Store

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
