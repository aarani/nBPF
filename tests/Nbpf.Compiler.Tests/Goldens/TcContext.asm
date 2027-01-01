object Nbpf.Compiler.Fixtures.TcContext

TcContext.ControlBlock:  ; 35 slots, stack 16 bytes (16 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x30)
    2: w8 = *(u32 *)(r6 + 0x34)
    3: w9 = *(u32 *)(r6 + 0x38)
    4: w0 = *(u32 *)(r6 + 0x3c)
    5: *(u64 *)(r10 - 0x8) = r0
    6: w0 = *(u32 *)(r6 + 0x40)
    7: *(u64 *)(r10 - 0x10) = r0
    8: r2 = r7
    9: r1 = 0x0
   10: call TcContext.Set
   11: r2 = r8
   12: r1 = 0x1
   13: call TcContext.Set
   14: r2 = r9
   15: r1 = 0x2
   16: call TcContext.Set
   17: r1 = 0x3
   18: r2 = *(u64 *)(r10 - 0x8)
   19: call TcContext.Set
   20: r1 = 0x4
   21: r2 = *(u64 *)(r10 - 0x10)
   22: call TcContext.Set
   23: r0 = *(u64 *)(r10 - 0x10)
   24: *(u32 *)(r6 + 0x30) = w0
   25: r0 = *(u64 *)(r10 - 0x8)
   26: *(u32 *)(r6 + 0x34) = w0
   27: w9 += 0x1
   28: *(u32 *)(r6 + 0x38) = w9
   29: *(u32 *)(r6 + 0x3c) = w8
   30: *(u32 *)(r6 + 0x40) = w7
   31: *(u32 *)(r6 + 0x8) = w7
   32: *(u32 *)(r6 + 0x20) = w8
   33: w0 = 0x0
   34: exit
        ; insn 10: Call TcContext.Set
        ; insn 13: Call TcContext.Set
        ; insn 16: Call TcContext.Set
        ; insn 19: Call TcContext.Set
        ; insn 22: Call TcContext.Set

TcContext.OfTheSocket:  ; 53 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0xa8)
    1: if r6 == 0x0 goto +0x31
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r1 = 0x8
    4: call TcContext.Set
    5: w2 = *(u32 *)(r6 + 0x48)
    6: r1 = 0x9
    7: call TcContext.Set
    8: w2 = *(u32 *)(r6 + 0x18)
    9: r1 = 0xa
   10: call TcContext.Set
   11: w2 = *(u32 *)(r6 + 0x34)
   12: r1 = 0xb
   13: call TcContext.Set
   14: w2 = *(u32 *)(r6 + 0x1c)
   15: r1 = 0xc
   16: call TcContext.Set
   17: w2 = *(u32 *)(r6 + 0x20)
   18: r1 = 0xd
   19: call TcContext.Set
   20: w2 = *(u32 *)(r6 + 0x24)
   21: r1 = 0xe
   22: call TcContext.Set
   23: w2 = *(u32 *)(r6 + 0x28)
   24: r1 = 0xf
   25: call TcContext.Set
   26: w2 = *(u32 *)(r6 + 0x38)
   27: r1 = 0x10
   28: call TcContext.Set
   29: w2 = *(u32 *)(r6 + 0x3c)
   30: r1 = 0x11
   31: call TcContext.Set
   32: w2 = *(u32 *)(r6 + 0x40)
   33: r1 = 0x12
   34: call TcContext.Set
   35: w2 = *(u32 *)(r6 + 0x44)
   36: r1 = 0x13
   37: call TcContext.Set
   38: r1 = r6
   39: call 0x5f
   40: r6 = r0
   41: if r6 == 0x0 goto +0x9
   42: w2 = *(u32 *)(r6 + 0x10)
   43: w2 += 0x1
   44: r1 = 0x14
   45: call TcContext.Set
   46: w2 = *(u32 *)(r6 + 0x28)
   47: r1 = 0x15
   48: call TcContext.Set
   49: w0 = 0x0
   50: exit
   51: w0 = 0x2
   52: exit
        ; insn 4: Call TcContext.Set
        ; insn 7: Call TcContext.Set
        ; insn 10: Call TcContext.Set
        ; insn 13: Call TcContext.Set
        ; insn 16: Call TcContext.Set
        ; insn 19: Call TcContext.Set
        ; insn 22: Call TcContext.Set
        ; insn 25: Call TcContext.Set
        ; insn 28: Call TcContext.Set
        ; insn 31: Call TcContext.Set
        ; insn 34: Call TcContext.Set
        ; insn 37: Call TcContext.Set
        ; insn 45: Call TcContext.Set
        ; insn 48: Call TcContext.Set

TcContext.Set:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
