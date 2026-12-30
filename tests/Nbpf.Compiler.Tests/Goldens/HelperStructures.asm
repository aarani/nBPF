object Nbpf.Compiler.Fixtures.HelperStructures

HelperStructures.SetTunnel:  ; 47 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u32 *)(r10 - 0x30) = 0x2a
    8: *(u32 *)(r10 - 0x2c) = 0xa000002
    9: *(u32 *)(r10 - 0x14) = 0xa000001
   10: *(u8 *)(r10 - 0x1b) = 0x40
   11: r1 = 0x2
   12: r4 = r1
   13: r1 = r6
   14: r2 = r10
   15: r2 += -0x30
   16: r3 = 0x2c
   17: call 0x15
   18: r1 = r0
   19: r2 = r1
   20: r1 = 0x0
   21: call HelperStructures.Store
   22: r1 = 0x2
   23: r4 = r1
   24: r1 = r6
   25: r2 = r10
   26: r2 += -0x30
   27: r3 = 0x1c
   28: call 0x15
   29: r1 = r0
   30: r2 = r1
   31: r1 = 0x1
   32: call HelperStructures.Store
   33: *(u32 *)(r10 - 0x20) = 0x1
   34: r1 = 0x1
   35: r4 = r1
   36: r1 = r6
   37: r2 = r10
   38: r2 += -0x30
   39: r3 = 0x2c
   40: call 0x15
   41: r1 = r0
   42: r2 = r1
   43: r1 = 0x2
   44: call HelperStructures.Store
   45: w0 = 0x0
   46: exit
        ; insn 21: Call HelperStructures.Store
        ; insn 32: Call HelperStructures.Store
        ; insn 44: Call HelperStructures.Store

HelperStructures.GetTunnel:  ; 42 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: r1 = 0x0
    8: r4 = r1
    9: r1 = r6
   10: r2 = r10
   11: r2 += -0x30
   12: r3 = 0x2c
   13: call 0x14
   14: r1 = r0
   15: if r1 != 0x0 goto +0x5
   16: w1 = *(u32 *)(r10 - 0x14)
   17: w1 = w1
   18: r2 = r1
   19: r1 = 0x3
   20: call HelperStructures.Store
   21: r1 = 0x0
   22: r4 = r1
   23: r1 = r6
   24: r2 = r10
   25: r2 += -0x30
   26: r3 = 0x1c
   27: call 0x14
   28: r1 = r0
   29: if r1 != 0x0 goto +0xa
   30: w1 = *(u32 *)(r10 - 0x30)
   31: w1 = w1
   32: r2 = r1
   33: r1 = 0x4
   34: call HelperStructures.Store
   35: w1 = *(u32 *)(r10 - 0x2c)
   36: w1 = w1
   37: r2 = r1
   38: r1 = 0x5
   39: call HelperStructures.Store
   40: w0 = 0x0
   41: exit
        ; insn 20: Call HelperStructures.Store
        ; insn 34: Call HelperStructures.Store
        ; insn 39: Call HelperStructures.Store

