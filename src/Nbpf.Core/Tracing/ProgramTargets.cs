using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A function of a BPF program that is loaded already, which a program of an object is loaded to be attached to
/// (<see cref="ObjectFile.BpfLoadOptions.AttachTargets"/>): an freplace program takes its place, an fentry program runs on its entry and an fexit program on its
/// return.
/// </summary>
/// <param name="Program">The loaded program. It has to have been loaded with its BTF, as the programs of an object are.</param>
/// <param name="Function">
/// The function of it, by name: the program itself (its C function's or C# method's name), or a function it calls. Null for the one the section of the program
/// being loaded names.
/// </param>
public sealed record BpfProgramTarget(BpfProgram Program, string? Function = null);

/// <summary>What a program was loaded to be attached to: a function of another program, and its id in that program's BTF.</summary>
internal sealed record ResolvedProgramTarget(BpfProgram Program, string Function, uint BtfId);

/// <summary>Programs on the functions of other programs: what libbpf does with <c>bpf_program__set_attach_target</c>.</summary>
internal static class ProgramTargets
{
    /// <summary>
    /// The text of the decl tag the compiler puts on a program on a BPF program's function, before the parameters it declares (<c>ObjectWriter.TargetParametersTag</c>):
    /// for each, <c>s</c> or <c>u</c> and a size in bytes, <c>b</c> for a bool, <c>p</c> for a pointer; comma separated.
    /// </summary>
    internal const string DeclaredTag = "nbpf:target:";

    private const string Section = "freplace/";

    /// <summary>The function an freplace section names, or null when it names none (<c>freplace</c>).</summary>
    internal static string? ParseSection(string sectionName) =>
        sectionName.StartsWith(Section, StringComparison.Ordinal) && sectionName.Length > Section.Length ? sectionName[Section.Length..] : null;

    /// <summary>
    /// Looks up, in the BTF of <paramref name="target"/>'s program, the function that <paramref name="programName"/> is to be attached to, and where the object
    /// says what parameters the program takes it to have, checks them.
    /// </summary>
    /// <param name="programName">The program's name in the object.</param>
    /// <param name="sectionName">Its section.</param>
    /// <param name="tracing">What the section of an fentry or fexit program says; null for an freplace program.</param>
    /// <param name="target">The loaded program, and the function of it where the section's is not meant.</param>
    /// <param name="objectBtf">The object's BTF, where the compiler says what a program declares; null when it has none.</param>
    internal static ResolvedProgramTarget Resolve(
        string programName, string sectionName, TracingTarget? tracing, BpfProgramTarget target, IBtfTypeGraph? objectBtf)
    {
        ArgumentNullException.ThrowIfNull(target.Program);
        var function = target.Function ?? tracing?.Function ?? ParseSection(sectionName);
        if (string.IsNullOrEmpty(function))
            throw new InvalidOperationException(
                $"'{programName}' (section '{sectionName}') names no function to replace: give BpfProgramTarget.Function, or use a section freplace/<function>.");

        var (found, resolved) = Find(target.Program, function);
        if (tracing is not null && Declared(objectBtf, programName) is { } declared)
            CheckDeclared(programName, declared, tracing.AttachType, found);
        return resolved;
    }

    /// <summary>The function <paramref name="function"/> of a loaded program, from the BTF the kernel has of it.</summary>
    internal static (IBtfFunc Function, ResolvedProgramTarget Target) Find(BpfProgram target, string function)
    {
        ObjectDisposedException.ThrowIf(target.Handle.IsClosed, target);
        var btf = BtfReader.Read(BpfSyscall.GetProgramBtf(target.Handle) ?? throw new InvalidOperationException(
            "The target program was loaded without BTF, which says what its functions are: load it from an object with BTF (BpfObject.BtfError says why one was refused)."));
        if (btf.Find(function, BtfKind.Func) is not IBtfFunc found)
            throw new InvalidOperationException(
                $"The target program's BTF has no function '{function}' (a function the compiler inlined has none of its own).");
        return (found, new ResolvedProgramTarget(target, function, (uint)found.Id));
    }

