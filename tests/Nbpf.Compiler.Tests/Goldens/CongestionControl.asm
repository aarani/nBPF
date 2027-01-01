object Nbpf.Compiler.Fixtures.CongestionControl

Nbpf.Init:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x0
    1: call CongestionControl.Count
    2: r0 = 0x0
    3: exit
        ; insn 1: Call CongestionControl.Count

Nbpf.CongAvoid:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x1
    1: call CongestionControl.Count
    2: r0 = 0x0
    3: exit
        ; insn 1: Call CongestionControl.Count

Nbpf.Ssthresh:  ; 10 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = 0x2
    2: call CongestionControl.Count
    3: r6 += 0x5d4
    4: w0 = *(u32 *)(r6 + 0x0)
    5: w0 >>= 0x1
    6: if w0 > 0x2 goto +0x2
    7: w0 = 0x2
    8: exit
    9: exit
        ; insn 2: Call CongestionControl.Count
        ; insn 3: CoreFieldOffset tcp_sock.snd_cwnd

Nbpf.Undo:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = 0x3
    2: call CongestionControl.Count
    3: r6 += 0x5d4
    4: w0 = *(u32 *)(r6 + 0x0)
    5: exit
        ; insn 2: Call CongestionControl.Count
        ; insn 3: CoreFieldOffset tcp_sock.snd_cwnd

CongestionControl.Count:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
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
