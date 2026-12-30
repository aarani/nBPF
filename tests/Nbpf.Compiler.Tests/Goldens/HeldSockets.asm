object Nbpf.Compiler.Fixtures.HeldSockets

HeldSockets.Find:  ; 75 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = *(u64 *)(r10 - 0x10)
    4: if r1 == 0x0 goto +0x1
    5: goto +0x2
    6: r1 = *(u64 *)(r10 - 0x8)
    7: if r1 == 0x0 goto +0x2
    8: r1 = 0x0
    9: goto +0x2
   10: r2 = 0x1
   11: r1 = r2
   12: r2 = r1
   13: r1 = 0x0
   14: call HeldSockets.Store
   15: *(u64 *)(r10 - 0x38) = 0x0
   16: *(u64 *)(r10 - 0x30) = 0x0
   17: *(u64 *)(r10 - 0x28) = 0x0
   18: *(u64 *)(r10 - 0x20) = 0x0
   19: *(u32 *)(r10 - 0x18) = 0x0
   20: w1 = 0x7f000001
   21: w1 = w1
   22: r1 = be32 r1
   23: *(u32 *)(r10 - 0x34) = w1
   24: r1 = global[ListenPort] ll
   26: w1 = *(u16 *)(r1 + 0x0)
   27: w1 = w1
   28: r1 = be16 r1
   29: *(u16 *)(r10 - 0x2e) = w1
   30: r1 = -0x1
   31: r2 = 0x0
   32: r4 = r1
   33: r1 = r6
   34: r5 = r2
   35: r2 = r10
   36: r2 += -0x38
   37: r3 = 0xc
   38: call 0x54
   39: r1 = r0
   40: *(u64 *)(r10 - 0x10) = r1
   41: r1 = *(u64 *)(r10 - 0x10)
   42: if r1 == 0x0 goto +0x1e
   43: r1 = *(u64 *)(r10 - 0x10)
   44: w1 = *(u32 *)(r1 + 0x2c)
   45: w1 = w1
   46: r2 = r1
   47: r1 = 0x1
   48: call HeldSockets.Store
   49: r1 = r10
   50: r1 += -0x10
   51: call HeldSockets.StoreState
   52: r1 = *(u64 *)(r10 - 0x10)
   53: call 0x60
   54: r1 = r0
   55: *(u64 *)(r10 - 0x8) = r1
   56: r1 = *(u64 *)(r10 - 0x8)
   57: if r1 == 0x0 goto +0xb
   58: r1 = *(u64 *)(r10 - 0x8)
   59: w1 = *(u32 *)(r1 + 0x0)
   60: w2 = 0x1
   61: if w1 > 0x0 goto +0x1
   62: w2 = 0x0
   63: w1 = w2
   64: r1 <<= 0x20
   65: r1 s>>= 0x20
   66: r2 = r1
   67: r1 = 0x3
   68: call HeldSockets.Store
   69: r1 = *(u64 *)(r10 - 0x10)
   70: call 0x56
   71: w0 = 0x0
   72: exit
   73: w0 = 0x0
   74: exit
        ; insn 14: Call HeldSockets.Store
        ; insn 24: GlobalData ListenPort
        ; insn 48: Call HeldSockets.Store
        ; insn 51: Call HeldSockets.StoreState
        ; insn 68: Call HeldSockets.Store

HeldSockets.Nothing:  ; 11 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = *(u64 *)(r10 - 0x10)
    3: if r1 == 0x0 goto +0x1
    4: goto +0x2
    5: r1 = *(u64 *)(r10 - 0x8)
    6: if r1 == 0x0 goto +0x2
    7: w0 = 0x1
    8: exit
    9: w0 = 0x2
   10: exit

HeldSockets.Lookup:  ; 25 slots, stack 56 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u32 *)(r10 - 0x18) = 0x0
    7: r2 = -0x1
    8: r3 = 0x0
    9: r4 = r2
   10: r5 = r3
   11: r2 = r10
   12: r2 += -0x38
   13: r3 = 0xc
   14: call 0x54
   15: r1 = r0
   16: *(u64 *)(r10 - 0x10) = r1
   17: r1 = *(u64 *)(r10 - 0x10)
   18: if r1 == 0x0 goto +0x4
   19: r1 = *(u64 *)(r10 - 0x10)
   20: call 0x56
   21: w0 = 0x1
   22: exit
   23: w0 = 0x2
   24: exit

HeldSockets.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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

HeldSockets.StoreState:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x48)
    2: w1 = w1
    3: r2 = r1
    4: r1 = 0x2
    5: call HeldSockets.Store
    6: r0 = 0x0
    7: exit
        ; insn 5: Call HeldSockets.Store
