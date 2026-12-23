using Nbpf.Core;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

public class RingBufTests
{
    // 64 KiB: a power-of-two multiple of the page size whether pages are 4k, 16k, or 64k.
    private const uint RingSize = 1 << 16;

    /// <summary>
    /// Hand-assembles the Phase 0 producer:
    ///   *(u64*)(fp - 8) = value
    ///   r1 = ringbuf; r2 = fp - 8; r3 = 8; r4 = 0
    ///   call bpf_ringbuf_output(ringbuf, &value, size, 0)
    ///   r0 = 0; exit
    /// </summary>
    private static BpfProgram BuildEmitter(BpfRingBuf<ulong> rb, int value, int size = 8)
    {
        var (lo, hi) = Asm.LoadMapFd(Reg.R1, rb.Handle.Fd);
        ReadOnlySpan<BpfInsn> insns =
        [
            Asm.StoreDwordImm(Reg.R10, -8, value),
            lo, hi,
            Asm.MovReg(Reg.R2, Reg.R10),
            Asm.AddImm(Reg.R2, -8),
            Asm.MovImm(Reg.R3, size),
            Asm.MovImm(Reg.R4, 0),
            Asm.CallHelper(Asm.HelperRingbufOutput),
            Asm.MovImm(Reg.R0, 0),
            Asm.Exit(),
        ];
        return BpfProgram.Load(BpfProgType.SocketFilter, insns, name: "t_rb_emit");
    }

    [Fact]
    public void Create_rejects_non_power_of_two_size()
    {
        Assert.Throws<ArgumentException>(() => BpfRingBuf<ulong>.Create(12345));
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public void Consume_delivers_an_emitted_event()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize, name: "t_rb");
        using var prog = BuildEmitter(rb, 0x1234ABCD);
        Span<byte> packet = stackalloc byte[64];
        Assert.Equal(0u, prog.TestRun(packet));

        ulong received = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        rb.Consume((scoped ref readonly ulong e) =>
        {
            received = e;
            cts.Cancel();
        }, cts.Token);

        Assert.Equal(0x1234ABCDUL, received);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task ReadAllAsync_streams_events()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var prog = BuildEmitter(rb, 7);
        prog.TestRun(new byte[64], repeat: 3);

        var events = new List<ulong>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await foreach (var e in rb.ReadAllAsync(cts.Token))
        {
            events.Add(e);
            if (events.Count == 3) break;
        }

