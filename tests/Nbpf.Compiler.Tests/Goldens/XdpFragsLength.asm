object Nbpf.Compiler.Fixtures.XdpFragsLength

XdpFragsLength.Measure:  ; 32 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: call 0xbc
    3: r1 = r0
    4: r2 = global[Length] ll
    6: *(u64 *)(r2 + 0x0) = r1
    7: w2 = *(u32 *)(r6 + 0x4)
    8: w3 = *(u32 *)(r6 + 0x0)
    9: r2 -= r3
   10: r3 = global[FirstLength] ll
   12: *(u64 *)(r3 + 0x0) = r2
   13: *(u8 *)(r10 - 0x8) = 0x0
   14: r2 = 0x0
   15: if r1 <= r2 goto +0xe
   16: w1 = w1
   17: w1 -= 0x1
   18: r2 = r1
   19: r1 = r6
   20: r3 = r10
   21: r3 += -0x8
   22: r4 = 0x1
   23: call 0xbd
   24: r1 = r0
   25: if r1 != 0x0 goto +0x4
   26: w1 = *(u8 *)(r10 - 0x8)
   27: r2 = global[Last] ll
   29: *(u8 *)(r2 + 0x0) = w1
   30: w0 = 0x2
   31: exit
        ; insn 4: GlobalData Length
        ; insn 10: GlobalData FirstLength
        ; insn 27: GlobalData Last
