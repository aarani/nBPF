object Nbpf.Compiler.Fixtures.HeldSockets

HeldSockets.Find:  ; 58 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = *(u64 *)(r10 - 0x10)
    4: if r1 != 0x0 goto +0x2
    5: r1 = *(u64 *)(r10 - 0x8)
    6: if r1 == 0x0 goto +0x2
    7: r2 = 0x0
    8: goto +0x1
    9: r2 = 0x1
   10: r1 = 0x0
   11: call HeldSockets.Store
   12: *(u64 *)(r10 - 0x38) = 0x0
   13: *(u64 *)(r10 - 0x30) = 0x0
   14: *(u64 *)(r10 - 0x28) = 0x0
   15: *(u64 *)(r10 - 0x20) = 0x0
   16: *(u32 *)(r10 - 0x18) = 0x0
   17: *(u32 *)(r10 - 0x34) = 0x100007f
   18: r1 = global[ListenPort] ll
   20: w1 = *(u16 *)(r1 + 0x0)
   21: r1 = be16 r1
   22: *(u16 *)(r10 - 0x2e) = w1
   23: r1 = r6
   24: r2 = r10
   25: r2 += -0x38
   26: r3 = 0xc
   27: r4 = -0x1
   28: r5 = 0x0
   29: call 0x54
   30: *(u64 *)(r10 - 0x10) = r0
   31: r1 = *(u64 *)(r10 - 0x10)
   32: if r1 == 0x0 goto +0x17
   33: r1 = *(u64 *)(r10 - 0x10)
   34: w2 = *(u32 *)(r1 + 0x2c)
   35: r1 = 0x1
   36: call HeldSockets.Store
   37: r1 = r10
   38: r1 += -0x10
   39: call HeldSockets.StoreState
   40: r1 = *(u64 *)(r10 - 0x10)
   41: call 0x60
   42: *(u64 *)(r10 - 0x8) = r0
   43: r1 = *(u64 *)(r10 - 0x8)
   44: if r1 == 0x0 goto +0x9
   45: r1 = *(u64 *)(r10 - 0x8)
   46: w1 = *(u32 *)(r1 + 0x0)
   47: w2 = 0x1
   48: if w1 > 0x0 goto +0x1
   49: w2 = 0x0
   50: r2 <<= 0x20
   51: r2 s>>= 0x20
   52: r1 = 0x3
   53: call HeldSockets.Store
   54: r1 = *(u64 *)(r10 - 0x10)
   55: call 0x56
   56: w0 = 0x0
   57: exit
        ; insn 11: Call HeldSockets.Store
        ; insn 18: GlobalData ListenPort
        ; insn 36: Call HeldSockets.Store
        ; insn 39: Call HeldSockets.StoreState
        ; insn 53: Call HeldSockets.Store

HeldSockets.Nothing:  ; 10 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = *(u64 *)(r10 - 0x10)
    3: if r1 != 0x0 goto +0x2
    4: r1 = *(u64 *)(r10 - 0x8)
    5: if r1 == 0x0 goto +0x2
    6: w0 = 0x1
    7: exit
    8: w0 = 0x2
    9: exit

HeldSockets.Lookup:  ; 22 slots, stack 56 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u32 *)(r10 - 0x18) = 0x0
    7: r2 = r10
    8: r2 += -0x38
    9: r3 = 0xc
   10: r4 = -0x1
   11: r5 = 0x0
   12: call 0x54
   13: *(u64 *)(r10 - 0x10) = r0
   14: r1 = *(u64 *)(r10 - 0x10)
   15: if r1 == 0x0 goto +0x4
   16: r1 = *(u64 *)(r10 - 0x10)
   17: call 0x56
   18: w0 = 0x1
   19: exit
   20: w0 = 0x2
   21: exit

HeldSockets.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

HeldSockets.StoreState:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x48)
    2: r1 = 0x2
    3: call HeldSockets.Store
    4: r0 = 0x0
    5: exit
        ; insn 3: Call HeldSockets.Store
