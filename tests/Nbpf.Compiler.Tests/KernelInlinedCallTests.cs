using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The <c>InlinedCalls</c> fixture in the running kernel: functions whose bodies the compiler put where they were called, and functions it left as calls
/// (too long for two places, frames that would add up, marked not to be). The verifier reads both shapes, and each program answers as its plain
/// translation does, which calls every function.
/// </summary>
public class KernelInlinedCallTests
{
    internal static readonly string[] All = ["CalledOnce", "CalledOnceHereToo", "ShortEverywhere", "LongTwice", "LargeFramesInTurn", "MarkedNotToBe"];

    public static TheoryData<string> Programs() => new(All);

    [KernelTheory]
    [MemberData(nameof(Programs))]
    public void A_program_answers_as_its_plain_translation_does(string program) => KernelRepeatedReadTests.SameAsPlain("InlinedCalls", program);
}
