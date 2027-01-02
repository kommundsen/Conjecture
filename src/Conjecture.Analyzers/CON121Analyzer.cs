// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports a method that passes its <c>IGenerationContext</c> on to itself, or calls itself in a class that keeps one. It works,
/// but Conjecture sees one value, and can't shrink it to one of its parts.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON121Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON121",
        title: "Inner value without a strategy of its own",
        messageFormat: "{0} passes its IGenerationContext on to itself, so a failure can't shrink to a part of the value; wrap the body of {0} in {1}.Generate(inner => …), and use inner in it",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Conjecture can replace a value with one inside it only if each is made by a strategy of its own. Let the method that calls itself make its value with Generate and a body.");

    internal static readonly DiagnosticDescriptor KeptContextRule = new(
        id: "CON121",
        title: Rule.Title,
        messageFormat: "{0} runs again with the context that {1} keeps, so a failure can't shrink to a part of the value; let {0} return {2}.Generate(inner => new {1}(inner).…), with its old body in the method after the dot",
        category: Rule.Category,
        defaultSeverity: Rule.DefaultSeverity,
        isEnabledByDefault: true,
        description: Rule.Description);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule, KeptContextRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterSymbolStartAction(AnalyzeType, SymbolKind.NamedType);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod.OriginalDefinition;
        if (CanBeComposed(method)
            && !ChangesWhatItGets(method)
            && PassesOwnContext(invocation, method) is { } parameter
            && !MakesNoPart(invocation)
            && IsDirectlyIn(invocation, method, context.ContainingSymbol))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name, parameter.Name));
        }
    }

    /// <summary>
    /// Follows the calls between the methods of a class that keeps a context, such as one that makes a tree with a method for each
    /// kind of node.
    /// </summary>
    private static void AnalyzeType(SymbolStartAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!KeepsContext(type))
        {
            return;
        }

        ConcurrentBag<(IMethodSymbol From, IMethodSymbol To, Location Location)> calls = [];
        ConcurrentDictionary<IMethodSymbol, string> draws = new(SymbolEqualityComparer.Default);

        context.RegisterOperationAction(
            operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                var target = invocation.TargetMethod.OriginalDefinition;

                // A call that passes the context on is reported on its own.
                if (operation.ContainingSymbol is IMethodSymbol { IsStatic: false, MethodKind: MethodKind.Ordinary } from
                    && !target.IsStatic
                    && SymbolEqualityComparer.Default.Equals(target.ContainingType, type)
                    && PassesOwnContext(invocation, target) is null
                    && !(SymbolEqualityComparer.Default.Equals(from.OriginalDefinition, target) && MakesNoPart(invocation))
                    && !IsInBodyOfStrategy(invocation))
                {
                    calls.Add((from.OriginalDefinition, target, invocation.Syntax.GetLocation()));
                }
            },
            OperationKind.Invocation);

        context.RegisterOperationAction(
            operation =>
            {
                var name = operation.Operation switch
                {
                    IFieldReferenceOperation field when IsContext(field.Field.Type) => field.Field.Name,
                    IPropertyReferenceOperation property when IsContext(property.Property.Type) => property.Property.Name,
                    IParameterReferenceOperation { Parameter: { ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor } } kept }
                        when IsContext(kept.Type) => kept.Name,
                    _ => null,
                };

                if (name is not null && operation.ContainingSymbol is IMethodSymbol method)
                {
                    draws.TryAdd(method.OriginalDefinition, name);
                }
            },
            OperationKind.FieldReference,
            OperationKind.PropertyReference,
            OperationKind.ParameterReference);

        context.RegisterSymbolEndAction(end => ReportRecursion(end, type, calls, draws));
    }

    private static bool KeepsContext(INamedTypeSymbol type)
    {
        return type.GetMembers().Any(static member => member switch
        {
            IFieldSymbol field => IsContext(field.Type),
            IPropertySymbol property => IsContext(property.Type),
            IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.Parameters.Any(static p => IsContext(p.Type)),
            _ => false,
        });
    }

    /// <summary>
    /// For each group of methods that call each other, reports the calls of the one that the group calls most often. That one
    /// makes the inner values.
    /// </summary>
    private static void ReportRecursion(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        IEnumerable<(IMethodSymbol From, IMethodSymbol To, Location Location)> calls,
        IReadOnlyDictionary<IMethodSymbol, string> draws)
    {
        var all = calls.ToList();
        var next = all.ToLookup<(IMethodSymbol From, IMethodSymbol To, Location Location), IMethodSymbol, IMethodSymbol>(
            static call => call.From, static call => call.To, SymbolEqualityComparer.Default);
        var reached = next.ToDictionary(static group => group.Key, group => Reached(group.Key, next), SymbolEqualityComparer.Default);
        HashSet<ISymbol> done = new(SymbolEqualityComparer.Default);

        foreach (var start in next.Select(static group => group.Key).OrderBy(static method => method.Locations[0].SourceSpan.Start))
        {
            if (done.Contains(start) || !reached[start].Contains(start))
            {
                continue;
            }

            var group = reached[start]
                .Where(other => reached.TryGetValue(other, out var back) && back.Contains(start))
                .Cast<IMethodSymbol>()
                .OrderBy(static method => method.Locations[0].SourceSpan.Start)
                .ToList();
            done.UnionWith(group);

            // A recursion that draws nothing makes no inner values.
            var kept = reached[start]
                .Select(method => draws.TryGetValue((IMethodSymbol)method, out var name) ? name : null)
                .FirstOrDefault(static name => name is not null);
            if (kept is null || group.Any(ChangesWhatItGets))
            {
                continue;
            }

            var inGroup = all.Where(call => group.Contains(call.From, SymbolEqualityComparer.Default)
                && group.Contains(call.To, SymbolEqualityComparer.Default)).ToList();
            var hub = group.OrderByDescending(method => inGroup.Count(call => SymbolEqualityComparer.Default.Equals(call.To, method))).First();
            if (!CanBeComposed(hub))
            {
                continue;
            }

            foreach (var call in inGroup.Where(call => SymbolEqualityComparer.Default.Equals(call.To, hub)))
            {
                context.ReportDiagnostic(Diagnostic.Create(KeptContextRule, call.Location, hub.Name, type.Name, kept));
            }
        }
    }

    private static HashSet<ISymbol> Reached(IMethodSymbol start, ILookup<IMethodSymbol, IMethodSymbol> next)
    {
        HashSet<ISymbol> reached = new(SymbolEqualityComparer.Default);
        Stack<IMethodSymbol> left = new();
        left.Push(start);
        while (left.Count > 0)
        {
            foreach (var method in next[left.Pop()])
            {
                if (reached.Add(method))
                {
                    left.Push(method);
                }
            }
        }

        return reached;
    }

    /// <summary>Whether the body of a <c>Strategy.Compose</c> could call the method and return its value.</summary>
    private static bool CanBeComposed(IMethodSymbol method)
    {
        return !method.ReturnsVoid
            && !method.IsAsync
            && method.RefKind == RefKind.None
            && !method.ReturnType.IsRefLikeType
            && method.ReturnType.Name is not ("Task" or "ValueTask" or "IEnumerable" or "IEnumerator" or "IAsyncEnumerable" or "Strategy")
            && method.Parameters.All(static p => p.RefKind == RefKind.None && !p.Type.IsRefLikeType);
    }

    /// <summary>
    /// Whether the method takes a value of the type that it returns. It then walks or changes that value instead of making one.
    /// Built-in types don't count: an <c>int</c> parameter of a method that returns one is more likely a depth.
    /// </summary>
    private static bool ChangesWhatItGets(IMethodSymbol method)
    {
        return method.ReturnType.SpecialType == SpecialType.None
            && method.Parameters.Any(p => IsOrInherits(p.Type, method.ReturnType));
    }

    private static bool IsOrInherits(ITypeSymbol type, ITypeSymbol of)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, of))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsContext(ITypeSymbol type)
    {
        return type.Name == "IGenerationContext" && type.ContainingNamespace.ToDisplayString() == "Conjecture";
    }

    /// <summary>The context parameter of the method that the call passes on unchanged, if any.</summary>
    private static IParameterSymbol? PassesOwnContext(IInvocationOperation invocation, IMethodSymbol method)
    {
        // In an extension(IGenerationContext ctx) block, ctx is what the method is called on, not an argument.
        return method.ContainingType.IsExtension
            && invocation.Instance is IParameterReferenceOperation { Parameter: var receiver }
            && IsContext(receiver.Type)
            && SymbolEqualityComparer.Default.Equals(receiver.OriginalDefinition, method.ContainingType.ExtensionParameter?.OriginalDefinition)
            ? receiver
            : invocation.Arguments
                .Where(static argument => argument.Value is IParameterReferenceOperation reference && IsContext(reference.Parameter.Type))
                .Select(static argument => (argument.Parameter, Value: ((IParameterReferenceOperation)argument.Value).Parameter))
                .Where(pair => SymbolEqualityComparer.Default.Equals(pair.Parameter?.OriginalDefinition, pair.Value.OriginalDefinition)
                    && SymbolEqualityComparer.Default.Equals(pair.Value.ContainingSymbol.OriginalDefinition, method))
                .Select(static pair => pair.Value)
                .FirstOrDefault();
    }

    /// <summary>
    /// Whether what a method gets from calling itself is not a part of what it makes: it doesn't use it, or it only draws
    /// again and returns what it gets.
    /// </summary>
    private static bool MakesNoPart(IInvocationOperation call)
    {
        return call.Parent is IExpressionStatementOperation or ISimpleAssignmentOperation { Target: IDiscardOperation }
            || (call.Arguments.All(IsPassedOn) && IsReturnedAsItIs(call));
    }

    private static bool IsPassedOn(IArgumentOperation argument)
    {
        return argument.Value is IParameterReferenceOperation reference
            && SymbolEqualityComparer.Default.Equals(reference.Parameter.OriginalDefinition, argument.Parameter?.OriginalDefinition);
    }

    private static bool IsReturnedAsItIs(IOperation value)
    {
        return value.Parent switch
        {
            // Not the return of a lambda inside the method.
            IReturnOperation returned => !IsInLambda(returned),
            IConditionalOperation conditional when conditional.Condition != value => IsReturnedAsItIs(conditional),
            ISwitchExpressionArmOperation { Parent: ISwitchExpressionOperation choice } => IsReturnedAsItIs(choice),
            IConversionOperation { IsImplicit: true } conversion => IsReturnedAsItIs(conversion),
            // Stored first, and returned right after.
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Parent: IVariableDeclarationOperation { Parent: IVariableDeclarationGroupOperation statement } } declarator }
                => IsReturnedNext(statement, declarator.Symbol),
            ISimpleAssignmentOperation { Target: ILocalReferenceOperation target, Parent: IExpressionStatementOperation statement }
                => IsReturnedNext(statement, target.Local),
            _ => false,
        };
    }

    /// <summary>Whether the next thing that runs after the statement returns the local.</summary>
    private static bool IsReturnedNext(IOperation statement, ILocalSymbol local)
    {
        while (statement.Parent is IBlockOperation or IConditionalOperation)
        {
            if (statement.Parent is IBlockOperation block)
            {
                var next = block.Operations.IndexOf(statement) + 1;
                if (next < block.Operations.Length)
                {
                    return block.Operations[next] is IReturnOperation { ReturnedValue: ILocalReferenceOperation returned } result
                        && SymbolEqualityComparer.Default.Equals(returned.Local, local)
                        && !IsInLambda(result);
                }
            }

            // The last statement of a block or a branch goes on after it.
            statement = statement.Parent;
        }

        return false;
    }

    private static bool IsInLambda(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the call is in the method itself, with no body of a strategy in between. In such a body, the inner value already
    /// has a strategy of its own.
    /// </summary>
    private static bool IsDirectlyIn(IOperation operation, IMethodSymbol method, ISymbol containing)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case ILocalFunctionOperation local when SymbolEqualityComparer.Default.Equals(local.Symbol.OriginalDefinition, method):
                    return true;
                case IAnonymousFunctionOperation lambda when IsBodyOfStrategy(lambda):
                    return false;
            }
        }

        return SymbolEqualityComparer.Default.Equals(containing.OriginalDefinition, method);
    }

    private static bool IsInBodyOfStrategy(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation lambda && IsBodyOfStrategy(lambda))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBodyOfStrategy(IOperation lambda)
    {
        var target = lambda.Parent;
        while (target is IDelegateCreationOperation or IConversionOperation or IParenthesizedOperation)
        {
            target = target.Parent;
        }

        return target is IArgumentOperation { Parent: IInvocationOperation { TargetMethod: { Name: "Compose" or "Generate" } call } }
            && call.ContainingType.Name is "Strategy" or "IGenerationContext"
            && call.ContainingNamespace.ToDisplayString() == "Conjecture";
    }
}