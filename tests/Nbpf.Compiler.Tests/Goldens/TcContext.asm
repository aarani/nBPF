object Nbpf.Compiler.Fixtures.TcContext

TcContext.ControlBlock:  ; 53 slots, stack 16 bytes (16 spilled)
    0: *(u64 *)(r10 - 0x8) = r1
    1: r0 = *(u64 *)(r10 - 0x8)
    2: w7 = *(u32 *)(r0 + 0x30)
    3: r5 = *(u64 *)(r10 - 0x8)
    4: w0 = *(u32 *)(r5 + 0x34)
    5: *(u64 *)(r10 - 0x10) = r0
    6: r0 = *(u64 *)(r10 - 0x8)
    7: w9 = *(u32 *)(r0 + 0x38)
    8: r0 = *(u64 *)(r10 - 0x8)
    9: w6 = *(u32 *)(r0 + 0x3c)
   10: r0 = *(u64 *)(r10 - 0x8)
   11: w8 = *(u32 *)(r0 + 0x40)
   12: w1 = w7
   13: r2 = r1
   14: r1 = 0x0
   15: call TcContext.Set
   16: r0 = *(u64 *)(r10 - 0x10)
   17: w1 = w0
   18: r2 = r1
   19: r1 = 0x1
   20: call TcContext.Set
   21: w1 = w9
   22: r2 = r1
   23: r1 = 0x2
   24: call TcContext.Set
   25: w1 = w6
   26: r2 = r1
   27: r1 = 0x3
   28: call TcContext.Set
   29: w1 = w8
   30: r2 = r1
   31: r1 = 0x4
   32: call TcContext.Set
   33: r0 = *(u64 *)(r10 - 0x8)
   34: *(u32 *)(r0 + 0x30) = w8
   35: r0 = *(u64 *)(r10 - 0x8)
   36: *(u32 *)(r0 + 0x34) = w6
   37: r1 = r9
   38: w1 += 0x1
   39: r0 = *(u64 *)(r10 - 0x8)
   40: *(u32 *)(r0 + 0x38) = w1
   41: r0 = *(u64 *)(r10 - 0x8)
   42: r5 = *(u64 *)(r10 - 0x10)
   43: *(u32 *)(r0 + 0x3c) = w5
   44: r0 = *(u64 *)(r10 - 0x8)
   45: *(u32 *)(r0 + 0x40) = w7
   46: r0 = *(u64 *)(r10 - 0x8)
   47: *(u32 *)(r0 + 0x8) = w7
   48: r0 = *(u64 *)(r10 - 0x8)
   49: r5 = *(u64 *)(r10 - 0x10)
   50: *(u32 *)(r0 + 0x20) = w5
   51: w0 = 0x0
   52: exit
        ; insn 15: Call TcContext.Set
        ; insn 20: Call TcContext.Set
        ; insn 24: Call TcContext.Set
        ; insn 28: Call TcContext.Set
        ; insn 32: Call TcContext.Set

TcContext.OfTheSocket:  ; 83 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0xa8)
    1: if r6 == 0x0 goto +0x4f
    2: w1 = *(u32 *)(r6 + 0x4)
    3: w1 = w1
    4: r2 = r1
    5: r1 = 0x8
    6: call TcContext.Set
    7: w1 = *(u32 *)(r6 + 0x48)
    8: w1 = w1
    9: r2 = r1
   10: r1 = 0x9
   11: call TcContext.Set
   12: w1 = *(u32 *)(r6 + 0x18)
   13: w1 = w1
   14: r2 = r1
   15: r1 = 0xa
   16: call TcContext.Set
   17: w1 = *(u32 *)(r6 + 0x34)
   18: w1 = w1
   19: r2 = r1
   20: r1 = 0xb
   21: call TcContext.Set
   22: w1 = *(u32 *)(r6 + 0x1c)
   23: w1 = w1
   24: r2 = r1
   25: r1 = 0xc
   26: call TcContext.Set
   27: w1 = *(u32 *)(r6 + 0x20)
   28: w1 = w1
   29: r2 = r1
   30: r1 = 0xd
   31: call TcContext.Set
   32: w1 = *(u32 *)(r6 + 0x24)
   33: w1 = w1
   34: r2 = r1
   35: r1 = 0xe
   36: call TcContext.Set
   37: w1 = *(u32 *)(r6 + 0x28)
   38: w1 = w1
   39: r2 = r1
   40: r1 = 0xf
   41: call TcContext.Set
   42: w1 = *(u32 *)(r6 + 0x38)
   43: w1 = w1
   44: r2 = r1
   45: r1 = 0x10
   46: call TcContext.Set
   47: w1 = *(u32 *)(r6 + 0x3c)
   48: w1 = w1
   49: r2 = r1
   50: r1 = 0x11
   51: call TcContext.Set
   52: w1 = *(u32 *)(r6 + 0x40)
   53: w1 = w1
   54: r2 = r1
   55: r1 = 0x12
   56: call TcContext.Set
   57: w1 = *(u32 *)(r6 + 0x44)
   58: w1 = w1
   59: r2 = r1
   60: r1 = 0x13
   61: call TcContext.Set
   62: r1 = r6
   63: call 0x5f
   64: r6 = r0
   65: if r6 == 0x0 goto +0xd
   66: w1 = *(u32 *)(r6 + 0x10)
   67: w1 += 0x1
   68: w1 = w1
   69: r2 = r1
   70: r1 = 0x14
   71: call TcContext.Set
   72: w1 = *(u32 *)(r6 + 0x28)
   73: w1 = w1
   74: r2 = r1
   75: r1 = 0x15
   76: call TcContext.Set
   77: w0 = 0x0
   78: exit
   79: w0 = 0x2
   80: exit
   81: w0 = 0x2
   82: exit
        ; insn 6: Call TcContext.Set
        ; insn 11: Call TcContext.Set
        ; insn 16: Call TcContext.Set
        ; insn 21: Call TcContext.Set
        ; insn 26: Call TcContext.Set
        ; insn 31: Call TcContext.Set
        ; insn 36: Call TcContext.Set
        ; insn 41: Call TcContext.Set
        ; insn 46: Call TcContext.Set
        ; insn 51: Call TcContext.Set
        ; insn 56: Call TcContext.Set
        ; insn 61: Call TcContext.Set
        ; insn 71: Call TcContext.Set
        ; insn 76: Call TcContext.Set

TcContext.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
