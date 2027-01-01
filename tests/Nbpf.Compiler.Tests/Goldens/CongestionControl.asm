object Nbpf.Compiler.Fixtures.CongestionControl

Nbpf.Init:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd calls

Nbpf.CongAvoid:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd calls

Nbpf.Ssthresh:  ; 17 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: *(u32 *)(r10 - 0x8) = 0x2
    2: r1 = map[calls] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x2
    8: r1 = 0x1
    9: lock *(u64 *)(r0 + 0x0) += r1
   10: r6 += 0x5d4
   11: w0 = *(u32 *)(r6 + 0x0)
   12: w0 >>= 0x1
   13: if w0 > 0x2 goto +0x2
   14: w0 = 0x2
   15: exit
   16: exit
        ; insn 2: MapFd calls
        ; insn 10: CoreFieldOffset tcp_sock.snd_cwnd

Nbpf.Undo:  ; 13 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: *(u32 *)(r10 - 0x8) = 0x3
    2: r1 = map[calls] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x2
    8: r1 = 0x1
    9: lock *(u64 *)(r0 + 0x0) += r1
   10: r6 += 0x5d4
   11: w0 = *(u32 *)(r6 + 0x0)
   12: exit
        ; insn 2: MapFd calls
        ; insn 10: CoreFieldOffset tcp_sock.snd_cwnd
