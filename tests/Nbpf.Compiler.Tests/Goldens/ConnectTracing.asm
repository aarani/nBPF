object Nbpf.Compiler.Fixtures.ConnectTracing

ConnectTracing.Enter:  ; 17 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r8 = *(u64 *)(r6 + 0x8)
    3: r9 = *(u64 *)(r6 + 0x10)
    4: call ConnectTracing.IsTheTest
    5: if w0 == 0x0 goto +0x9
    6: r1 = 0x0
    7: call ConnectTracing.Count
    8: if w9 != 0x10 goto +0x6
    9: r1 = *(u64 *)(r6 + 0x10)
   10: if w1 != 0x10 goto +0x4
   11: if r7 == 0x0 goto +0x3
   12: if r8 == 0x0 goto +0x2
   13: r1 = 0x1
   14: call ConnectTracing.Count
   15: w0 = 0x0
   16: exit
        ; insn 4: Call ConnectTracing.IsTheTest
        ; insn 7: Call ConnectTracing.Count
        ; insn 14: Call ConnectTracing.Count

ConnectTracing.Exit:  ; 39 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r8 = *(u64 *)(r6 + 0x10)
    3: r9 = *(u64 *)(r6 + 0x18)
    4: call ConnectTracing.IsTheTest
    5: if w0 != 0x0 goto +0x2
    6: w0 = 0x0
    7: exit
    8: r1 = 0x2
    9: call ConnectTracing.Count
   10: if w9 != 0x0 goto +0x4
   11: r1 = *(u64 *)(r6 + 0x18)
   12: if w1 != 0x0 goto +0x2
   13: r1 = 0x3
   14: call ConnectTracing.Count
   15: r1 = r7
   16: r1 += 0x0
   17: r1 += 0xc
   18: w2 = *(u16 *)(r1 + 0x0)
   19: r1 = 0x4
   20: call ConnectTracing.Store
   21: r1 = r7
   22: r1 += 0x120
   23: r1 = *(u64 *)(r1 + 0x0)
   24: r1 += 0x18
   25: r6 = *(u64 *)(r1 + 0x0)
   26: r1 = r6
   27: call ConnectTracing.Port
   28: r2 = r0
   29: r1 = 0x5
   30: call ConnectTracing.Store
   31: if w8 != 0x10 goto +0x1
   32: r7 = r6
   33: r7 += 0x0
   34: r7 += 0xc
   35: w2 = *(u16 *)(r7 + 0x0)
   36: r1 = 0x6
   37: call ConnectTracing.Store
   38: goto -0x21
        ; insn 4: Call ConnectTracing.IsTheTest
        ; insn 9: Call ConnectTracing.Count
        ; insn 14: Call ConnectTracing.Count
        ; insn 16: CoreFieldOffset sock.__sk_common
        ; insn 17: CoreFieldOffset sock_common.skc_dport
        ; insn 20: Call ConnectTracing.Store
        ; insn 22: CoreFieldOffset sock.sk_socket
        ; insn 24: CoreFieldOffset socket.sk
        ; insn 27: Call ConnectTracing.Port
        ; insn 30: Call ConnectTracing.Store
        ; insn 33: CoreFieldOffset sock.__sk_common
        ; insn 34: CoreFieldOffset sock_common.skc_dport
        ; insn 37: Call ConnectTracing.Store

ConnectTracing.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

ConnectTracing.Count:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd seen

ConnectTracing.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

ConnectTracing.Port:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 += 0x0
    1: r1 += 0xc
    2: w0 = *(u16 *)(r1 + 0x0)
    3: exit
        ; insn 0: CoreFieldOffset sock.__sk_common
        ; insn 1: CoreFieldOffset sock_common.skc_dport
