object Nbpf.Compiler.Fixtures.SelftestTailCall3

SelftestTailCall3.Classifier0:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit

SelftestTailCall3.Classifier1:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x1
    1: exit

SelftestTailCall3.Classifier2:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x2
    1: exit

SelftestTailCall3.Entry:  ; 63 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: r2 = map[jmpTable] ll
    4: r3 = 0x0
    5: call 0xc
    6: r1 = r6
    7: r2 = map[jmpTable] ll
    9: r3 = 0x0
   10: call 0xc
   11: r1 = r6
   12: r2 = map[jmpTable] ll
   14: r3 = 0x0
   15: call 0xc
   16: r1 = r6
   17: r2 = map[jmpTable] ll
   19: r3 = 0x0
   20: call 0xc
   21: r1 = r6
   22: r2 = map[jmpTable] ll
   24: r3 = 0x1
   25: call 0xc
   26: r1 = r6
   27: r2 = map[jmpTable] ll
   29: r3 = 0x1
   30: call 0xc
   31: r1 = r6
   32: r2 = map[jmpTable] ll
   34: r3 = 0x1
   35: call 0xc
   36: r1 = r6
   37: r2 = map[jmpTable] ll
   39: r3 = 0x1
   40: call 0xc
   41: r1 = r6
   42: r2 = map[jmpTable] ll
   44: r3 = 0x2
   45: call 0xc
   46: r1 = r6
   47: r2 = map[jmpTable] ll
   49: r3 = 0x2
   50: call 0xc
   51: r1 = r6
   52: r2 = map[jmpTable] ll
   54: r3 = 0x2
   55: call 0xc
   56: r1 = r6
   57: r2 = map[jmpTable] ll
   59: r3 = 0x2
   60: call 0xc
   61: w0 = 0x3
   62: exit
        ; insn 2: MapFd jmpTable
        ; insn 7: MapFd jmpTable
        ; insn 12: MapFd jmpTable
        ; insn 17: MapFd jmpTable
        ; insn 22: MapFd jmpTable
        ; insn 27: MapFd jmpTable
        ; insn 32: MapFd jmpTable
        ; insn 37: MapFd jmpTable
        ; insn 42: MapFd jmpTable
        ; insn 47: MapFd jmpTable
        ; insn 52: MapFd jmpTable
        ; insn 57: MapFd jmpTable
