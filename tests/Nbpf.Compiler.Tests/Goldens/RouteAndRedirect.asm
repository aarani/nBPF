object Nbpf.Compiler.Fixtures.RouteAndRedirect

RouteAndRedirect.Lookup:  ; 68 slots, stack 72 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x4c)
   10: w2 = *(u32 *)(r6 + 0x50)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: *(u32 *)(r10 - 0x48) = 0x0
   18: r1 = map[request] ll
   20: r2 = r10
   21: r2 += -0x48
   22: call 0x1
   23: r7 = r0
   24: *(u32 *)(r10 - 0x48) = 0x0
   25: r1 = map[report] ll
   27: r2 = r10
   28: r2 += -0x48
   29: call 0x1
   30: r8 = r0
   31: if r7 == 0x0 goto +0x22
   32: if r8 == 0x0 goto +0x21
   33: w1 = *(u32 *)(r7 + 0x0)
   34: if w1 != 0x0 goto +0x2
   35: w1 = *(u32 *)(r6 + 0x24)
   36: goto +0x1
   37: w1 = *(u32 *)(r7 + 0x0)
   38: *(u32 *)(r10 - 0x38) = w1
   39: w1 = *(u32 *)(r7 + 0x4)
   40: w1 &= 0x8
   41: if w1 == 0x0 goto +0x2
   42: w1 = *(u32 *)(r7 + 0x8)
   43: *(u32 *)(r10 - 0x10) = w1
   44: w1 = *(u32 *)(r7 + 0x4)
   45: w1 &= 0x20
   46: if w1 == 0x0 goto +0x2
   47: w1 = *(u32 *)(r7 + 0xc)
   48: *(u32 *)(r10 - 0xc) = w1
   49: w1 = *(u32 *)(r7 + 0x10)
   50: if w1 == 0x0 goto +0x1
   51: *(u16 *)(r10 - 0x3a) = 0x0
   52: w4 = *(u32 *)(r7 + 0x4)
   53: r1 = r6
   54: r2 = r10
   55: r2 += -0x40
   56: r3 = 0x40
   57: call 0x45
   58: *(u64 *)(r8 + 0x0) = r0
   59: r2 = r8
   60: r1 = r10
   61: r1 += -0x40
   62: call RouteAndRedirect.Record
   63: r1 = *(u64 *)(r8 + 0x10)
   64: r1 += 0x1
   65: *(u64 *)(r8 + 0x10) = r1
   66: w0 = 0x2
   67: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd request
        ; insn 25: MapFd report
        ; insn 62: Call RouteAndRedirect.Record

RouteAndRedirect.LookupXdp:  ; 68 slots, stack 72 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x0)
   10: w2 = *(u32 *)(r6 + 0x4)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x2
   16: exit
   17: *(u32 *)(r10 - 0x48) = 0x0
   18: r1 = map[request] ll
   20: r2 = r10
   21: r2 += -0x48
   22: call 0x1
   23: r7 = r0
   24: *(u32 *)(r10 - 0x48) = 0x0
   25: r1 = map[report] ll
   27: r2 = r10
   28: r2 += -0x48
   29: call 0x1
   30: r8 = r0
   31: if r7 == 0x0 goto +0x22
   32: if r8 == 0x0 goto +0x21
   33: w1 = *(u32 *)(r7 + 0x0)
   34: if w1 != 0x0 goto +0x2
   35: w1 = *(u32 *)(r6 + 0xc)
   36: goto +0x1
   37: w1 = *(u32 *)(r7 + 0x0)
   38: *(u32 *)(r10 - 0x38) = w1
   39: w1 = *(u32 *)(r7 + 0x4)
   40: w1 &= 0x8
   41: if w1 == 0x0 goto +0x2
   42: w1 = *(u32 *)(r7 + 0x8)
   43: *(u32 *)(r10 - 0x10) = w1
   44: w1 = *(u32 *)(r7 + 0x4)
   45: w1 &= 0x20
   46: if w1 == 0x0 goto +0x2
   47: w1 = *(u32 *)(r7 + 0xc)
   48: *(u32 *)(r10 - 0xc) = w1
   49: w1 = *(u32 *)(r7 + 0x10)
   50: if w1 == 0x0 goto +0x1
   51: *(u16 *)(r10 - 0x3a) = 0x0
   52: w4 = *(u32 *)(r7 + 0x4)
   53: r1 = r6
   54: r2 = r10
   55: r2 += -0x40
   56: r3 = 0x40
   57: call 0x45
   58: *(u64 *)(r8 + 0x0) = r0
   59: r2 = r8
   60: r1 = r10
   61: r1 += -0x40
   62: call RouteAndRedirect.Record
   63: r1 = *(u64 *)(r8 + 0x10)
   64: r1 += 0x1
   65: *(u64 *)(r8 + 0x10) = r1
   66: w0 = 0x1
   67: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd request
        ; insn 25: MapFd report
        ; insn 62: Call RouteAndRedirect.Record

