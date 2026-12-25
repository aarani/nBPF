object Nbpf.Compiler.Fixtures.Syscalls

Syscalls.Add:  ; 25 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: r1 = *(u64 *)(r6 + 0x0)
    2: r2 = *(u64 *)(r6 + 0x8)
    3: r1 += r2
    4: *(u64 *)(r6 + 0x10) = r1
    5: w1 = 0x1
    6: *(u32 *)(r6 + 0x18) = w1
    7: w1 = 0x0
    8: *(u32 *)(r6 + 0x1c) = w1
    9: *(u64 *)(r10 - 0x10) = 0x0
   10: *(u64 *)(r10 - 0x8) = 0x0
   11: *(u32 *)(r10 - 0x10) = 0x2
   12: *(u32 *)(r10 - 0xc) = 0x4
   13: *(u32 *)(r10 - 0x8) = 0x8
   14: *(u32 *)(r10 - 0x4) = 0x1
   15: r1 = 0x0
   16: r2 = r10
   17: r2 += -0x10
   18: r3 = 0x10
   19: call 0xa6
   20: r1 = r0
   21: w1 = w1
   22: *(u32 *)(r6 + 0x20) = w1
   23: w0 = 0x7
   24: exit

Syscalls.Nothing:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x3
    1: exit

Syscalls.Refuses:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = -0x2
    1: exit
