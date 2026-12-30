object Nbpf.Compiler.Fixtures.RedirectMaps

RedirectMaps.ToPort:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2
    1: r3 = r1
    2: r1 = map[ports] ll
    4: r2 = 0x1
    5: call 0x33
    6: r1 = r0
    7: w0 = w1
    8: exit
        ; insn 2: MapFd ports

RedirectMaps.ToRoute:  ; 24 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x3e8
    1: r1 = map[routes] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x7
    8: w1 = *(u32 *)(r1 + 0x4)
    9: w1 = w1
   10: r1 <<= 0x20
   11: r1 s>>= 0x20
   12: r2 = r1
   13: r1 = 0x0
   14: call RedirectMaps.Store
   15: r1 = 0x0
   16: r3 = r1
   17: r1 = map[routes] ll
   19: r2 = 0x3e8
   20: call 0x33
   21: r1 = r0
   22: w0 = w1
   23: exit
        ; insn 1: MapFd routes
        ; insn 14: Call RedirectMaps.Store
        ; insn 17: MapFd routes

RedirectMaps.ToCpu:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x0
    1: r3 = r1
    2: r1 = map[cpus] ll
    4: r2 = 0x0
    5: call 0x33
    6: r1 = r0
    7: w0 = w1
    8: exit
        ; insn 2: MapFd cpus

RedirectMaps.ToSocket:  ; 25 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[sockets] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0xf
    8: w1 = *(u32 *)(r1 + 0x0)
    9: w1 += 0x1
   10: w1 = w1
   11: r2 = r1
   12: r1 = 0x1
   13: call RedirectMaps.Store
   14: r1 = 0x0
   15: r3 = r1
   16: r1 = map[sockets] ll
   18: r2 = 0x0
   19: call 0x33
   20: r1 = r0
   21: w0 = w1
   22: exit
   23: w0 = 0x2
   24: exit
        ; insn 1: MapFd sockets
        ; insn 13: Call RedirectMaps.Store
        ; insn 16: MapFd sockets

RedirectMaps.OnTheWayOut:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2
    1: call RedirectMaps.Add
    2: w0 = 0x2
    3: exit
        ; insn 1: Call RedirectMaps.Add

RedirectMaps.OnTheCpu:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x3
    1: call RedirectMaps.Add
    2: w0 = 0x1
    3: exit
        ; insn 1: Call RedirectMaps.Add

RedirectMaps.Emit:  ; 34 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x6e627066
    2: r2 = global[sequence] ll
    4: w2 = *(u32 *)(r2 + 0x0)
    5: r3 = r2
    6: w3 += 0x1
    7: r4 = global[sequence] ll
    9: *(u32 *)(r4 + 0x0) = w3
   10: *(u32 *)(r10 - 0x4) = w2
   11: r2 = 0xffffffff ll
   13: r3 = r2
   14: r2 = map[events] ll
   16: r4 = r10
   17: r4 += -0x8
   18: r5 = 0x8
   19: call 0x19
   20: r1 = 0x0
   21: r4 = r1
   22: r1 = map[ring] ll
   24: r2 = r10
   25: r2 += -0x8
   26: r3 = 0x8
   27: call 0x82
   28: r1 = r0
   29: if r1 == 0x0 goto +0x2
   30: r1 = 0x4
   31: call RedirectMaps.Add
   32: w0 = 0x2
   33: exit
        ; insn 2: GlobalData sequence
        ; insn 7: GlobalData sequence
        ; insn 14: MapFd events
        ; insn 22: MapFd ring
        ; insn 31: Call RedirectMaps.Add

