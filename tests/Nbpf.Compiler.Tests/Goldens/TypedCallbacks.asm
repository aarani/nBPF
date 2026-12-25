object Nbpf.Compiler.Fixtures.TypedCallbacks

TypedCallbacks.Run:  ; 44 slots, stack 24 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x10) = 0x1
    1: r1 = 0x64
    2: *(u64 *)(r10 - 0x18) = r1
    3: r1 = 0x0
    4: r4 = r1
    5: r1 = map[values] ll
    7: r2 = r10
    8: r2 += -0x10
    9: r3 = r10
   10: r3 += -0x18
   11: call 0x2
   12: *(u32 *)(r10 - 0x10) = 0x2
   13: r1 = 0xc8
   14: *(u64 *)(r10 - 0x18) = r1
   15: r1 = 0x0
   16: r4 = r1
   17: r1 = map[values] ll
   19: r2 = r10
   20: r2 += -0x10
   21: r3 = r10
   22: r3 += -0x18
   23: call 0x2
   24: *(u64 *)(r10 - 0x8) = 0x0
   25: r1 = func TypedCallbacks.Visit#1 ll
   27: r2 = r1
   28: r1 = map[values] ll
   30: r3 = r10
   31: r3 += -0x8
   32: r4 = 0x0
   33: call 0xa4
   34: r1 = r0
   35: r2 = r1
   36: r1 = 0x2
   37: call TypedCallbacks.Store
   38: r1 = *(u64 *)(r10 - 0x8)
   39: r2 = r1
   40: r1 = 0x3
   41: call TypedCallbacks.Store
   42: w0 = 0x0
   43: exit
        ; insn 5: MapFd values
        ; insn 17: MapFd values
        ; insn 25: Function TypedCallbacks.Visit#1
        ; insn 28: MapFd values
        ; insn 37: Call TypedCallbacks.Store
        ; insn 41: Call TypedCallbacks.Store

TypedCallbacks.Visit#1:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r1 = r2
    1: r2 = r3
    2: r3 = r4
    3: r4 = *(u64 *)(r3 + 0x0)
    4: w1 = *(u32 *)(r1 + 0x0)
    5: w1 = w1
    6: r2 = *(u64 *)(r2 + 0x0)
    7: r1 += r2
    8: r2 = r4
    9: r2 += r1
   10: *(u64 *)(r3 + 0x0) = r2
   11: r1 = 0x0
   12: r0 = r1
   13: exit

TypedCallbacks.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
