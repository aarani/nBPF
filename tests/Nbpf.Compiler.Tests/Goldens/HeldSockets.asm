object Nbpf.Compiler.Fixtures.HeldSockets

HeldSockets.Find:  ; 59 slots, stack 56 bytes (0 spilled)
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
   32: if r1 == 0x0 goto +0x18
   33: r1 = *(u64 *)(r10 - 0x10)
   34: w2 = *(u32 *)(r1 + 0x2c)
   35: r1 = 0x1
   36: call HeldSockets.Store
   37: r1 = *(u64 *)(r10 - 0x10)
   38: w2 = *(u32 *)(r1 + 0x48)
   39: r1 = 0x2
   40: call HeldSockets.Store
   41: r1 = *(u64 *)(r10 - 0x10)
   42: call 0x60
   43: *(u64 *)(r10 - 0x8) = r0
   44: r1 = *(u64 *)(r10 - 0x8)
   45: if r1 == 0x0 goto +0x9
   46: r1 = *(u64 *)(r10 - 0x8)
   47: w1 = *(u32 *)(r1 + 0x0)
   48: w2 = 0x1
   49: if w1 > 0x0 goto +0x1
   50: w2 = 0x0
   51: r2 <<= 0x20
   52: r2 s>>= 0x20
   53: r1 = 0x3
   54: call HeldSockets.Store
   55: r1 = *(u64 *)(r10 - 0x10)
   56: call 0x56
   57: w0 = 0x0
   58: exit
        ; insn 11: Call HeldSockets.Store
        ; insn 18: GlobalData ListenPort
        ; insn 36: Call HeldSockets.Store
        ; insn 40: Call HeldSockets.Store
        ; insn 54: Call HeldSockets.Store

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