HelperStructures.Route:  ; 81 slots, stack 88 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: *(u8 *)(r10 - 0x40) = 0x2
    9: *(u8 *)(r10 - 0x3f) = 0x11
   10: w2 = 0x3e8
   11: w2 = w2
   12: r2 = be16 r2
   13: *(u16 *)(r10 - 0x3e) = w2
   14: w2 = 0x12b5
   15: w2 = w2
   16: r2 = be16 r2
   17: *(u16 *)(r10 - 0x3c) = w2
   18: *(u16 *)(r10 - 0x3a) = 0x64
   19: w2 = *(u32 *)(r1 + 0x24)
   20: *(u32 *)(r10 - 0x38) = w2
   21: w2 = 0xa000001
   22: w2 = w2
   23: r2 = be32 r2
   24: *(u32 *)(r10 - 0x30) = w2
   25: w2 = 0xa000002
   26: w2 = w2
   27: r2 = be32 r2
   28: *(u32 *)(r10 - 0x20) = w2
   29: r2 = r10
   30: r2 += -0x40
   31: r3 = 0x40
   32: r4 = 0x0
   33: call 0x45
   34: r1 = r0
   35: if r1 != 0x0 goto +0x2b
   36: w1 = *(u32 *)(r10 - 0x38)
   37: w1 = w1
   38: r2 = r1
   39: r1 = 0x6
   40: call HelperStructures.Store
   41: w1 = *(u32 *)(r10 - 0x20)
   42: w1 = w1
   43: r1 = be32 r1
   44: w1 = w1
   45: r2 = r1
   46: r1 = 0x7
   47: call HelperStructures.Store
   48: w1 = *(u8 *)(r10 - 0x7)
   49: w1 = w1
   50: r2 = r1
   51: r1 = 0x8
   52: call HelperStructures.Store
   53: w1 = *(u8 *)(r10 - 0x6)
   54: w1 = w1
   55: r2 = r1
   56: r1 = 0x9
   57: call HelperStructures.Store
   58: *(u64 *)(r10 - 0x58) = 0x0
   59: *(u64 *)(r10 - 0x50) = 0x0
   60: *(u32 *)(r10 - 0x48) = 0x0
   61: *(u32 *)(r10 - 0x58) = 0x2
   62: w1 = *(u32 *)(r10 - 0x20)
   63: w1 = w1
   64: r1 = be32 r1
   65: w1 = w1
   66: r1 = be32 r1
   67: *(u32 *)(r10 - 0x54) = w1
   68: w1 = *(u32 *)(r10 - 0x38)
   69: r2 = 0x0
   70: r4 = r2
   71: r2 = r10
   72: r2 += -0x58
   73: r3 = 0x14
   74: call 0x98
   75: r1 = r0
   76: w1 = w1
   77: w0 = w1
   78: exit
   79: w0 = 0x0
   80: exit
        ; insn 40: Call HelperStructures.Store
        ; insn 47: Call HelperStructures.Store
        ; insn 52: Call HelperStructures.Store
        ; insn 57: Call HelperStructures.Store

HelperStructures.Neighbour:  ; 14 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: w1 = *(u32 *)(r1 + 0x28)
    4: r2 = 0x0
    5: r4 = r2
    6: r2 = r10
    7: r2 += -0x18
    8: r3 = 0x0
    9: call 0x98
   10: r1 = r0
   11: w1 = w1
   12: w0 = w1
   13: exit

HelperStructures.RouteFrame:  ; 27 slots, stack 64 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: *(u8 *)(r10 - 0x40) = 0xa
    9: w2 = *(u32 *)(r1 + 0xc)
   10: *(u32 *)(r10 - 0x38) = w2
   11: *(u32 *)(r10 - 0x24) = 0x1
   12: *(u32 *)(r10 - 0x14) = 0x2
   13: r2 = r10
   14: r2 += -0x40
   15: r3 = 0x40
   16: r4 = 0x0
   17: call 0x45
   18: r1 = r0
   19: if r1 != 0x0 goto +0x5
   20: w1 = *(u32 *)(r10 - 0x38)
   21: w1 = w1
   22: r2 = r1
   23: r1 = 0xa
   24: call HelperStructures.Store
   25: w0 = 0x2
   26: exit
        ; insn 24: Call HelperStructures.Store