    /// <summary>What the compiler says <paramref name="programName"/> declares, or null for an object that says nothing (clang's).</summary>
    private static string? Declared(IBtfTypeGraph? btf, string programName) =>
        btf?.Types.OfType<IBtfDeclTag>()
            .FirstOrDefault(t => t.ComponentIndex == -1 && t.Value.StartsWith(DeclaredTag, StringComparison.Ordinal) && t.Target is IBtfFunc f && f.Name == programName)
            ?.Value[DeclaredTag.Length..];

    /// <summary>
    /// The declared parameters against the function's: the kernel does not compare them (an fentry's context is an array of 64-bit words), and one declared narrower
    /// or of another kind would read something else. A static function's arguments are left to the verifier, which takes them as five numbers.
    /// </summary>
    internal static void CheckDeclared(string programName, string declared, TracingAttachType type, IBtfFunc function)
    {
        if (function.Linkage == BtfLinkage.Static || declared.Length == 0)
            return;

        var codes = declared.Split(',');
        var parameters = function.Proto.Params;
        var returns = Strip(function.Proto.ReturnType);
        var readable = parameters.Count + (type == TracingAttachType.Fexit && returns is not null ? 1 : 0);
        if (codes.Length > readable)
            throw new InvalidOperationException(
                $"'{programName}' declares {codes.Length} parameters, but '{function.Name}' of the target program has {parameters.Count}" +
                (type == TracingAttachType.Fexit && returns is not null ? " and a return value." : "."));

        for (var i = 0; i < codes.Length; i++)
        {
            var theirs = i < parameters.Count ? Strip(parameters[i].Type) : returns;
            if (!Fits(codes[i], theirs))
            {
                var what = i < parameters.Count ? $"parameter {i + 1} ('{parameters[i].Name}')" : "the return value";
                throw new InvalidOperationException(
                    $"'{programName}' declares its parameter {i + 1} as {Describe(codes[i])}, but {what} of '{function.Name}' of the target program is {Describe(theirs)}.");
            }
        }
    }

    private static bool Fits(string code, IBtfType? type) => code switch
    {
        "p" => type is IBtfPtr,
        "b" => type is IBtfInt { SizeBytes: 1 },
        ['s' or 'u', .. var digits] when int.TryParse(digits, out var size) => type switch
        {
            // As at compile time against the kernel's prototypes: the same size, the same sign where it shows, and 8 bytes may be an address.
            IBtfInt integer => integer.SizeBytes == size && (size == 1 || integer.IsSigned == (code[0] == 's')),
            IBtfEnum e => e.SizeBytes == size,
            IBtfEnum64 e => e.SizeBytes == size,
            IBtfPtr => size == 8,
            _ => false,
        },
        _ => false,
    };

    private static string Describe(string code) => code switch
    {
        "p" => "a pointer",
        "b" => "a bool",
        ['s', .. var size] => $"a signed integer of {size} bytes",
        ['u', .. var size] => $"an unsigned integer of {size} bytes",
        _ => code,
    };

    private static string Describe(IBtfType? type) => type switch
    {
        null => "nothing",
        IBtfPtr => "a pointer",
        IBtfInt { IsBool: true } => "a bool",
        IBtfInt i => $"{(i.IsSigned ? "a signed" : "an unsigned")} integer of {i.SizeBytes} bytes",
        IBtfEnum e => $"an enum of {e.SizeBytes} bytes",
        IBtfEnum64 e => $"an enum of {e.SizeBytes} bytes",
        _ => "a structure",
    };

    private static IBtfType? Strip(IBtfType? type)
    {
        // The kernel took this BTF, so its modifiers come to an end.
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; break;
                case IBtfQualifier qualifier: type = qualifier.Target; break;
                case IBtfTypeTag tag: type = tag.Target; break;
                default: return type;
            }
        }
    }
}

/// <summary>
/// An freplace program in the place of a function of another program: every call of the function runs it instead. <see cref="Dispose"/> puts the function back.
/// </summary>
/// <remarks>The attachment is a bpf_link, so the program is detached when this process exits, unless the link is pinned.</remarks>
public sealed class FreplaceAttachment : BpfAttachment
{
    private const int EBADF = 9, EBUSY = 16, EINVAL = 22;

    private readonly BpfLinkHandle _link;

