object Nbpf.Compiler.Fixtures.MapCreation

MapCreation.Count:  ; 42 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x1
    1: *(u32 *)(r10 - 0x10) = 0x1
    2: r1 = map[sparse] ll
    4: r2 = r10
    5: r2 += -0x10
    6: r3 = r10
    7: r3 += -0x8
    8: r4 = 0x0
    9: call 0x2
   10: *(u32 *)(r10 - 0x10) = 0x1
   11: r1 = map[plain] ll
   13: r2 = r10
   14: r2 += -0x10
   15: r3 = r10
   16: r3 += -0x8
   17: r4 = 0x0
   18: call 0x2
   19: r1 = map[queue] ll
   21: r2 = r10
   22: r2 += -0x8
   23: r3 = 0x0
   24: call 0x57
   25: r1 = map[stack] ll
   27: r2 = r10
   28: r2 += -0x8
   29: r3 = 0x0
   30: call 0x57
   31: *(u32 *)(r10 - 0x10) = 0x1
   32: r1 = map[locked] ll
   34: r2 = r10
   35: r2 += -0x10
   36: call 0x1
   37: if r0 == 0x0 goto +0x2
   38: w0 = 0x2
   39: exit
   40: w0 = 0x1
   41: exit
        ; insn 2: MapFd sparse
        ; insn 11: MapFd plain
        ; insn 19: MapFd queue
        ; insn 25: MapFd stack
        ; insn 32: MapFd locked
