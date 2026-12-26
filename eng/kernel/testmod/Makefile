# The tests' module, built by eng/build-kernel.sh against the kernel it has just built (make M=<this directory> modules).
obj-m := nbpf_testmod.o
# The tracepoint header includes itself from here (TRACE_INCLUDE_PATH).
ccflags-y := -I$(src)