RouteAndRedirect.Neighbour:  ; 58 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w3 = *(u32 *)(r1 + 0x4c)
    9: w2 = *(u32 *)(r1 + 0x50)
   10: r1 = r3
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: *(u32 *)(r10 - 0x48) = 0x0
   18: r1 = map[request] ll
   20: r2 = r10
   21: r2 += -0x48
   22: call 0x1
   23: r6 = r0
   24: *(u32 *)(r10 - 0x48) = 0x0
   25: r1 = map[report] ll
   27: r2 = r10
   28: r2 += -0x48
   29: call 0x1
   30: r7 = r0
   31: if r6 == 0x0 goto +0x18
   32: if r7 == 0x0 goto +0x17
   33: w1 = *(u32 *)(r6 + 0x18)
   34: if w1 != 0x0 goto +0x8
   35: w1 = *(u32 *)(r6 + 0x14)
   36: r2 = r6
   37: r2 += 0x1c
   38: w4 = *(u32 *)(r6 + 0x30)
   39: r3 = 0x0
   40: call 0x98
   41: r8 = r0
   42: goto +0x7
   43: w1 = *(u32 *)(r6 + 0x14)
   44: r2 = r6
   45: r2 += 0x1c
   46: w4 = *(u32 *)(r6 + 0x30)
   47: r3 = 0x14
   48: call 0x98
   49: r8 = r0
   50: *(u64 *)(r7 + 0x8) = r8
   51: r1 = *(u64 *)(r7 + 0x10)
   52: r1 += 0x1
   53: *(u64 *)(r7 + 0x10) = r1
   54: w0 = w8
   55: exit
   56: w0 = 0x2
   57: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd request
        ; insn 25: MapFd report

RouteAndRedirect.Forward:  ; 76 slots, stack 96 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x4c)
   10: w2 = *(u32 *)(r6 + 0x50)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: *(u32 *)(r10 - 0x60) = 0x0
   18: r1 = map[report] ll
   20: r2 = r10
   21: r2 += -0x60
   22: call 0x1
   23: r7 = r0
   24: if r7 == 0x0 goto +0x31
   25: w1 = *(u32 *)(r6 + 0x24)
   26: *(u32 *)(r10 - 0x38) = w1
   27: r1 = r6
   28: r2 = r10
   29: r2 += -0x40
   30: r3 = 0x40
   31: r4 = 0x0
   32: call 0x45
   33: r6 = r0
   34: r1 = r6
   35: r1 <<= 0x20
   36: r1 s>>= 0x20
   37: *(u64 *)(r7 + 0x0) = r1
   38: r2 = r7
   39: r1 = r10
   40: r1 += -0x40
   41: call RouteAndRedirect.Record
   42: r1 = *(u64 *)(r7 + 0x10)
   43: r1 += 0x1
   44: *(u64 *)(r7 + 0x10) = r1
   45: if w6 == 0x0 goto +0x1
   46: if w6 != 0x7 goto +0x1b
   47: *(u64 *)(r10 - 0x58) = 0x0
   48: *(u64 *)(r10 - 0x50) = 0x0
   49: *(u32 *)(r10 - 0x48) = 0x0
   50: w1 = *(u8 *)(r10 - 0x40)
   51: *(u32 *)(r10 - 0x58) = w1
   52: w1 = *(u8 *)(r10 - 0x40)
   53: if w1 != 0x2 goto +0x3
   54: w1 = *(u32 *)(r10 - 0x20)
   55: *(u32 *)(r10 - 0x54) = w1
   56: goto +0x8
   57: w1 = *(u32 *)(r10 - 0x20)
   58: *(u32 *)(r10 - 0x54) = w1
   59: w1 = *(u32 *)(r10 - 0x1c)
   60: *(u32 *)(r10 - 0x50) = w1
   61: w1 = *(u32 *)(r10 - 0x18)
   62: *(u32 *)(r10 - 0x4c) = w1
   63: w1 = *(u32 *)(r10 - 0x14)
   64: *(u32 *)(r10 - 0x48) = w1
   65: w1 = *(u32 *)(r10 - 0x38)
   66: r2 = r10
   67: r2 += -0x58
   68: r3 = 0x14
   69: r4 = 0x0
   70: call 0x98
   71: *(u64 *)(r7 + 0x8) = r0
   72: w0 = w0
   73: exit
   74: w0 = 0x2
   75: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd report
        ; insn 41: Call RouteAndRedirect.Record

