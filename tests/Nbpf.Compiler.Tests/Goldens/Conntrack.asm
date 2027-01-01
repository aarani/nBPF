object Nbpf.Compiler.Fixtures.Conntrack

Conntrack.Tc:  ; 73 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: *(u32 *)(r10 - 0x10) = 0x100000a
    5: *(u32 *)(r10 - 0xc) = 0x200000a
    6: *(u16 *)(r10 - 0x8) = 0xe803
    7: *(u16 *)(r10 - 0x6) = 0x3500
    8: *(u64 *)(r10 - 0x20) = 0x0
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u32 *)(r10 - 0x20) = -0x1
   11: *(u8 *)(r10 - 0x18) = 0x11
   12: r1 = r6
   13: r2 = r10
   14: r2 += -0x10
   15: r3 = 0xc
   16: r4 = r10
   17: r4 += -0x20
   18: r5 = 0x10
   19: call kfunc bpf_skb_ct_lookup
   20: r7 = r0
   21: if r7 != 0x0 goto +0x1c
   22: r1 = r6
   23: r2 = r10
   24: r2 += -0x10
   25: r3 = 0xc
   26: r4 = r10
   27: r4 += -0x20
   28: r5 = 0x10
   29: call kfunc bpf_skb_ct_alloc
   30: r8 = r0
   31: if r8 == 0x0 goto +0x22
   32: r1 = r8
   33: r2 = 0x7530
   34: call kfunc bpf_ct_set_timeout
   35: r1 = r8
   36: call kfunc bpf_ct_insert_entry
   37: if r0 == 0x0 goto +0x2
   38: r1 = r0
   39: call kfunc bpf_ct_release
   40: r1 = r6
   41: r2 = r10
   42: r2 += -0x10
   43: r3 = 0xc
   44: r4 = r10
   45: r4 += -0x20
   46: r5 = 0x10
   47: call kfunc bpf_skb_ct_lookup
   48: r7 = r0
   49: if r7 == 0x0 goto +0x10
   50: r1 = 0x0
   51: r2 = 0x1
   52: call Conntrack.Store
   53: r3 = r7
   54: r3 += 0x80
   55: r1 = r10
   56: r1 += -0x28
   57: r2 = 0x8
   58: call 0x71
   59: r2 = *(u64 *)(r10 - 0x28)
   60: r1 = 0x1
   61: call Conntrack.Store
   62: r1 = r7
   63: call kfunc bpf_ct_release
   64: w0 = 0x0
   65: exit
   66: w2 = *(u32 *)(r10 - 0x1c)
   67: r2 <<= 0x20
   68: r2 s>>= 0x20
   69: r1 = 0x2
   70: call Conntrack.Store
   71: w0 = 0x0
   72: exit
        ; insn 19: Kfunc bpf_skb_ct_lookup
        ; insn 29: Kfunc bpf_skb_ct_alloc
        ; insn 34: Kfunc bpf_ct_set_timeout
        ; insn 36: Kfunc bpf_ct_insert_entry
        ; insn 39: Kfunc bpf_ct_release
        ; insn 47: Kfunc bpf_skb_ct_lookup
        ; insn 52: Call Conntrack.Store
        ; insn 54: CoreFieldOffset nf_conn.status
        ; insn 61: Call Conntrack.Store
        ; insn 63: Kfunc bpf_ct_release
        ; insn 70: Call Conntrack.Store

Conntrack.Xdp:  ; 73 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: *(u32 *)(r10 - 0x10) = 0x100000a
    5: *(u32 *)(r10 - 0xc) = 0x200000a
    6: *(u16 *)(r10 - 0x8) = 0xd007
    7: *(u16 *)(r10 - 0x6) = 0x3500
    8: *(u64 *)(r10 - 0x20) = 0x0
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u32 *)(r10 - 0x20) = -0x1
   11: *(u8 *)(r10 - 0x18) = 0x11
   12: r1 = r6
   13: r2 = r10
   14: r2 += -0x10
   15: r3 = 0xc
   16: r4 = r10
   17: r4 += -0x20
   18: r5 = 0x10
   19: call kfunc bpf_xdp_ct_lookup
   20: r7 = r0
   21: if r7 != 0x0 goto +0x1c
   22: r1 = r6
   23: r2 = r10
   24: r2 += -0x10
   25: r3 = 0xc
   26: r4 = r10
   27: r4 += -0x20
   28: r5 = 0x10
   29: call kfunc bpf_xdp_ct_alloc
   30: r8 = r0
   31: if r8 == 0x0 goto +0x22
   32: r1 = r8
   33: r2 = 0x7530
   34: call kfunc bpf_ct_set_timeout
   35: r1 = r8
   36: call kfunc bpf_ct_insert_entry
   37: if r0 == 0x0 goto +0x2
   38: r1 = r0
   39: call kfunc bpf_ct_release
   40: r1 = r6
   41: r2 = r10
   42: r2 += -0x10
   43: r3 = 0xc
   44: r4 = r10
   45: r4 += -0x20
   46: r5 = 0x10
   47: call kfunc bpf_xdp_ct_lookup
   48: r7 = r0
   49: if r7 == 0x0 goto +0x10
   50: r1 = 0x0
   51: r2 = 0x1
   52: call Conntrack.Store
   53: r3 = r7
   54: r3 += 0x80
   55: r1 = r10
   56: r1 += -0x28
   57: r2 = 0x8
   58: call 0x71
   59: r2 = *(u64 *)(r10 - 0x28)
   60: r1 = 0x1
   61: call Conntrack.Store
   62: r1 = r7
   63: call kfunc bpf_ct_release
   64: w0 = 0x2
   65: exit
   66: w2 = *(u32 *)(r10 - 0x1c)
   67: r2 <<= 0x20
   68: r2 s>>= 0x20
   69: r1 = 0x2
   70: call Conntrack.Store
   71: w0 = 0x2
   72: exit
        ; insn 19: Kfunc bpf_xdp_ct_lookup
        ; insn 29: Kfunc bpf_xdp_ct_alloc
        ; insn 34: Kfunc bpf_ct_set_timeout
        ; insn 36: Kfunc bpf_ct_insert_entry
        ; insn 39: Kfunc bpf_ct_release
        ; insn 47: Kfunc bpf_xdp_ct_lookup
        ; insn 52: Call Conntrack.Store
        ; insn 54: CoreFieldOffset nf_conn.status
        ; insn 61: Call Conntrack.Store
        ; insn 63: Kfunc bpf_ct_release
        ; insn 70: Call Conntrack.Store

Conntrack.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
