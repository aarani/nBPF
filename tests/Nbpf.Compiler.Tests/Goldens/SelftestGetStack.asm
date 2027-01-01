object Nbpf.Compiler.Fixtures.SelftestGetStack

SelftestGetStack.Collect:  ; 42 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[stackdata] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x1f
    9: call 0xe
   10: *(u32 *)(r7 + 0x0) = w0
   11: r2 = r7
   12: r2 += 0x10
   13: r1 = r6
   14: r3 = 0x320
   15: r4 = 0x0
   16: call 0x43
   17: *(u32 *)(r7 + 0x4) = w0
   18: r2 = r7
   19: r2 += 0x330
   20: r1 = r6
   21: r3 = 0x320
   22: r4 = 0x100
   23: call 0x43
   24: *(u32 *)(r7 + 0x8) = w0
   25: r2 = r7
   26: r2 += 0x650
   27: r1 = r6
   28: r3 = 0xc80
   29: r4 = 0x900
   30: call 0x43
   31: *(u32 *)(r7 + 0xc) = w0
   32: r3 = 0xffffffff ll
   34: r1 = r6
   35: r4 = r7
   36: r2 = map[perfmap] ll
   38: r5 = 0x12d0
   39: call 0x19
   40: w0 = 0x0
   41: exit
        ; insn 2: MapFd stackdata
        ; insn 36: MapFd perfmap
