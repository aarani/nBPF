object Nbpf.Compiler.Fixtures.XdpFragsLength

XdpFragsLength.Measure:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: call 0xbc
    3: r1 = global[Length] ll
    5: *(u64 *)(r1 + 0x0) = r0
    6: w1 = *(u32 *)(r6 + 0x4)
    7: w2 = *(u32 *)(r6 + 0x0)
    8: r1 -= r2
    9: r2 = global[FirstLength] ll
   11: *(u64 *)(r2 + 0x0) = r1
   12: *(u8 *)(r10 - 0x8) = 0x0
   13: if r0 <= 0x0 goto +0xc
   14: w0 -= 0x1
   15: r1 = r6
   16: r2 = r0
   17: r3 = r10
   18: r3 += -0x8
   19: r4 = 0x1
   20: call 0xbd
   21: if r0 != 0x0 goto +0x4
   22: w1 = *(u8 *)(r10 - 0x8)
   23: r2 = global[Last] ll
   25: *(u8 *)(r2 + 0x0) = w1
   26: w0 = 0x2
   27: exit
        ; insn 3: GlobalData Length
        ; insn 9: GlobalData FirstLength
        ; insn 23: GlobalData Last
