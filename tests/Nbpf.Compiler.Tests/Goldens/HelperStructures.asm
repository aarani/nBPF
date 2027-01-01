object Nbpf.Compiler.Fixtures.HelperStructures

HelperStructures.SetTunnel:  ; 41 slots, stack 48 bytes (0 spilled)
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
   11: r1 = r6
   12: r2 = r10
   13: r2 += -0x30
   14: r3 = 0x2c
   15: r4 = 0x2
   16: call 0x15
   17: r2 = r0
   18: r1 = 0x0
   19: call HelperStructures.Store
   20: r1 = r6
   21: r2 = r10
   22: r2 += -0x30
   23: r3 = 0x1c
   24: r4 = 0x2
   25: call 0x15
   26: r2 = r0
   27: r1 = 0x1
   28: call HelperStructures.Store
   29: *(u32 *)(r10 - 0x20) = 0x1
   30: r1 = r6
   31: r2 = r10
   32: r2 += -0x30
   33: r3 = 0x2c
   34: r4 = 0x1
   35: call 0x15
   36: r2 = r0
   37: r1 = 0x2
   38: call HelperStructures.Store
   39: w0 = 0x0
   40: exit
        ; insn 19: Call HelperStructures.Store
        ; insn 28: Call HelperStructures.Store
        ; insn 38: Call HelperStructures.Store

HelperStructures.GetTunnel:  ; 32 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: r1 = r6
    8: r2 = r10
    9: r2 += -0x30
   10: r3 = 0x2c
   11: r4 = 0x0
   12: call 0x14
   13: if r0 != 0x0 goto +0x3
   14: w2 = *(u32 *)(r10 - 0x14)
   15: r1 = 0x3
   16: call HelperStructures.Store
   17: r1 = r6
   18: r2 = r10
   19: r2 += -0x30
   20: r3 = 0x1c
   21: r4 = 0x0
   22: call 0x14
   23: if r0 != 0x0 goto +0x6
   24: w2 = *(u32 *)(r10 - 0x30)
   25: r1 = 0x4
   26: call HelperStructures.Store
   27: w2 = *(u32 *)(r10 - 0x2c)
   28: r1 = 0x5
   29: call HelperStructures.Store
   30: w0 = 0x0
   31: exit
        ; insn 16: Call HelperStructures.Store
        ; insn 26: Call HelperStructures.Store
        ; insn 29: Call HelperStructures.Store

HelperStructures.Route:  ; 52 slots, stack 88 bytes (0 spilled)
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
   10: *(u16 *)(r10 - 0x3e) = 0xe803
   11: *(u16 *)(r10 - 0x3c) = 0xb512
   12: *(u16 *)(r10 - 0x3a) = 0x64
   13: w2 = *(u32 *)(r1 + 0x24)
   14: *(u32 *)(r10 - 0x38) = w2
   15: *(u32 *)(r10 - 0x30) = 0x100000a
   16: *(u32 *)(r10 - 0x20) = 0x200000a
   17: r2 = r10
   18: r2 += -0x40
   19: r3 = 0x40
   20: r4 = 0x0
   21: call 0x45
   22: if r0 != 0x0 goto +0x1b
   23: w2 = *(u32 *)(r10 - 0x38)
   24: r1 = 0x6
   25: call HelperStructures.Store
   26: w2 = *(u32 *)(r10 - 0x20)
   27: r2 = be32 r2
   28: r1 = 0x7
   29: call HelperStructures.Store
   30: w2 = *(u8 *)(r10 - 0x7)
   31: r1 = 0x8
   32: call HelperStructures.Store
   33: w2 = *(u8 *)(r10 - 0x6)
   34: r1 = 0x9
   35: call HelperStructures.Store
   36: *(u64 *)(r10 - 0x58) = 0x0
   37: *(u64 *)(r10 - 0x50) = 0x0
   38: *(u32 *)(r10 - 0x48) = 0x0
   39: *(u32 *)(r10 - 0x58) = 0x2
   40: w1 = *(u32 *)(r10 - 0x20)
   41: *(u32 *)(r10 - 0x54) = w1
   42: w1 = *(u32 *)(r10 - 0x38)
   43: r2 = r10
   44: r2 += -0x58
   45: r3 = 0x14
   46: r4 = 0x0
   47: call 0x98
   48: w0 = w0
   49: exit
   50: w0 = 0x0
   51: exit
        ; insn 25: Call HelperStructures.Store
        ; insn 29: Call HelperStructures.Store
        ; insn 32: Call HelperStructures.Store
        ; insn 35: Call HelperStructures.Store

