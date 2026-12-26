object Nbpf.Compiler.Fixtures.SelftestGetStack

SelftestGetStack.Collect:  ; 59 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[stackdata] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x30
    9: call 0xe
   10: r1 = r0
   11: w1 = w1
   12: *(u32 *)(r7 + 0x0) = w1
   13: r1 = r7
   14: r1 += 0x10
   15: r2 = 0x0
   16: r4 = r2
   17: r2 = r1
   18: r1 = r6
   19: r3 = 0x320
   20: call 0x43
   21: r1 = r0
   22: w1 = w1
   23: *(u32 *)(r7 + 0x4) = w1
   24: r1 = r7
   25: r1 += 0x330
   26: r2 = 0x100
   27: r4 = r2
   28: r2 = r1
   29: r1 = r6
   30: r3 = 0x320
   31: call 0x43
   32: r1 = r0
   33: w1 = w1
   34: *(u32 *)(r7 + 0x8) = w1
   35: r1 = r7
   36: r1 += 0x650
   37: r2 = 0x900
   38: r4 = r2
   39: r2 = r1
   40: r1 = r6
   41: r3 = 0xc80
   42: call 0x43
   43: r1 = r0
   44: w1 = w1
   45: *(u32 *)(r7 + 0xc) = w1
   46: r1 = 0xffffffff ll
   48: r3 = r1
   49: r1 = r6
   50: r4 = r7
   51: r2 = map[perfmap] ll
   53: r5 = 0x12d0
   54: call 0x19
   55: w0 = 0x0
   56: exit
   57: w0 = 0x0
   58: exit
        ; insn 2: MapFd stackdata
        ; insn 51: MapFd perfmap
