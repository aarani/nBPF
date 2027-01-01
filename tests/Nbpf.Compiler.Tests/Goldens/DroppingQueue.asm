object Nbpf.Compiler.Fixtures.DroppingQueue

Dropping.Enqueue:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r3 = *(u64 *)(r1 + 0x0)
    1: r2 = *(u64 *)(r1 + 0x10)
    2: r1 = r3
    3: call kfunc bpf_qdisc_skb_drop
    4: w0 = 0x1
    5: exit
        ; insn 3: Kfunc bpf_qdisc_skb_drop

Dropping.Dequeue:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit

Dropping.Init:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit

Dropping.Reset:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit

Dropping.Destroy:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit
