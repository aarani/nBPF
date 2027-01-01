object Nbpf.Compiler.Fixtures.AckingCongestionControl

Acker.CongAvoid:  ; 41 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = r6
    2: r1 += 0x640
    3: w7 = *(u32 *)(r1 + 0x0)
    4: r1 = r6
    5: r1 += 0x6c0
    6: w2 = *(u32 *)(r1 + 0x0)
    7: r1 = r6
    8: call 0x74
    9: r8 = r0
   10: r6 += 0x640
   11: w6 = *(u32 *)(r6 + 0x0)
   12: w6 -= w7
   13: *(u32 *)(r10 - 0x8) = 0x0
   14: r1 = map[seen] ll
   16: r2 = r10
   17: r2 += -0x8
   18: call 0x1
   19: if r0 == 0x0 goto +0x2
   20: r1 = 0x1
   21: lock *(u64 *)(r0 + 0x0) += r1
   22: *(u32 *)(r10 - 0x8) = 0x1
   23: r1 = map[seen] ll
   25: r2 = r10
   26: r2 += -0x8
   27: call 0x1
   28: if r0 == 0x0 goto +0x2
   29: r8 += 0x1
   30: *(u64 *)(r0 + 0x0) = r8
   31: *(u32 *)(r10 - 0x8) = 0x2
   32: r1 = map[seen] ll
   34: r2 = r10
   35: r2 += -0x8
   36: call 0x1
   37: if r0 == 0x0 goto +0x1
   38: lock *(u64 *)(r0 + 0x0) += r6
   39: r0 = 0x0
   40: exit
        ; insn 2: CoreFieldOffset tcp_sock.segs_out
        ; insn 5: CoreFieldOffset tcp_sock.rcv_nxt
        ; insn 10: CoreFieldOffset tcp_sock.segs_out
        ; insn 14: MapFd seen
        ; insn 23: MapFd seen
        ; insn 32: MapFd seen

Acker.Ssthresh:  ; 10 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r2 = r1
    2: r2 += 0x5d4
    3: w2 = *(u32 *)(r2 + 0x0)
    4: if w2 > 0x2 goto +0x2
    5: w0 = 0x2
    6: exit
    7: r1 += 0x5d4
    8: w0 = *(u32 *)(r1 + 0x0)
    9: exit
        ; insn 2: CoreFieldOffset tcp_sock.snd_cwnd
        ; insn 7: CoreFieldOffset tcp_sock.snd_cwnd

Acker.UndoCwnd:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r1 += 0x5d4
    2: w0 = *(u32 *)(r1 + 0x0)
    3: exit
        ; insn 1: CoreFieldOffset tcp_sock.snd_cwnd