HelperStructures.Neighbour:  ; 11 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x18) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: w1 = *(u32 *)(r1 + 0x28)
    4: r2 = r10
    5: r2 += -0x18
    6: r3 = 0x0
    7: r4 = 0x0
    8: call 0x98
    9: w0 = w0
   10: exit

HelperStructures.RouteFrame:  ; 24 slots, stack 64 bytes (0 spilled)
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
   18: if r0 != 0x0 goto +0x3
   19: w2 = *(u32 *)(r10 - 0x38)
   20: r1 = 0xa
   21: call HelperStructures.Store
   22: w0 = 0x2
   23: exit
        ; insn 21: Call HelperStructures.Store

HelperStructures.Sockets:  ; 62 slots, stack 80 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x20) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: *(u64 *)(r10 - 0x10) = 0x0
    5: *(u32 *)(r10 - 0x8) = 0x0
    6: *(u32 *)(r10 - 0x28) = 0x100007f
    7: *(u32 *)(r10 - 0x24) = 0x100007f
    8: *(u16 *)(r10 - 0x20) = 0xe803
    9: *(u16 *)(r10 - 0x1e) = 0x5000
   10: r1 = r6
   11: r2 = r10
   12: r2 += -0x28
   13: r3 = 0xc
   14: r4 = -0x1
   15: r5 = 0x0
   16: call 0x54
   17: r7 = r0
   18: if r7 == 0x0 goto +0x5
   19: w2 = *(u32 *)(r7 + 0x2c)
   20: r1 = 0xb
   21: call HelperStructures.Store
   22: r1 = r7
   23: call 0x56
   24: r1 = r6
   25: r2 = r10
   26: r2 += -0x28
   27: r3 = 0xc
   28: r4 = -0x1
   29: r5 = 0x0
   30: call 0x63
   31: r7 = r0
   32: if r7 == 0x0 goto +0x5
   33: w2 = *(u32 *)(r7 + 0x48)
   34: r1 = 0xc
   35: call HelperStructures.Store
   36: r1 = r7
   37: call 0x56
   38: *(u64 *)(r10 - 0x50) = 0x0
   39: *(u64 *)(r10 - 0x48) = 0x0
   40: *(u64 *)(r10 - 0x40) = 0x0
   41: *(u64 *)(r10 - 0x38) = 0x0
   42: *(u32 *)(r10 - 0x30) = 0x0
   43: *(u32 *)(r10 - 0x44) = 0x1000000
   44: *(u32 *)(r10 - 0x34) = 0x1000000
   45: *(u16 *)(r10 - 0x2e) = 0x3500
   46: r1 = r6
   47: r2 = r10
   48: r2 += -0x50
   49: r3 = 0x24
   50: r4 = -0x1
   51: r5 = 0x0
   52: call 0x55
   53: r6 = r0
   54: if r6 == 0x0 goto +0x5
   55: w2 = *(u32 *)(r6 + 0x2c)
   56: r1 = 0xd
   57: call HelperStructures.Store
   58: r1 = r6
   59: call 0x56
   60: w0 = 0x0
   61: exit
        ; insn 21: Call HelperStructures.Store
        ; insn 35: Call HelperStructures.Store
        ; insn 57: Call HelperStructures.Store

HelperStructures.Ipsec:  ; 19 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x20) = 0x0
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r2 = 0x0
    5: r3 = r10
    6: r3 += -0x20
    7: r4 = 0x1c
    8: r5 = 0x0
    9: call 0x42
   10: if r0 != 0x0 goto +0x6
   11: w2 = *(u32 *)(r10 - 0x1c)
   12: r1 = 0xe
   13: call HelperStructures.Store
   14: w2 = *(u32 *)(r10 - 0x14)
   15: r1 = 0xf
   16: call HelperStructures.Store
   17: w0 = 0x0
   18: exit
        ; insn 13: Call HelperStructures.Store
        ; insn 16: Call HelperStructures.Store

HelperStructures.Namespaced:  ; 16 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 = 0x0
    2: r2 = 0x0
    3: r3 = r10
    4: r3 += -0x8
    5: r4 = 0x8
    6: call 0x78
    7: if r0 != 0x0 goto +0x6
    8: w2 = *(u32 *)(r10 - 0x8)
    9: r1 = 0x10
   10: call HelperStructures.Store
   11: w2 = *(u32 *)(r10 - 0x4)
   12: r1 = 0x11
   13: call HelperStructures.Store
   14: w0 = 0x0
   15: exit
        ; insn 10: Call HelperStructures.Store
        ; insn 13: Call HelperStructures.Store

HelperStructures.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
