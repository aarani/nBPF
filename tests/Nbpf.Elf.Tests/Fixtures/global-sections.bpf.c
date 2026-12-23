// Fixture for global data beyond .rodata, .data and .bss: string literals used through a pointer
// (.rodata.str1.1, which has no variables) and variables in sections of their own, one of them with a
// name too long, and with a character, that a map name cannot have.
// Built with -mcpu=v2 so that it loads on 5.4. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))

static long (*bpf_trace_printk)(const char *fmt, u32 fmt_size, ...) = (void *)6;

struct xdp_md
{
    u32 data;
    u32 data_end;
};

const volatile u32 plain = 1;                          // .rodata
SEC(".rodata.custom") const volatile u32 limit = 100;
SEC(".data.custom") volatile u32 step = 7;
SEC(".bss.per-run_totals") volatile u64 total;

// Returns 1000 * 'm' + limit + total + plain, and adds step to total.
SEC("xdp")
int global_sections(struct xdp_md *ctx)
{
    volatile u32 at = 1; // keeps clang from reading the literal at compile time
    const char *letters = "kmq";

    if (bpf_trace_printk("nbpf global data\n", 18) < 0)
        return 0;
    total += step;
    return 1000 * letters[at & 3] + limit + total + plain;
}

char LICENSE[] SEC("license") = "GPL";
