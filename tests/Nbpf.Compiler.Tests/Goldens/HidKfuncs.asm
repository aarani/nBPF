object Nbpf.Compiler.Fixtures.HidKfuncs

Events.HidDeviceEvent:  ; 10 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r2 = 0x0
    2: r3 = 0x8
    3: call kfunc hid_bpf_get_data
    4: if r0 == 0x0 goto +0x3
    5: w1 = *(u32 *)(r0 + 0x0)
    6: if w1 != 0x1 goto +0x1
    7: *(u32 *)(r0 + 0x4) = 0x0
    8: w0 = 0x0
    9: exit
        ; insn 3: Kfunc hid_bpf_get_data