RedirectMaps.Inner:  ; 69 slots, stack 32 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x20) = 0x0
    1: r1 = map[arrays] ll
    3: r2 = r10
    4: r2 += -0x20
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x3b
    8: *(u32 *)(r10 - 0x20) = 0x1
    9: r2 = r10
   10: r2 += -0x20
   11: call 0x1
   12: r1 = r0
   13: if r1 == 0x0 goto +0x4
   14: r2 = *(u64 *)(r1 + 0x0)
   15: r3 = 0x1
   16: r2 += r3
   17: *(u64 *)(r1 + 0x0) = r2
   18: *(u32 *)(r10 - 0x8) = 0x7
   19: r1 = map[tenants] ll
   21: r2 = r10
   22: r2 += -0x8
   23: call 0x1
   24: r6 = r0
   25: if r6 == 0x0 goto +0x16
   26: *(u32 *)(r10 - 0x10) = 0x3
   27: r1 = 0x1
   28: *(u64 *)(r10 - 0x18) = r1
   29: r1 = r6
   30: r2 = r10
   31: r2 += -0x10
   32: call 0x1
   33: r1 = r0
   34: if r1 == 0x0 goto +0x5
   35: r2 = *(u64 *)(r1 + 0x0)
   36: r3 = 0x1
   37: r2 += r3
   38: *(u64 *)(r1 + 0x0) = r2
   39: goto +0x8
   40: r1 = 0x0
   41: r4 = r1
   42: r1 = r6
   43: r2 = r10
   44: r2 += -0x10
   45: r3 = r10
   46: r3 += -0x18
   47: call 0x2
   48: *(u32 *)(r10 - 0x20) = 0x1
   49: r1 = map[rings] ll
   51: r2 = r10
   52: r2 += -0x20
   53: call 0x1
   54: r1 = r0
   55: if r1 == 0x0 goto +0x9
   56: r2 = 0x8
   57: r3 = 0x0
   58: call 0x83
   59: r1 = r0
   60: if r1 == 0x0 goto +0x4
   61: *(u32 *)(r1 + 0x0) = 0x72696e67
   62: *(u32 *)(r1 + 0x4) = 0x1
   63: r2 = 0x0
   64: call 0x84
   65: w0 = 0x1
   66: exit
   67: w0 = 0x0
   68: exit
        ; insn 1: MapFd arrays
        ; insn 19: MapFd tenants
        ; insn 49: MapFd rings

RedirectMaps.Socket:  ; 81 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[socks] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x29
    9: w1 = *(u32 *)(r7 + 0x2c)
   10: w1 = w1
   11: r2 = r1
   12: r1 = 0x5
   13: call RedirectMaps.Store
   14: r2 = r7
   15: r1 = map[seenSockets] ll
   17: r3 = 0x0
   18: r4 = 0x1
   19: call 0x6b
   20: r1 = r0
   21: if r1 == 0x0 goto +0x4
   22: r2 = *(u64 *)(r1 + 0x0)
   23: r3 = 0x1
   24: r2 += r3
   25: *(u64 *)(r1 + 0x0) = r2
   26: r2 = r7
   27: r1 = map[seenSockets] ll
   29: call 0x6c
   30: r1 = r0
   31: if r1 != 0x0 goto +0xb
   32: r2 = r7
   33: r1 = map[seenSockets] ll
   35: r3 = 0x0
   36: r4 = 0x0
   37: call 0x6b
   38: r1 = r0
   39: if r1 == 0x0 goto +0x1
   40: goto +0x2
   41: r1 = 0x1
   42: goto +0x2
   43: r2 = 0x0
   44: r1 = r2
   45: r2 = r1
   46: r1 = 0x7
   47: call RedirectMaps.Store
   48: r1 = r7
   49: call 0x56
   50: r1 = 0x2a
   51: *(u64 *)(r10 - 0x8) = r1
   52: r1 = map[namedSocks] ll
   54: r2 = r10
   55: r2 += -0x8
   56: call 0x1
   57: r7 = r0
   58: if r7 == 0x0 goto +0xd
   59: r1 = 0x6
   60: call RedirectMaps.Add
   61: r1 = r7
   62: call 0x56
   63: r1 = global[TakeFromSocketHash] ll
   65: r1 = *(u64 *)(r1 + 0x0)
   66: if r1 == 0x0 goto +0x5
   67: r1 = map[namedSocks] ll
   69: r2 = r10
   70: r2 += -0x8
   71: call 0x3
   72: r1 = r6
   73: r2 = map[cgroups] ll
   75: r3 = 0x0
   76: call 0x21
   77: r1 = r0
   78: w1 = w1
   79: w0 = w1
   80: exit
        ; insn 2: MapFd socks
        ; insn 13: Call RedirectMaps.Store
        ; insn 15: MapFd seenSockets
        ; insn 27: MapFd seenSockets
        ; insn 33: MapFd seenSockets
        ; insn 47: Call RedirectMaps.Store
        ; insn 52: MapFd namedSocks
        ; insn 60: Call RedirectMaps.Add
        ; insn 63: GlobalData TakeFromSocketHash
        ; insn 67: MapFd namedSocks
        ; insn 73: MapFd cgroups

RedirectMaps.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[results] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd results

RedirectMaps.Add:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[results] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd results
