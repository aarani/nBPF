object Nbpf.Compiler.Fixtures.SocketCookies

SocketCookies.Operation:  ; 5 slots, stack 0 bytes (0 spilled)
    0: call 0x2e
    1: r1 = r0
    2: call SocketCookies.Keep
    3: w0 = 0x1
    4: exit
        ; insn 2: Call SocketCookies.Keep

SocketCookies.Connect:  ; 5 slots, stack 0 bytes (0 spilled)
    0: call 0x2e
    1: r1 = r0
    2: call SocketCookies.Keep
    3: w0 = 0x1
    4: exit
        ; insn 2: Call SocketCookies.Keep

SocketCookies.Close:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: call 0x2e
    2: r1 = r0
    3: call SocketCookies.Keep
    4: w0 = 0x0
    5: exit
        ; insn 3: Call SocketCookies.Keep

SocketCookies.Keep:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[cookies] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd cookies