RouteAndRedirect.Peer:  ; 44 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w3 = *(u32 *)(r1 + 0x4c)
    9: w2 = *(u32 *)(r1 + 0x50)
   10: r1 = r3
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: *(u32 *)(r10 - 0x48) = 0x0
   18: r1 = map[request] ll
   20: r2 = r10
   21: r2 += -0x48
   22: call 0x1
   23: r6 = r0
   24: *(u32 *)(r10 - 0x48) = 0x0
   25: r1 = map[report] ll
   27: r2 = r10
   28: r2 += -0x48
   29: call 0x1
   30: r7 = r0
   31: if r6 == 0x0 goto +0xa
   32: if r7 == 0x0 goto +0x9
   33: w1 = *(u32 *)(r6 + 0x14)
   34: w2 = *(u32 *)(r6 + 0x30)
   35: call 0x9b
   36: *(u64 *)(r7 + 0x8) = r0
   37: r1 = *(u64 *)(r7 + 0x10)
   38: r1 += 0x1
   39: *(u64 *)(r7 + 0x10) = r1
   40: w0 = w0
   41: exit
   42: w0 = 0x2
   43: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd request
        ; insn 25: MapFd report

RouteAndRedirect.Out:  ; 31 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w3 = *(u32 *)(r1 + 0x4c)
    9: w2 = *(u32 *)(r1 + 0x50)
   10: r1 = r3
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x0
   16: exit
   17: *(u32 *)(r10 - 0x48) = 0x0
   18: r1 = map[request] ll
   20: r2 = r10
   21: r2 += -0x48
   22: call 0x1
   23: if r0 == 0x0 goto +0x5
   24: w1 = *(u32 *)(r0 + 0x14)
   25: r2 = 0x0
   26: call 0x17
   27: w0 = w0
   28: exit
   29: w0 = 0x2
   30: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 18: MapFd request

RouteAndRedirect.Leaving:  ; 27 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w3 = *(u32 *)(r1 + 0x4c)
    9: w2 = *(u32 *)(r1 + 0x50)
   10: r1 = r3
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: if w0 == 0x0 goto +0xa
   15: *(u32 *)(r10 - 0x48) = 0x0
   16: r1 = map[left] ll
   18: r2 = r10
   19: r2 += -0x48
   20: call 0x1
   21: if r0 == 0x0 goto +0x3
   22: r1 = *(u64 *)(r0 + 0x0)
   23: r1 += 0x1
   24: *(u64 *)(r0 + 0x0) = r1
   25: w0 = 0x0
   26: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 16: MapFd left

