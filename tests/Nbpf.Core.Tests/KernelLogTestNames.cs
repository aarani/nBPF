using System.Reflection;
using System.Text;
using Nbpf.Core.Tests;
using Xunit.Sdk;

[assembly: KernelLogTestNames]

namespace Nbpf.Core.Tests;

/// <summary>
/// Writes the start and the end of each test to the kernel log, when NBPF_LOG_TESTS_TO_KMSG=1, so that what the kernel says while the
/// tests run (a warning, a panic) can be put to the tests running then: .github/workflows/rhel8-kernel.yml reads them.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class KernelLogTestNamesAttribute : BeforeAfterTestAttribute
{
    private static readonly bool Wanted = Environment.GetEnvironmentVariable("NBPF_LOG_TESTS_TO_KMSG") == "1";

    public override void Before(MethodInfo methodUnderTest) => Write("start", methodUnderTest);

    public override void After(MethodInfo methodUnderTest) => Write("end", methodUnderTest);

    private static void Write(string what, MethodInfo test)
    {
        if (!Wanted)
            return;

        // One write is one record of the log.
        using var log = new FileStream("/dev/kmsg", FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
        log.Write(Encoding.UTF8.GetBytes($"nbpf test {what}: {test.DeclaringType!.FullName}.{test.Name}\n"));
    }
}
