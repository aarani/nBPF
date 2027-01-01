using System.Buffers.Binary;
using System.IO.Compression;
using Nbpf.Tool.Guest;
using Nbpf.Tool.Images;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Qemu;
using Nbpf.Tool.Run;

namespace Nbpf.Tool.Tests;

public class GuestTests
{
    private static byte[] Status(int code)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, code);
        return bytes;
    }

    [Fact]
    public void Frames_are_read_however_the_bytes_arrive()
    {
        byte[] stream =
        [
            .. Protocol.Encode(FrameType.Hello, "kernel", "6.1.196-nbpf"u8),
            .. Protocol.Encode(FrameType.Output, "verify", "line\n"u8),
            .. Protocol.Encode(FrameType.StepEnd, "verify", Status(1)),
            .. Protocol.Encode(FrameType.File, "a/b.trx", "<x/>"u8),
            .. Protocol.Encode(FrameType.Done, "", []),
        ];
        var reader = new Protocol.Reader();
        var outcome = new MachineOutcome();
        var seen = new List<string>();

        foreach (var chunk in stream.Chunk(7))
        {
            reader.Append(chunk);
            while (reader.TryRead(out var frame))
                outcome.Apply(frame, (step, bytes) => seen.Add(step));
        }

        Assert.Equal("6.1.196-nbpf", outcome.KernelRelease);
        var step = Assert.Single(outcome.Steps);
        Assert.Equal(("verify", 1, "line\n"), (step.Name, step.ExitCode, step.Text));
        Assert.Equal("<x/>"u8.ToArray(), outcome.Files["a/b.trx"]);
        Assert.True(outcome.Done);
        Assert.Equal(["verify"], seen);
    }

    [Fact]
    public void A_stream_that_is_not_frames_is_refused()
    {
        var reader = new Protocol.Reader();
        reader.Append("not a frame at all"u8);

        Assert.Throws<InvalidDataException>(() => reader.TryRead(out _));
    }

    [Theory]
    [InlineData("/home/u/project/bin", "/home/u/project/bin")]
    [InlineData(@"C:\src\a b\bin\", "/c/src/a b/bin")]
    [InlineData(@"\\server\share\x", "/unc/server/share/x")]
    public void A_host_path_is_the_same_path_in_the_guest(string host, string guest)
    {
        Assert.Equal(guest, GuestJob.PathOf(host));
    }

    private static readonly ToolDirectories Directories = new("/tool", "/vstest");

    [Fact]
    public void The_job_verifies_with_each_objects_compiler_and_runs_each_test_assembly()
    {
        var programs = new[]
        {
            new ProgramObject("/p/a/bin/Counter.bpf.o", new Version(5, 15), "/packages/compiler/Nbpf.Compiler.dll"),
            new ProgramObject("/p/b/bin/Counter.bpf.o", new Version(5, 15), "/packages/compiler/Nbpf.Compiler.dll"),
        };
        var tests = new[] { new TestAssembly("Tests", "/p/Tests/bin/Tests.dll", new Version(5, 15), false) };
        var options = new RunOptions { Filter = "Name~Drops" };
        options.Environment.Add(("ASKED", "yes"));
        options.Modules.Add("/k/testmod.ko");
        options.Includes.Add("/p/eng");

        var plan = GuestJob.Create(programs, tests, options, Directories, p => p);

        Assert.Equal(["verify", "tests-0"], plan.Job.Steps.Select(s => s.Name));
        Assert.Equal(
            ["dotnet", "/nbpf/compilers/0/Nbpf.Compiler.dll", "verify", "/nbpf/objects/0/0/Counter.bpf.o", "/nbpf/objects/0/1/Counter.bpf.o"],
            plan.Job.Steps[0].Command);
        var test = plan.Job.Steps[1];
        Assert.Equal("/p/Tests/bin", test.WorkingDirectory);
        Assert.Equal(["dotnet", "--roll-forward", "Major", "/nbpf/vstest/vstest.console.dll", "/p/Tests/bin/Tests.dll"], test.Command.Take(5));
        Assert.Contains("--TestCaseFilter:Name~Drops", test.Command);
        Assert.Contains("--ResultsDirectory:/nbpf/results/tests-0", test.Command);
        Assert.Equal("yes", plan.Job.Environment["ASKED"]);
        Assert.Equal(["/nbpf/modules/testmod.ko"], plan.Job.Modules);
        // A directory taken from a file's path has the host's separators.
        var files = plan.Files.Select(f => (f.Guest, Host: f.Host.Replace('\\', '/'))).ToList();
        Assert.Contains(("p/Tests/bin", "/p/Tests/bin"), files);
        Assert.Contains(("p/eng", "/p/eng"), files);
        Assert.Contains(("nbpf/compilers/0", "/packages/compiler"), files);
        Assert.Contains(("nbpf/vstest", "/vstest"), files);

        var read = Job.FromBytes(plan.Job.ToBytes());
        Assert.Equal(plan.Job.Steps[1].Command, read.Steps[1].Command);
    }

    [Fact]
    public void Objects_that_name_no_compiler_are_loaded_by_the_tools_own_and_a_testing_platform_project_runs_itself()
    {
        var plan = GuestJob.Create(
            [new ProgramObject("/x.bpf.o", new Version(5, 15), null)],
            [new TestAssembly("T", "/t/T.dll", new Version(0, 0), TestingPlatform: true)],
            new RunOptions(),
            Directories,
            p => p);

        Assert.Equal(["dotnet", "/nbpf/tool/dotnet-nbpf.dll", "compiler", "verify", "/nbpf/objects/0/0/x.bpf.o"], plan.Job.Steps[0].Command);
        Assert.Equal(["dotnet", "/t/T.dll", "--results-directory", "/nbpf/results/tests-0"], plan.Job.Steps[1].Command);
    }

    [Fact]
    public void A_testing_platform_application_is_asked_for_a_report_where_it_can_write_one_and_gets_its_own_arguments()
    {
        var plan = GuestJob.Create(
            [],
            [new TestAssembly("T", "/t/T.dll", new Version(0, 0), TestingPlatform: true, TrxReport: true, ["--timeout", "5m"])],
            new RunOptions { Filter = "Name~Drops" },
            Directories,
            p => p);

        Assert.Equal(
            [
                "dotnet", "/t/T.dll", "--results-directory", "/nbpf/results/tests-0", "--report-trx", "--report-trx-filename", "results.trx",
                "--filter", "Name~Drops", "--timeout", "5m",
            ],
            Assert.Single(plan.Job.Steps).Command);
    }

    [Fact]
    public void The_initramfs_of_a_job_has_init_the_job_and_every_file_once_with_its_directories()
    {
        using var directory = new TemporaryDirectory();
        directory.Write("out/Tests.dll", "dll");
        directory.Write("out/sub/data", "data");
        directory.Write("out/.git/config", "no");
        var output = Path.Combine(directory.Path, "out");
        var job = new Job { Steps = { new JobStep { Name = "s", Command = { "true" } } } };
        var plan = new GuestPlan(job, [("p/out", output), ("p/out", output), ("nbpf/one", Path.Combine(output, "Tests.dll"))]);

        var bytes = new MemoryStream();
        using (var cpio = new CpioWriter(bytes))
            Initramfs.WritePayload(cpio, plan);
        var entries = Archives.ReadCpio(bytes.ToArray());

        var names = entries.Select(e => e.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Equal(
            ["init", "dev", "dev/console", "etc", "etc/hosts", "nbpf", "nbpf/job.json", "p", "p/out", "p/out/Tests.dll", "p/out/sub", "p/out/sub/data", "nbpf/one"],
            names);
        Assert.StartsWith("#!/bin/sh\n", entries[0].Text);
        Assert.DoesNotContain("\r", entries[0].Text);
        Assert.Equal("data", entries.Single(e => e.Name == "p/out/sub/data").Text);
    }

    [Fact]
    public void The_initramfs_is_the_image_followed_by_the_job()
    {
        using var directory = new TemporaryDirectory();
        var image = directory.Write("image", "IMAGE");
        var path = Path.Combine(directory.Path, "initramfs");

        Initramfs.Write(path, image, new GuestPlan(new Job(), []));

        var written = File.ReadAllBytes(path);
        Assert.Equal("IMAGE"u8.ToArray(), written[..5]);
        var payload = new MemoryStream();
        new GZipStream(new MemoryStream(written[5..]), CompressionMode.Decompress).CopyTo(payload);
        Assert.Contains(Archives.ReadCpio(payload.ToArray()), e => e.Name == "nbpf/job.json");
    }
}
