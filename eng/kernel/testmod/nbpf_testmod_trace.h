/* The tracepoint of nbpf_testmod, which gives it a btf_trace_ type for tp_btf programs. */
#undef TRACE_SYSTEM
#define TRACE_SYSTEM nbpf_testmod

#if !defined(_NBPF_TESTMOD_TRACE_H) || defined(TRACE_HEADER_MULTI_READ)
#define _NBPF_TESTMOD_TRACE_H

#include <linux/tracepoint.h>

TRACE_EVENT(nbpf_testmod_called,
	TP_PROTO(int value),
	TP_ARGS(value),
	TP_STRUCT__entry(__field(int, value)),
	TP_fast_assign(__entry->value = value;),
	TP_printk("value=%d", __entry->value)
);

#endif

#undef TRACE_INCLUDE_PATH
#define TRACE_INCLUDE_PATH .
#define TRACE_INCLUDE_FILE nbpf_testmod_trace
#include <trace/define_trace.h>