HelperStructures.Sockets:  ; 95 slots, stack 80 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: *(u64 *)(r10 - 0x10) = 0x0
    5: *(u32 *)(r10 - 0x8) = 0x0
    6: w1 = 0x7f000001
    7: w1 = w1
    8: r1 = be32 r1
    9: *(u32 *)(r10 - 0x28) = w1
   10: w1 = 0x7f000001
   11: w1 = w1
   12: r1 = be32 r1
   13: *(u32 *)(r10 - 0x24) = w1
   14: w1 = 0x3e8
   15: w1 = w1
   16: r1 = be16 r1
   17: *(u16 *)(r10 - 0x20) = w1
   18: w1 = 0x50
   19: w1 = w1
   20: r1 = be16 r1
   21: *(u16 *)(r10 - 0x1e) = w1
   22: r1 = -0x1
   23: r2 = 0x0
   24: r4 = r1
   25: r1 = r6
   26: r5 = r2
   27: r2 = r10
   28: r2 += -0x28
   29: r3 = 0xc
   30: call 0x54
   31: r7 = r0
   32: if r7 == 0x0 goto +0x7
   33: w1 = *(u32 *)(r7 + 0x2c)
   34: w1 = w1
   35: r2 = r1
   36: r1 = 0xb
   37: call HelperStructures.Store
   38: r1 = r7
   39: call 0x56
   40: r1 = -0x1
   41: r2 = 0x0
   42: r4 = r1
   43: r1 = r6
   44: r5 = r2
   45: r2 = r10
   46: r2 += -0x28
   47: r3 = 0xc
   48: call 0x63
   49: r7 = r0
   50: if r7 == 0x0 goto +0x7
   51: w1 = *(u32 *)(r7 + 0x48)
   52: w1 = w1
   53: r2 = r1
   54: r1 = 0xc
   55: call HelperStructures.Store
   56: r1 = r7
   57: call 0x56
   58: *(u64 *)(r10 - 0x50) = 0x0
   59: *(u64 *)(r10 - 0x48) = 0x0
   60: *(u64 *)(r10 - 0x40) = 0x0
   61: *(u64 *)(r10 - 0x38) = 0x0
   62: *(u32 *)(r10 - 0x30) = 0x0
   63: w1 = 0x1
   64: w1 = w1
   65: r1 = be32 r1
   66: *(u32 *)(r10 - 0x44) = w1
   67: w1 = 0x1
   68: w1 = w1
   69: r1 = be32 r1
   70: *(u32 *)(r10 - 0x34) = w1
   71: w1 = 0x35
   72: w1 = w1
   73: r1 = be16 r1
   74: *(u16 *)(r10 - 0x2e) = w1
   75: r1 = -0x1
   76: r2 = 0x0
   77: r4 = r1
   78: r1 = r6
   79: r5 = r2
   80: r2 = r10
   81: r2 += -0x50
   82: r3 = 0x24
   83: call 0x55
   84: r6 = r0
   85: if r6 == 0x0 goto +0x7
   86: w1 = *(u32 *)(r6 + 0x2c)
   87: w1 = w1
   88: r2 = r1
   89: r1 = 0xd
   90: call HelperStructures.Store
   91: r1 = r6
   92: call 0x56
   93: w0 = 0x0
   94: exit
        ; insn 37: Call HelperStructures.Store
        ; insn 55: Call HelperStructures.Store
        ; insn 90: Call HelperStructures.Store

HelperStructures.Ipsec:  ; 25 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x20) = 0x0
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r2 = 0x0
    5: r5 = r2
    6: r2 = 0x0
    7: r3 = r10
    8: r3 += -0x20
    9: r4 = 0x1c
   10: call 0x42
   11: r1 = r0
   12: if r1 != 0x0 goto +0xa
   13: w1 = *(u32 *)(r10 - 0x1c)
   14: w1 = w1
   15: r2 = r1
   16: r1 = 0xe
   17: call HelperStructures.Store
   18: w1 = *(u32 *)(r10 - 0x14)
   19: w1 = w1
   20: r2 = r1
   21: r1 = 0xf
   22: call HelperStructures.Store
   23: w0 = 0x0
   24: exit
        ; insn 17: Call HelperStructures.Store
        ; insn 22: Call HelperStructures.Store

HelperStructures.Namespaced:  ; 21 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 = 0x0
    2: r2 = 0x0
    3: r3 = r10
    4: r3 += -0x8
    5: r4 = 0x8
    6: call 0x78
    7: r1 = r0
    8: if r1 != 0x0 goto +0xa
    9: w1 = *(u32 *)(r10 - 0x8)
   10: w1 = w1
   11: r2 = r1
   12: r1 = 0x10
   13: call HelperStructures.Store
   14: w1 = *(u32 *)(r10 - 0x4)
   15: w1 = w1
   16: r2 = r1
   17: r1 = 0x11
   18: call HelperStructures.Store
   19: w0 = 0x0
   20: exit
        ; insn 13: Call HelperStructures.Store
        ; insn 18: Call HelperStructures.Store

HelperStructures.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
