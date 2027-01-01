object Nbpf.Compiler.Fixtures.TypedTimers

TypedTimers.Start:  ; 34 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x18
    8: r1 = r6
    9: call 0x5d
   10: r1 = *(u64 *)(r6 + 0x18)
   11: r1 += 0x1
   12: *(u64 *)(r6 + 0x18) = r1
   13: r1 = r6
   14: call 0x5e
   15: r1 = r6
   16: r1 += 0x8
   17: r2 = map[states] ll
   19: r3 = 0x1
   20: call 0xa9
   21: if r0 != 0x0 goto +0xa
   22: r1 = r6
   23: r1 += 0x8
   24: r2 = func TypedTimers.Fire#1 ll
   26: call 0xaa
   27: r6 += 0x8
   28: r1 = r6
   29: r2 = 0xf4240
   30: r3 = 0x0
   31: call 0xab
   32: w0 = 0x0
   33: exit
        ; insn 1: MapFd states
        ; insn 17: MapFd states
        ; insn 24: Function TypedTimers.Fire#1

TypedTimers.Fire#1:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r3 + 0x20)
    1: r1 += 0x1
    2: *(u64 *)(r3 + 0x20) = r1
    3: r0 = 0x0
    4: exit