    /// <summary>The function replaced, by its name in the target program's BTF.</summary>
    public string Function { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private FreplaceAttachment(string function, BpfLinkHandle link)
    {
        Function = function;
        _link = link;
    }

    /// <summary>On the function the program was loaded for.</summary>
    internal static FreplaceAttachment Attach(BpfProgram program)
    {
        Require(program);
        var function = program.ProgramTarget?.Function ?? (program.SectionName is null ? null : ProgramTargets.ParseSection(program.SectionName)) ?? "?";

        // A link that names the target (5.10) can be made again after a detach; where the kernel takes none, or the target's handle is gone, the program is
        // attached to what it was loaded for by BPF_RAW_TRACEPOINT_OPEN, as libbpf does.
        if (program.ProgramTarget is { } target && !target.Program.Handle.IsClosed)
        {
            int linked = BpfSyscall.TryCreateFreplaceLink(program.Handle, target.Program.Handle.Fd, target.BtfId);
            if (linked >= 0)
                return Attached(program, function, linked);
            if (linked != -EINVAL || TakesATarget(program))
                throw Refused(-linked, "BPF_LINK_CREATE", function);
        }

        int result = BpfSyscall.TryRawTracepointOpen(program.Handle);
        if (result >= 0)
        {
            if (program.ProgramTarget is { } fallen && !fallen.Program.Handle.IsClosed)
                program.Report(BpfFallbackKind.FreplaceWithoutLink,
                    $"{program.Described} replaces '{function}' with BPF_RAW_TRACEPOINT_OPEN, as this kernel takes no freplace link that names its target (Linux 5.10).");
            return Attached(program, function, result);
        }
        if (program.TracingAttachedBefore && !TakesATarget(program))
            throw new BpfFeatureUnsupportedException("attaching an freplace program a second time", "5.10", -result);
        throw Refused(-result, "BPF_RAW_TRACEPOINT_OPEN", function);
    }

    /// <summary>On a function of another program than it was loaded for, or another function, with the same signature and program type.</summary>
    internal static FreplaceAttachment Attach(BpfProgram program, BpfProgram target, string function)
    {
        Require(program);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrEmpty(function);
        var (_, resolved) = ProgramTargets.Find(target, function);
        int result = BpfSyscall.TryCreateFreplaceLink(program.Handle, target.Handle.Fd, resolved.BtfId);
        if (result >= 0)
            return Attached(program, function, result);
        if (result == -EINVAL && !TakesATarget(program))
            throw new BpfFeatureUnsupportedException("attaching an freplace program to a function it was not loaded for", "5.10", EINVAL);
        throw Refused(-result, "BPF_LINK_CREATE", function);
    }

    private static void Require(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Ext)
            throw new ArgumentException($"Only freplace programs attach this way; this one is {program.Type}.", nameof(program));
        ObjectDisposedException.ThrowIf(program.Handle.IsClosed, program);
    }

    /// <summary>Whether BPF_LINK_CREATE takes an freplace program and a target (5.10): asked with no such target, which a kernel that does says is a bad descriptor.</summary>
    private static bool TakesATarget(BpfProgram program)
    {
        int result = BpfSyscall.TryCreateFreplaceLink(program.Handle, -1, 1);
        if (result >= 0)
            BpfFdHandle.CloseFd(result);
        return result == -EBADF;
    }

    private static FreplaceAttachment Attached(BpfProgram program, string function, int fd)
    {
        var link = new BpfLinkHandle();
        link.SetFd(fd);
        program.TracingAttachedBefore = true;
        return new FreplaceAttachment(function, link);
    }

    private static BpfException Refused(int errno, string operation, string function) => errno switch
    {
        EBUSY => new BpfException($"{operation} (freplace/{function}) failed with EBUSY: another program already replaces that function.", errno),
        EINVAL => new BpfException(
            $"{operation} (freplace/{function}) failed with EINVAL: the function has another signature than the program, the target is another type of program than " +
            "the one it was verified against, or the program was attached before and its target is gone.", errno),
        _ => BpfSyscall.TranslateError(errno, $"{operation} (freplace/{function})"),
    };

    /// <summary>Not supported: the kernel swaps no program of such a link.</summary>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public override void Update(BpfProgram program) => throw new InvalidOperationException(
        "The kernel cannot swap the program of an freplace link: dispose this attachment, then attach the other program.");

    /// <summary>Puts the replaced function back.</summary>
    public override void Dispose() => _link.Dispose();
}
