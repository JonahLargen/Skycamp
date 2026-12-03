using FluentValidation;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Skycamp.ArchitectureTests;

public sealed class FeatureSliceTests
{
    private const string FeaturesNamespace = "Skycamp.ApiService.Features";

    private static readonly Assembly _api = typeof(Program).Assembly;

    private static readonly Type[] _featureTypes =
        [.. _api.GetTypes().Where(t => t.Namespace?.StartsWith($"{FeaturesNamespace}.", StringComparison.Ordinal) == true && !t.IsNested)];

    public static TheoryData<string> Slices() => [.. SliceNamespaces()];

    public static TheoryData<string> Handlers() => Names(IsHandler);

    public static TheoryData<string> Messages() => Names(IsMessage);

    [Theory]
    [MemberData(nameof(Slices))]
    public void Slice_does_not_depend_on_another(string slice)
    {
        var result = Types.InAssembly(_api)
            .That().ResideInNamespaceMatching($"^{Regex.Escape(slice)}$")
            .ShouldNot().HaveDependencyOnAny([.. _featureTypes.Where(t => t.Namespace != slice).Select(t => t.FullName!)])
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Slices_sit_two_levels_below_the_features_folder()
    {
        Assert.All(SliceNamespaces(), slice => Assert.Equal(2, slice[FeaturesNamespace.Length..].Count(c => c == '.')));
    }

    [Theory]
    [MemberData(nameof(Handlers))]
    public void Handler_is_sealed_and_declares_whether_it_reads_or_writes(string handler)
    {
        var type = _api.GetType(handler)!;

        Assert.True(type.IsSealed);
        Assert.Contains(type.GetInterfaces(), i => i.Namespace == typeof(IQuery<>).Namespace);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Message_name_tells_queries_from_commands(string message)
    {
        var type = _api.GetType(message)!;

        Assert.EndsWith(type.IsAssignableTo(typeof(IWriteMessage)) ? "Command" : "Query", type.Name, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Message_is_either_a_query_or_a_command(string message)
    {
        var type = _api.GetType(message)!;
        var isQuery = type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQuery<>));

        Assert.NotEqual(type.IsAssignableTo(typeof(IWriteMessage)), isQuery);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Message_has_at_most_one_validator(string message)
    {
        var validator = typeof(IValidator<>).MakeGenericType(_api.GetType(message)!);

        Assert.True(_featureTypes.Count(t => t.IsAssignableTo(validator)) <= 1);
    }

    [Fact]
    public void Only_messages_have_validators()
    {
        var validated = _featureTypes
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(i => i.GetGenericArguments()[0]);

        Assert.All(validated, t => Assert.True(IsMessage(t), t.Name));
    }

    // A payload is shared between callers, so nothing that loads one may depend on who asks.
    [Fact]
    public void Cached_payload_does_not_depend_on_the_caller()
    {
        var loaders = Types.InAssembly(_api).That().ImplementInterface(typeof(ICachedQueryLoader<,>)).GetTypes().Select(t => t.FullName);

        Assert.NotEmpty(loaders);

        var result = Types.InAssembly(_api)
            .That().ImplementInterface(typeof(ICachedQueryLoader<,>))
            .ShouldNot().HaveDependencyOnAny("Skycamp.ApiService.Common.Security", "Microsoft.AspNetCore.Http")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Features_take_the_time_from_the_time_provider()
    {
        using var module = ModuleDefinition.ReadModule(_api.Location);

        var offenders = module.GetTypes()
            .Where(t => Outermost(t).Namespace.StartsWith(FeaturesNamespace, StringComparison.Ordinal))
            .SelectMany(t => t.Methods)
            .Where(m => m.HasBody && m.Body.Instructions.Any(ReadsWallClock))
            .Select(m => m.FullName);

        Assert.Empty(offenders);
    }

    [Fact]
    public void Contracts_reference_no_other_project()
    {
        var references = typeof(Contracts.Events.ProjectCreatedEventV1).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, r => r.Name!.StartsWith("Skycamp", StringComparison.Ordinal));
    }

    private static TypeDefinition Outermost(TypeDefinition type) => type.DeclaringType is null ? type : Outermost(type.DeclaringType);

    private static bool ReadsWallClock(Instruction instruction)
    {
        return instruction.Operand is MethodReference { DeclaringType.FullName: "System.DateTime" or "System.DateTimeOffset", Name: "get_UtcNow" or "get_Now" or "get_Today" };
    }

    private static IEnumerable<string> SliceNamespaces() => _featureTypes.Select(t => t.Namespace!).Distinct().Order();

    private static bool IsMessage(Type type) => type.IsClass && type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(FastEndpoints.ICommand<>));

    private static bool IsHandler(Type type) => type.IsClass && type.IsAssignableTo(typeof(FastEndpoints.ICommandHandler));

    private static TheoryData<string> Names(Func<Type, bool> predicate) => [.. _featureTypes.Where(predicate).Select(t => t.FullName!)];
}
