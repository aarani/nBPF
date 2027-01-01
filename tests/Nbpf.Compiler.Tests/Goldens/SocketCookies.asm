object Nbpf.Compiler.Fixtures.SocketCookies

SocketCookies.Operation:  ; 12 slots, stack 8 bytes (0 spilled)
    0: call 0x2e
    1: r6 = r0
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[cookies] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x1
    9: *(u64 *)(r0 + 0x0) = r6
   10: w0 = 0x1
   11: exit
        ; insn 3: MapFd cookies

SocketCookies.Connect:  ; 12 slots, stack 8 bytes (0 spilled)
    0: call 0x2e
    1: r6 = r0
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[cookies] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x1
    9: *(u64 *)(r0 + 0x0) = r6
   10: w0 = 0x1
   11: exit
        ; insn 3: MapFd cookies

SocketCookies.Close:  ; 13 slots, stack 8 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call 0x2e
    2: r6 = r0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r1 = map[cookies] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x1
    9: if r0 == 0x0 goto +0x1
   10: *(u64 *)(r0 + 0x0) = r6
   11: w0 = 0x0
   12: exit
        ; insn 4: MapFd cookies
