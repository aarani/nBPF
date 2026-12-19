using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata.Ecma335;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The runtime is the oracle. For every method of five real assemblies, the IL reader's
/// view (sizes, locals, parameters, and the member every token names) must agree with what
/// <c>System.Reflection</c> reports for the same assembly. Reflection decodes metadata with
/// the CLR's own code, so a mistake in this reader's signature decoding or token
/// resolution shows up as a disagreement here rather than a wrong dump nobody notices.
/// </summary>
public class IlReaderOracleTests
{
    public static TheoryData<string> Assemblies => new(IlCorpus.OraclePaths);

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void Bodies_signatures_and_tokens_agree_with_the_runtime(string path)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(path);
        var module = Assembly.LoadFrom(path).ManifestModule;

        var methods = 0;
        var instructions = 0;
        foreach (var type in assembly.Types)
        {
            foreach (var method in type.Methods)
            {
                var token = MetadataTokens.GetToken(method.Handle);
                var reflected = module.ResolveMethod(token)!;
                var context = $"{type.FullName}::{method.Name}";

                var parameters = reflected.GetParameters();
                Assert.True(parameters.Length == method.Signature.Parameters.Length, context);
                for (var i = 0; i < parameters.Length; i++)
                    Assert.True(Matches(method.Signature.Parameters[i], parameters[i].ParameterType), $"{context} parameter {i}");
                var returnType = reflected is MethodInfo info ? info.ReturnType : typeof(void);
                Assert.True(Matches(method.Signature.ReturnType, returnType), $"{context} return type");
                Assert.Equal(!reflected.IsStatic, method.Signature.HasThis);

                var reflectedBody = reflected.GetMethodBody();
                var body = method.Body;
                if (reflectedBody is null)
                {
                    Assert.Null(body);
                    continue;
                }

                Assert.NotNull(body);
                methods++;
                Assert.Equal(reflectedBody.GetILAsByteArray()!.Length, body.CodeSize);
                Assert.Equal(reflectedBody.MaxStackSize, body.MaxStack);
                Assert.Equal(reflectedBody.InitLocals, body.InitLocals);
                Assert.Equal(reflectedBody.ExceptionHandlingClauses.Count, body.Regions.Length);

                Assert.Equal(reflectedBody.LocalVariables.Count, body.Locals.Length);
                for (var i = 0; i < body.Locals.Length; i++)
                {
                    var local = reflectedBody.LocalVariables[i];
                    Assert.True(Matches(body.Locals[i], local.LocalType), $"{context} local {i}");
                    Assert.Equal(local.IsPinned, body.Locals[i] is PinnedSig);
                }

                for (var i = 0; i < reflectedBody.ExceptionHandlingClauses.Count; i++)
                {
                    var clause = reflectedBody.ExceptionHandlingClauses[i];
                    var region = body.Regions[i];
                    Assert.Equal(clause.TryOffset, region.TryOffset);
                    Assert.Equal(clause.TryLength, region.TryLength);
                    Assert.Equal(clause.HandlerOffset, region.HandlerOffset);
                    Assert.Equal(clause.HandlerLength, region.HandlerLength);
                    // Reflection calls a catch handler "Clause".
                    Assert.Equal(clause.Flags == ExceptionHandlingClauseOptions.Clause ? "Catch" : clause.Flags.ToString(), region.Kind.ToString());
                    if (clause.Flags == ExceptionHandlingClauseOptions.Filter)
                        Assert.Equal(clause.FilterOffset, region.FilterOffset);
                    if (clause.Flags == ExceptionHandlingClauseOptions.Clause)
                        Assert.True(Matches(region.CatchType!, clause.CatchType!), context + " catch type");
                }

                var typeArguments = reflected.DeclaringType!.IsGenericType ? reflected.DeclaringType.GetGenericArguments() : null;
                var methodArguments = reflected is MethodInfo { IsGenericMethodDefinition: true } generic ? generic.GetGenericArguments() : null;
                CheckInstructions(context, body, module, typeArguments, methodArguments);
                instructions += body.Instructions.Count;
            }
        }