        Assert.Equal([7UL, 7UL, 7UL], events);
    }

    private static void Emit(BpfRingBuf<ulong> rb, int value, int size = 8)
    {
        using var prog = BuildEmitter(rb, value, size);
        prog.TestRun(new byte[64]);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task ReadAllAsync_leaves_undelivered_records_in_the_ring()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        for (int i = 0; i < 10; i++)
            Emit(rb, i);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var first = new List<ulong>();
        await foreach (var e in rb.ReadAllAsync(cts.Token))
        {
            first.Add(e);
            await Task.Delay(50); // time for anything reading ahead to do so
            if (first.Count == 3) break;
        }

        var rest = new List<ulong>();
        await foreach (var e in rb.ReadAllAsync(cts.Token))
        {
            rest.Add(e);
            if (rest.Count == 7) break;
        }

        Assert.Equal([0UL, 1, 2], first);
        Assert.Equal([3UL, 4, 5, 6, 7, 8, 9], rest);

        using var idle = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        rb.Consume((scoped ref readonly ulong e) => Assert.Fail($"delivered twice: {e}"), idle.Token);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task ReadAllAsync_throws_on_a_record_of_the_wrong_size()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        Emit(rb, 1);
        Emit(rb, 2, size: 4);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var events = new List<ulong>();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var e in rb.ReadAllAsync(cts.Token))
                events.Add(e);
        });

        Assert.Equal([1UL], events);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public void Records_survive_wraparound()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var prog = BuildEmitter(rb, 42);
        Span<byte> packet = stackalloc byte[64];

        // Each event occupies 16 bytes (8 header + 8 payload); 3000 events are
        // 48000 bytes, so the second and third rounds cross the 64 KiB boundary.
        for (int round = 0; round < 3; round++)
        {
            prog.TestRun(packet, repeat: 3000);

            int seen = 0;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            rb.Consume((scoped ref readonly ulong e) =>
            {
                Assert.Equal(42UL, e);
                if (++seen == 3000) cts.Cancel();
            }, cts.Token);

            Assert.Equal(3000, seen);
        }
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public void Consume_exits_promptly_on_cancellation_with_empty_ring()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var sw = System.Diagnostics.Stopwatch.StartNew();
        rb.Consume((scoped ref readonly ulong _) => { }, cts.Token);
        sw.Stop();

        // The eventfd wakeup must break the epoll_wait; without it this blocks forever.
        Assert.True(sw.ElapsedMilliseconds < 5000, $"took {sw.ElapsedMilliseconds}ms");
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task ReadAllAsync_is_the_only_consumer_until_it_ends()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        Emit(rb, 1);
        Emit(rb, 2);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await foreach (var _ in rb.ReadAllAsync(cts.Token))
        {
            Assert.Throws<InvalidOperationException>(() => rb.Consume((scoped ref readonly ulong _) => { }, cts.Token));
            await using var second = rb.ReadAllAsync(cts.Token).GetAsyncEnumerator();
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await second.MoveNextAsync());
            break;
        }

        ulong next = 0;
        using var once = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        rb.Consume((scoped ref readonly ulong e) => { next = e; once.Cancel(); }, once.Token);
        Assert.Equal(2UL, next);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task ReadAllAsync_waits_for_records_and_ends_on_cancellation()
    {
        using var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var cts = new CancellationTokenSource();
        await using var events = rb.ReadAllAsync(cts.Token).GetAsyncEnumerator();

        for (int i = 0; i < 3; i++)
        {
            var next = events.MoveNextAsync().AsTask();
            await Task.Delay(50); // let it block in epoll_wait
            Assert.False(next.IsCompleted);
            Emit(rb, i);
            Assert.True(await next.WaitAsync(Timeout));
            Assert.Equal((ulong)i, events.Current);
        }

        var last = events.MoveNextAsync().AsTask();
        await Task.Delay(50);
        cts.Cancel();
        Assert.False(await last.WaitAsync(Timeout));
    }

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task Dispose_stops_a_blocked_Consume()
    {
        var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var prog = BuildEmitter(rb, 1);
        prog.TestRun(new byte[64]);

        var received = new TaskCompletionSource();
        var consumer = Task.Run(() => rb.Consume((scoped ref readonly ulong _) => received.SetResult(), CancellationToken.None));
        await received.Task.WaitAsync(Timeout);
        await Task.Delay(100); // let it block in epoll_wait

        await Task.WhenAll(Task.Run(rb.Dispose), Task.Run(rb.Dispose)).WaitAsync(Timeout);
        await consumer.WaitAsync(Timeout);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task Dispose_from_the_handler_stops_Consume()
    {
        var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var prog = BuildEmitter(rb, 5);
        prog.TestRun(new byte[64], repeat: 3);

        var seen = new List<ulong>();
        await Task.Run(() => rb.Consume((scoped ref readonly ulong e) =>
        {
            rb.Dispose();
            seen.Add(e); // the record stays mapped until the handler returns
        }, CancellationToken.None)).WaitAsync(Timeout);

        Assert.Equal([5UL], seen);
        Assert.Throws<ObjectDisposedException>(() => rb.Consume((scoped ref readonly ulong _) => { }, CancellationToken.None));
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task Dispose_does_not_wait_for_a_running_handler()
    {
        var rb = BpfRingBuf<ulong>.Create(RingSize);
        Emit(rb, 6);

        using var entered = new SemaphoreSlim(0);
        using var leave = new ManualResetEventSlim();
        ulong seen = 0;
        var consumer = Task.Run(() => rb.Consume((scoped ref readonly ulong e) =>
        {
            entered.Release();
            leave.Wait(Timeout);
            seen = e; // after Dispose returned: still mapped
        }, CancellationToken.None));
        Assert.True(await entered.WaitAsync(Timeout));

        await Task.Run(() => { rb.Dispose(); rb.Dispose(); }).WaitAsync(Timeout);
        Assert.False(consumer.IsCompleted);

        leave.Set();
        await consumer.WaitAsync(Timeout);
        Assert.Equal(6UL, seen);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task Dispose_ends_ReadAllAsync()
    {
        var rb = BpfRingBuf<ulong>.Create(RingSize);
        using var prog = BuildEmitter(rb, 9);
        prog.TestRun(new byte[64], repeat: 3); // two are still pending at Dispose

        var events = new List<ulong>();
        async Task Enumerate()
        {
            await foreach (var e in rb.ReadAllAsync())
            {
                events.Add(e);
                rb.Dispose();
            }
        }
        await Enumerate().WaitAsync(Timeout);

        Assert.Equal([9UL], events);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf)]
    public async Task Dispose_ends_an_idle_ReadAllAsync()
    {
        var rb = BpfRingBuf<ulong>.Create(RingSize);
        var events = rb.ReadAllAsync().GetAsyncEnumerator();
        var next = events.MoveNextAsync().AsTask();
        await Task.Delay(100); // let the consumer block in epoll_wait

        await Task.Run(rb.Dispose).WaitAsync(Timeout);

        Assert.False(await next.WaitAsync(Timeout));
        await events.DisposeAsync();
    }
}
