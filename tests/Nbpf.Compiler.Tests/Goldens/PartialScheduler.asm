object Nbpf.Compiler.Fixtures.PartialScheduler

Scheduler.Init:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: w0 = 0x0
   10: exit
        ; insn 1: MapFd calls

Scheduler.Running:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd calls