        Assert.True(methods > 0 && instructions > 0, "the corpus assembly had nothing to compare");
    }

    private static void CheckInstructions(string context, MethodBodyIL body, Module module, Type[]? typeArguments, Type[]? methodArguments)
    {
        // The stream tiles the body exactly, with no gap and no overlap.
        var expected = 0;
        foreach (var instruction in body.Instructions)
        {
            Assert.True(instruction.Offset == expected, $"{context}: gap before {instruction}");
            expected = instruction.End;
        }

        Assert.Equal(body.CodeSize, expected);

        foreach (var instruction in body.Instructions)
        {
            var where = $"{context} {instruction}";
            switch (instruction.OpCode.OperandType)
            {
                case OperandType.InlineString:
                    Assert.Equal(module.ResolveString(instruction.Token), (string)instruction.Operand!);
                    break;
                case OperandType.InlineField:
                    MatchesField((FieldRef)instruction.Operand!, module.ResolveField(instruction.Token, typeArguments, methodArguments)!, where);
                    break;
                case OperandType.InlineMethod:
                    MatchesMethod((MethodRef)instruction.Operand!, module.ResolveMethod(instruction.Token, typeArguments, methodArguments)!, where);
                    break;
                case OperandType.InlineType:
                    Assert.True(Matches((TypeSig)instruction.Operand!, module.ResolveType(instruction.Token, typeArguments, methodArguments)), where);
                    break;
                case OperandType.InlineTok:
                    switch (instruction.Operand)
                    {
                        case TypeSig type:
                            Assert.True(Matches(type, module.ResolveType(instruction.Token, typeArguments, methodArguments)), where);
                            break;
                        case FieldRef field:
                            MatchesField(field, module.ResolveField(instruction.Token, typeArguments, methodArguments)!, where);
                            break;
                        case MethodRef method:
                            MatchesMethod(method, module.ResolveMethod(instruction.Token, typeArguments, methodArguments)!, where);
                            break;
                        default:
                            Assert.Fail($"{where}: unexpected ldtoken operand {instruction.Operand}");
                            break;
                    }

                    break;
                case OperandType.InlineSig:
                    Assert.IsType<MethodSig>(instruction.Operand);
                    break;
            }
        }
    }

    private static void MatchesField(FieldRef field, FieldInfo reflected, string where)
    {
        Assert.Equal(reflected.Name, field.Name);
        Assert.True(Matches(field.DeclaringType, reflected.DeclaringType!), $"{where}: declaring type");
        // A field of an instantiated generic type is declared with !0 but reflected closed.
        if (field.DeclaringType is not GenericInstSig)
            Assert.True(Matches(field.FieldType, reflected.FieldType), $"{where}: field type");
    }

    private static void MatchesMethod(MethodRef method, MethodBase reflected, string where)
    {
        Assert.Equal(reflected.Name, method.Name);
        Assert.True(Matches(method.DeclaringType, reflected.DeclaringType!), $"{where}: declaring type");
        Assert.Equal(reflected.GetParameters().Length, method.Signature.Parameters.Length);
        Assert.Equal(!reflected.IsStatic, method.Signature.HasThis);
        Assert.Equal(reflected.IsGenericMethod ? reflected.GetGenericArguments().Length : 0, method.GenericArguments.Length);

        if (method.DeclaringType is not GenericInstSig && method.GenericArguments.IsEmpty)
        {
            var parameters = reflected.GetParameters();
            for (var i = 0; i < parameters.Length; i++)
                Assert.True(Matches(method.Signature.Parameters[i], parameters[i].ParameterType), $"{where}: parameter {i}");
        }
    }

    /// <summary>Whether <paramref name="sig"/> describes the same type as the runtime's <paramref name="type"/>.</summary>
    private static bool Matches(TypeSig sig, Type type) => sig switch
    {
        PrimitiveSig p => type.FullName == "System." + p.Code,
        GenericInstSig g => type.IsGenericType
                            && type.GetGenericTypeDefinition().FullName == g.Generic.FullName
                            && type.GetGenericArguments().Length == g.Arguments.Length
                            && g.Arguments.Zip(type.GetGenericArguments()).All(pair => Matches(pair.First, pair.Second)),
        NamedSig n => !type.IsGenericParameter && !type.HasElementType && !type.IsFunctionPointer && type.FullName == n.FullName,
        ByRefSig r => type.IsByRef && Matches(r.Element, type.GetElementType()!),
        PointerSig p => type.IsPointer && Matches(p.Element, type.GetElementType()!),
        SzArraySig a => type.IsSZArray && Matches(a.Element, type.GetElementType()!),
        ArraySig a => type.IsArray && !type.IsSZArray && type.GetArrayRank() == a.Rank && Matches(a.Element, type.GetElementType()!),
        GenericParamSig g => type.IsGenericParameter && type.GenericParameterPosition == g.Index && (type.DeclaringMethod is not null) == g.IsMethod,
        FunctionPointerSig => type.IsFunctionPointer,
        ModifiedSig m => Matches(m.Unmodified, type),
        PinnedSig p => Matches(p.Element, type),
        _ => false,
    };
}