RouteAndRedirect.Read:  ; 103 slots, stack 0 bytes (0 spilled)
    0: r4 = r1
    1: r4 += 0xe
    2: if r4 > r2 goto +0x62
    3: w4 = *(u16 *)(r1 + 0xc)
    4: if w4 != 0x8 goto +0x1f
    5: r4 = r1
    6: r4 += 0x22
    7: if r4 > r2 goto +0x5d
    8: w4 = *(u8 *)(r1 + 0xe)
    9: w4 &= 0xf
   10: if w4 != 0x5 goto +0x5a
   11: w4 = *(u8 *)(r1 + 0x17)
   12: if w4 != 0x11 goto +0x58
   13: r4 = r1
   14: r4 += 0x2a
   15: if r4 > r2 goto +0x55
   16: w4 = *(u16 *)(r1 + 0x24)
   17: if w4 != 0x8d13 goto +0x53
   18: *(u8 *)(r3 + 0x0) = 0x2
   19: w4 = *(u8 *)(r1 + 0xf)
   20: *(u8 *)(r3 + 0xc) = w4
   21: w4 = *(u8 *)(r1 + 0x17)
   22: *(u8 *)(r3 + 0x1) = w4
   23: w4 = *(u16 *)(r1 + 0x22)
   24: *(u16 *)(r3 + 0x2) = w4
   25: w4 = *(u16 *)(r1 + 0x24)
   26: *(u16 *)(r3 + 0x4) = w4
   27: w4 = *(u16 *)(r1 + 0x10)
   28: r4 = be16 r4
   29: *(u16 *)(r3 + 0x6) = w4
   30: w4 = *(u32 *)(r1 + 0x1a)
   31: *(u32 *)(r3 + 0x10) = w4
   32: w4 = *(u32 *)(r1 + 0x1e)
   33: *(u32 *)(r3 + 0x20) = w4
   34: w0 = 0x1
   35: exit
   36: w4 = *(u16 *)(r1 + 0xc)
   37: if w4 != 0xdd86 goto +0x3f
   38: r4 = r1
   39: r4 += 0x36
   40: if r4 > r2 goto +0x3c
   41: w4 = *(u8 *)(r1 + 0x14)
   42: if w4 != 0x11 goto +0x3a
   43: r4 = r1
   44: r4 += 0x3e
   45: if r4 > r2 goto +0x37
   46: w4 = *(u16 *)(r1 + 0x38)
   47: if w4 != 0x8d13 goto +0x35
   48: r4 = r1
   49: r4 += 0x1a
   50: if r4 > r2 goto +0x32
   51: r4 = r1
   52: r4 += 0x1e
   53: if r4 > r2 goto +0x2f
   54: r4 = r1
   55: r4 += 0x22
   56: if r4 > r2 goto +0x2c
   57: r4 = r1
   58: r4 += 0x26
   59: if r4 > r2 goto +0x29
   60: r4 = r1
   61: r4 += 0x2a
   62: if r4 > r2 goto +0x26
   63: r4 = r1
   64: r4 += 0x2e
   65: if r4 > r2 goto +0x23
   66: r4 = r1
   67: r4 += 0x32
   68: if r4 > r2 goto +0x20
   69: r4 = r1
   70: r4 += 0x36
   71: if r4 > r2 goto +0x1d
   72: *(u8 *)(r3 + 0x0) = 0xa
   73: w2 = *(u8 *)(r1 + 0x14)
   74: *(u8 *)(r3 + 0x1) = w2
   75: w2 = *(u16 *)(r1 + 0x36)
   76: *(u16 *)(r3 + 0x2) = w2
   77: w2 = *(u16 *)(r1 + 0x38)
   78: *(u16 *)(r3 + 0x4) = w2
   79: w2 = *(u16 *)(r1 + 0x12)
   80: r2 = be16 r2
   81: w2 += 0x28
   82: *(u16 *)(r3 + 0x6) = w2
   83: w2 = *(u32 *)(r1 + 0x16)
   84: *(u32 *)(r3 + 0x10) = w2
   85: w2 = *(u32 *)(r1 + 0x1a)
   86: *(u32 *)(r3 + 0x14) = w2
   87: w2 = *(u32 *)(r1 + 0x1e)
   88: *(u32 *)(r3 + 0x18) = w2
   89: w2 = *(u32 *)(r1 + 0x22)
   90: *(u32 *)(r3 + 0x1c) = w2
   91: w2 = *(u32 *)(r1 + 0x26)
   92: *(u32 *)(r3 + 0x20) = w2
   93: w2 = *(u32 *)(r1 + 0x2a)
   94: *(u32 *)(r3 + 0x24) = w2
   95: w2 = *(u32 *)(r1 + 0x2e)
   96: *(u32 *)(r3 + 0x28) = w2
   97: w1 = *(u32 *)(r1 + 0x32)
   98: *(u32 *)(r3 + 0x2c) = w1
   99: w0 = 0x1
  100: exit
  101: w0 = 0x0
  102: exit

