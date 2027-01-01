object Nbpf.Compiler.Fixtures.TypedSockets

TypedSockets.Find:  ; 40 slots, stack 40 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x28) = 0x0
    1: *(u64 *)(r10 - 0x20) = 0x0
    2: *(u64 *)(r10 - 0x18) = 0x0
    3: *(u64 *)(r10 - 0x10) = 0x0
    4: *(u32 *)(r10 - 0x8) = 0x0
    5: *(u32 *)(r10 - 0x24) = 0x100007f
    6: r2 = global[ListenPort] ll
    8: w2 = *(u16 *)(r2 + 0x0)
    9: r2 = be16 r2
   10: *(u16 *)(r10 - 0x1e) = w2
   11: r2 = r10
   12: r2 += -0x28
   13: r3 = 0xc
   14: r4 = -0x1
   15: r5 = 0x0
   16: call 0x54
   17: r6 = r0
   18: if r6 == 0x0 goto +0x13
   19: w2 = *(u32 *)(r6 + 0x2c)
   20: r1 = 0x0
   21: call TypedSockets.Store
   22: w2 = *(u32 *)(r6 + 0x48)
   23: r1 = 0x1
   24: call TypedSockets.Store
   25: r1 = r6
   26: call 0x60
   27: if r0 == 0x0 goto +0x8
   28: w1 = *(u32 *)(r0 + 0x0)
   29: w2 = 0x1
   30: if w1 > 0x0 goto +0x1
   31: w2 = 0x0
   32: r2 <<= 0x20
   33: r2 s>>= 0x20
   34: r1 = 0x2
   35: call TypedSockets.Store
   36: r1 = r6
   37: call 0x56
   38: w0 = 0x0
   39: exit
        ; insn 6: GlobalData ListenPort
        ; insn 21: Call TypedSockets.Store
        ; insn 24: Call TypedSockets.Store
        ; insn 35: Call TypedSockets.Store

TypedSockets.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
