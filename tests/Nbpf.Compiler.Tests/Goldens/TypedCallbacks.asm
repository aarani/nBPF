object Nbpf.Compiler.Fixtures.TypedCallbacks

TypedCallbacks.Run:  ; 37 slots, stack 24 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x10) = 0x1
    1: *(u64 *)(r10 - 0x18) = 0x64
    2: r1 = map[values] ll
    4: r2 = r10
    5: r2 += -0x10
    6: r3 = r10
    7: r3 += -0x18
    8: r4 = 0x0
    9: call 0x2
   10: *(u32 *)(r10 - 0x10) = 0x2
   11: *(u64 *)(r10 - 0x18) = 0xc8
   12: r1 = map[values] ll
   14: r2 = r10
   15: r2 += -0x10
   16: r3 = r10
   17: r3 += -0x18
   18: r4 = 0x0
   19: call 0x2
   20: *(u64 *)(r10 - 0x8) = 0x0
   21: r2 = func TypedCallbacks.Visit#1 ll
   23: r1 = map[values] ll
   25: r3 = r10
   26: r3 += -0x8
   27: r4 = 0x0
   28: call 0xa4
   29: r2 = r0
   30: r1 = 0x2
   31: call TypedCallbacks.Store
   32: r2 = *(u64 *)(r10 - 0x8)
   33: r1 = 0x3
   34: call TypedCallbacks.Store
   35: w0 = 0x0
   36: exit
        ; insn 2: MapFd values
        ; insn 12: MapFd values
        ; insn 21: Function TypedCallbacks.Visit#1
        ; insn 23: MapFd values
        ; insn 31: Call TypedCallbacks.Store
        ; insn 34: Call TypedCallbacks.Store

TypedCallbacks.Visit#1:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r4 + 0x0)
    1: w2 = *(u32 *)(r2 + 0x0)
    2: r3 = *(u64 *)(r3 + 0x0)
    3: r2 += r3
    4: r1 += r2
    5: *(u64 *)(r4 + 0x0) = r1
    6: r0 = 0x0
    7: exit

TypedCallbacks.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
