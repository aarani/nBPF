object Nbpf.Compiler.Fixtures.MapCreation

MapCreation.Count:  ; 52 slots, stack 16 bytes (0 spilled)
    0: r1 = 0x1
    1: *(u64 *)(r10 - 0x8) = r1
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: r1 = 0x0
    4: r4 = r1
    5: r1 = map[sparse] ll
    7: r2 = r10
    8: r2 += -0x10
    9: r3 = r10
   10: r3 += -0x8
   11: call 0x2
   12: *(u32 *)(r10 - 0x10) = 0x1
   13: r1 = 0x0
   14: r4 = r1
   15: r1 = map[plain] ll
   17: r2 = r10
   18: r2 += -0x10
   19: r3 = r10
   20: r3 += -0x8
   21: call 0x2
   22: r1 = 0x0
   23: r3 = r1
   24: r1 = map[queue] ll
   26: r2 = r10
   27: r2 += -0x8
   28: call 0x57
   29: r1 = r0
   30: if r1 == 0x0 goto +0x0
   31: r1 = 0x0
   32: r3 = r1
   33: r1 = map[stack] ll
   35: r2 = r10
   36: r2 += -0x8
   37: call 0x57
   38: r1 = r0
   39: if r1 == 0x0 goto +0x0
   40: *(u32 *)(r10 - 0x10) = 0x1
   41: r1 = map[locked] ll
   43: r2 = r10
   44: r2 += -0x10
   45: call 0x1
   46: r1 = r0
   47: if r1 == 0x0 goto +0x2
   48: w0 = 0x2
   49: exit
   50: w0 = 0x1
   51: exit
        ; insn 5: MapFd sparse
        ; insn 15: MapFd plain
        ; insn 24: MapFd queue
        ; insn 33: MapFd stack
        ; insn 41: MapFd locked
