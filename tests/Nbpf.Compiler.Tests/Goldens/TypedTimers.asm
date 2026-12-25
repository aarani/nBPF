object Nbpf.Compiler.Fixtures.TypedTimers

TypedTimers.Start:  ; 39 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x1d
    8: r1 = r6
    9: call 0x5d
   10: r1 = *(u64 *)(r6 + 0x18)
   11: r2 = 0x1
   12: r1 += r2
   13: *(u64 *)(r6 + 0x18) = r1
   14: r1 = r6
   15: call 0x5e
   16: r1 = r6
   17: r1 += 0x8
   18: r2 = 0x1
   19: r3 = r2
   20: r2 = map[states] ll
   22: call 0xa9
   23: r1 = r0
   24: if r1 != 0x0 goto +0xa
   25: r1 = r6
   26: r1 += 0x8
   27: r2 = func TypedTimers.Fire#1 ll
   29: call 0xaa
   30: r1 = r6
   31: r1 += 0x8
   32: r2 = 0xf4240
   33: r3 = 0x0
   34: call 0xab
   35: w0 = 0x0
   36: exit
   37: w0 = 0x0
   38: exit
        ; insn 1: MapFd states
        ; insn 20: MapFd states
        ; insn 27: Function TypedTimers.Fire#1

TypedTimers.Fire#1:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = r2
    1: r2 = r3
    2: r1 = *(u64 *)(r2 + 0x20)
    3: r3 = 0x1
    4: r1 += r3
    5: *(u64 *)(r2 + 0x20) = r1
    6: r1 = 0x0
    7: r0 = r1
    8: exit
