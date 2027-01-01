object Nbpf.Compiler.Fixtures.KfuncCountedLoop

KfuncCountedLoop.OnTest:  ; 22 slots, stack 8 bytes (0 spilled)
    0: w6 = 0x0
    1: w7 = 0x0
    2: goto +0x8
    3: call kfunc bpf_rcu_read_lock
    4: r1 = r7
    5: w1 &= 0x1f
    6: w2 = 0x1
    7: w2 <<= w1
    8: w6 |= w2
    9: call kfunc bpf_rcu_read_unlock
   10: w7 += 0x1
   11: if w7 s< 0x14 goto -0x9
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: if r0 == 0x0 goto +0x1
   19: *(u32 *)(r0 + 0x0) = w6
   20: w0 = 0x0
   21: exit
        ; insn 3: Kfunc bpf_rcu_read_lock
        ; insn 9: Kfunc bpf_rcu_read_unlock
        ; insn 13: MapFd seen