RouteAndRedirect.Record:  ; 56 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u8 *)(r1 + 0x0)
    1: *(u32 *)(r2 + 0x18) = w3
    2: w3 = *(u32 *)(r1 + 0x8)
    3: *(u32 *)(r2 + 0x1c) = w3
    4: w3 = *(u16 *)(r1 + 0x6)
    5: *(u32 *)(r2 + 0x20) = w3
    6: w3 = *(u32 *)(r1 + 0xc)
    7: *(u32 *)(r2 + 0x24) = w3
    8: w3 = *(u32 *)(r1 + 0x10)
    9: *(u32 *)(r2 + 0x28) = w3
   10: w3 = *(u32 *)(r1 + 0x14)
   11: *(u32 *)(r2 + 0x2c) = w3
   12: w3 = *(u32 *)(r1 + 0x18)
   13: *(u32 *)(r2 + 0x30) = w3
   14: w3 = *(u32 *)(r1 + 0x1c)
   15: *(u32 *)(r2 + 0x34) = w3
   16: w3 = *(u32 *)(r1 + 0x20)
   17: *(u32 *)(r2 + 0x38) = w3
   18: w3 = *(u32 *)(r1 + 0x24)
   19: *(u32 *)(r2 + 0x3c) = w3
   20: w3 = *(u32 *)(r1 + 0x28)
   21: *(u32 *)(r2 + 0x40) = w3
   22: w3 = *(u32 *)(r1 + 0x2c)
   23: *(u32 *)(r2 + 0x44) = w3
   24: w3 = *(u8 *)(r1 + 0x34)
   25: *(u8 *)(r2 + 0x48) = w3
   26: w3 = *(u8 *)(r1 + 0x35)
   27: *(u8 *)(r2 + 0x49) = w3
   28: w3 = *(u8 *)(r1 + 0x36)
   29: *(u8 *)(r2 + 0x4a) = w3
   30: w3 = *(u8 *)(r1 + 0x37)
   31: *(u8 *)(r2 + 0x4b) = w3
   32: w3 = *(u8 *)(r1 + 0x38)
   33: *(u8 *)(r2 + 0x4c) = w3
   34: w3 = *(u8 *)(r1 + 0x39)
   35: *(u8 *)(r2 + 0x4d) = w3
   36: w3 = *(u8 *)(r1 + 0x3a)
   37: *(u8 *)(r2 + 0x4e) = w3
   38: w3 = *(u8 *)(r1 + 0x3b)
   39: *(u8 *)(r2 + 0x4f) = w3
   40: w3 = *(u8 *)(r1 + 0x3c)
   41: *(u8 *)(r2 + 0x50) = w3
   42: w3 = *(u8 *)(r1 + 0x3d)
   43: *(u8 *)(r2 + 0x51) = w3
   44: w3 = *(u8 *)(r1 + 0x3e)
   45: *(u8 *)(r2 + 0x52) = w3
   46: w3 = *(u8 *)(r1 + 0x3f)
   47: *(u8 *)(r2 + 0x53) = w3
   48: w3 = *(u16 *)(r1 + 0x30)
   49: r3 = be16 r3
   50: *(u16 *)(r2 + 0x54) = w3
   51: w1 = *(u16 *)(r1 + 0x32)
   52: r1 = be16 r1
   53: *(u16 *)(r2 + 0x56) = w1
   54: r0 = 0x0
   55: exit
