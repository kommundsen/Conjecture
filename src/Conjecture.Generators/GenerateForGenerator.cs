// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Generators;

/// <summary>Incremental source generator that emits <c>StrategyRegistration.g.cs</c> — a <c>[ModuleInitializer]</c> that registers <c>IStrategyProvider</c> factories for all <c>[GenerateStrategy]</c> types, enabling <c>Strategy.For&lt;T&gt;()</c>.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class GenerateForGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var registry =
            context.CompilationProvider.Select(static (compilation, _) => ProviderRegistry.Build(compilation));

        RegisterCallSiteDiagnosticPipeline(context, registry);

        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Conjecture.GenerateStrategyAttribute",
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol)
            .Where(static symbol => !symbol.IsAbstract && !ImplementsStrategyProvider(symbol) && !BuiltInTypes.IsUnion(symbol));

        IncrementalValuesProvider<(INamedTypeSymbol Symbol, ImmutableDictionary<string, string> Registry)> combined =
            types.Combine(registry);

        var collected =
            combined.Collect();

        context.RegisterSourceOutput(collected, static (ctx, items) =>
        {
            List<(string TypeFqn, string ProviderFqn)> entries = [];
            List<(TypeModel Model, string TypeFqn)> generatedModels = [];

            foreach ((var symbol, var reg) in items)
            {
                var typeFqn = symbol.ToDisplayString(TypeModelExtractor.TypeNameFormat);
                if (reg.TryGetValue(typeFqn, out var knownProvider))
                {
                    entries.Add((typeFqn, knownProvider));
                }
                else
                {
                    (var model, var diagnostics) = TypeModelExtractor.Extract(symbol, reg);
                    var hasError = false;
                    foreach (var d in diagnostics)
                    {
                        if (d.Severity == DiagnosticSeverity.Error)
                        {
                            hasError = true;
                        }
                    }

                    if (!hasError && model is { HasUnsupportedMember: false })
                    {
                        entries.Add((typeFqn, typeFqn + "StrategyProviderFactory"));
                        generatedModels.Add((model, typeFqn));
                    }
                }
            }

            if (entries.Count == 0)
            {
                return;
            }

            var registrySource = EmitRegistry(entries);
            ctx.AddSource("StrategyRegistration.g.cs", registrySource);

            foreach ((var model, var _) in generatedModels)
            {
                var arbitrarySource = EmitProviderWithOverrides(model);
                ctx.AddSource(model.TypeName + "StrategyProvider.g.cs", arbitrarySource);
            }
        });
    }

    private static void RegisterCallSiteDiagnosticPipeline(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<ImmutableDictionary<string, string>> registryProvider)
    {
        var forCallSites =
            context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is InvocationExpressionSyntax invocation
                    && IsForCallSite(invocation),
                transform: static (ctx, _) => (InvocationExpressionSyntax)ctx.Node);

        var resolvedCalls =
            forCallSites.Combine(context.CompilationProvider)
                .Select(static (pair, _) => ResolveForTypeArg(pair.Left, pair.Right));

        var withRegistry =
            resolvedCalls.Combine(registryProvider);

        context.RegisterSourceOutput(withRegistry, static (ctx, pair) =>
        {
            (var typeArg, var location, var compilation) = pair.Left;
            var registry = pair.Right;

            if (typeArg is null or ITypeParameterSymbol or IErrorTypeSymbol
                || BuiltInTypes.IsSupported(typeArg, type => SymbolHelpers.HasProvider(type, registry)))
            {
                return;
            }

            var typeName = typeArg.ToDisplayString(TypeModelExtractor.TypeNameFormat);

            if (typeArg.TypeKind == TypeKind.Interface)
            {
                ctx.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.Con310, location, typeName));
                return;
            }

            if (typeArg.IsAbstract)
            {
                if (!HasGenerateStrategyConcreteSubtype(typeArg, compilation))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.Con311, location, typeName));
                }

                return;
            }

            ctx.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.Con312, location, typeName));
        });
    }

    private static bool IsForCallSite(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return false;
        }

        if (memberAccess.Name is not GenericNameSyntax genericName)
        {
            return false;
        }

        if (genericName.Identifier.Text != "For")
        {
            return false;
        }

        if (genericName.TypeArgumentList.Arguments.Count != 1)
        {
            return false;
        }

        if (invocation.ArgumentList.Arguments.Count != 0)
        {
            return false;
        }

        var receiverName = memberAccess.Expression switch
        {
            IdentifierNameSyntax id => id.Identifier.Text,
            MemberAccessExpressionSyntax nested => nested.Name.Identifier.Text,
            _ => string.Empty,
        };

        return receiverName == "Strategy";
    }

    private static (ITypeSymbol? TypeArg, Location Location, Compilation Compilation) ResolveForTypeArg(
        InvocationExpressionSyntax invocation,
        Compilation compilation)
    {
        var semanticModel = compilation.GetSemanticModel(invocation.SyntaxTree);

        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess ||
            memberAccess.Name is not GenericNameSyntax genericName ||
            genericName.TypeArgumentList.Arguments.Count == 0)
        {
            return (null, invocation.GetLocation(), compilation);
        }

        var typeArgSyntax = genericName.TypeArgumentList.Arguments[0];
        var typeArg = semanticModel.GetTypeInfo(typeArgSyntax).Type;

        if (semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method &&
            method.ContainingType.ToDisplayString() != "Conjecture.Strategy")
        {
            return (null, invocation.GetLocation(), compilation);
        }

        return (typeArg, invocation.GetLocation(), compilation);
    }

    private static bool HasGenerateStrategyConcreteSubtype(ITypeSymbol abstractType, Compilation compilation)
    {
        if (SearchNamespaceForGenerateStrategySubtype(compilation.Assembly.GlobalNamespace, abstractType))
        {
            return true;
        }

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol referencedAssembly &&
                SearchNamespaceForGenerateStrategySubtype(referencedAssembly.GlobalNamespace, abstractType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SearchNamespaceForGenerateStrategySubtype(INamespaceSymbol ns, ITypeSymbol abstractType)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            if (!type.IsAbstract && InheritsFromClass(type, abstractType) && SymbolHelpers.HasGenerateStrategyAttribute(type))
            {
                return true;
            }

            if (SearchTypeForGenerateStrategySubtype(type, abstractType))
            {
                return true;
            }
        }

        foreach (var subNs in ns.GetNamespaceMembers())
        {
            if (SearchNamespaceForGenerateStrategySubtype(subNs, abstractType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SearchTypeForGenerateStrategySubtype(INamedTypeSymbol containingType, ITypeSymbol abstractType)
    {
        foreach (var nested in containingType.GetTypeMembers())
        {
            if (!nested.IsAbstract && InheritsFromClass(nested, abstractType) && SymbolHelpers.HasGenerateStrategyAttribute(nested))
            {
                return true;
            }

            if (SearchTypeForGenerateStrategySubtype(nested, abstractType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool InheritsFromClass(ITypeSymbol type, ITypeSymbol baseType)
    {
        ITypeSymbol? current = type.BaseType;
        while (current is not null)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }

            current = current.BaseType;
        }

        return false;
    }

    private static string EmitProviderWithOverrides(TypeModel model)
    {
        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();

        if (!string.IsNullOrEmpty(model.Namespace))
        {
            sb.AppendLine("namespace " + model.Namespace + ";");
            sb.AppendLine();
        }

        var fqn = model.FullyQualifiedName;
        var className = model.TypeName + "StrategyProviderFactory";

        sb.AppendLine("internal sealed class " + className + " : global::Conjecture.IStrategyProvider<" + fqn + ">");
        sb.AppendLine("{");

        var hasMembers = !model.Members.IsEmpty && model.ConstructionMode != ConstructionMode.PartialConstructor;

        if (hasMembers)
        {
            for (var i = 0; i < model.Members.Length; i++)
            {
                var member = model.Members[i];
                var stratType = StrategyEmitter.ResolveStrategyType(member);
                // The other provider of the type caps how deep the type contains itself.
                var genExpr = member.Kind == MemberGenerationKind.Recursive
                    ? "new global::" + member.TypeFullName + "StrategyProvider().Create()"
                    : StrategyEmitter.ResolveGenExpr(member);
                sb.AppendLine("    private static readonly global::Conjecture.Strategy<" + stratType + "> _ov" + i + " = " + genExpr + ";");
            }

            sb.AppendLine();
        }

        // Emit Create() so the class implements IStrategyProvider<T> standalone
        if (model.Members.IsEmpty)
        {
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> Create() =>");
            sb.AppendLine("        global::Conjecture.Strategy.Compose<" + fqn + ">(_ => new " + fqn + "());");
            sb.AppendLine();
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> CreateWithOverrides(global::Conjecture.ForConfiguration<" + fqn + "> cfg) => Create();");
        }
        else if (model.ConstructionMode == ConstructionMode.ObjectInitializer)
        {
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> Create() =>");
            sb.AppendLine("        global::Conjecture.Strategy.Compose<" + fqn + ">(ctx => new " + fqn + " {");

            for (var i = 0; i < model.Members.Length; i++)
            {
                var member = model.Members[i];
                var isLast = i == model.Members.Length - 1;
                var suffix = isLast ? " });" : ",";
                sb.AppendLine("            " + member.Name + " = ctx.Generate(_ov" + i + ")" + suffix);
            }

            sb.AppendLine();
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> CreateWithOverrides(global::Conjecture.ForConfiguration<" + fqn + "> cfg) =>");
            sb.AppendLine("        global::Conjecture.Strategy.Compose<" + fqn + ">(ctx => new " + fqn + " {");

            for (var i = 0; i < model.Members.Length; i++)
            {
                var member = model.Members[i];
                var isLast = i == model.Members.Length - 1;
                var suffix = isLast ? " });" : ",";
                var tryGet = "cfg.TryGet<" + StrategyEmitter.ResolveStrategyType(member) + ">(\"" + member.Name + "\") ?? _ov" + i;
                sb.AppendLine("            " + member.Name + " = ctx.Generate(" + tryGet + ")" + suffix);
            }
        }
        else
        {
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> Create() =>");
            sb.AppendLine("        global::Conjecture.Strategy.Compose<" + fqn + ">(ctx => new " + fqn + "(");

            for (var i = 0; i < model.Members.Length; i++)
            {
                var isLast = i == model.Members.Length - 1;
                var suffix = isLast ? "));" : ",";
                sb.AppendLine("            ctx.Generate(_ov" + i + ")" + suffix);
            }

            sb.AppendLine();
            sb.AppendLine("    public global::Conjecture.Strategy<" + fqn + "> CreateWithOverrides(global::Conjecture.ForConfiguration<" + fqn + "> cfg) =>");
            sb.AppendLine("        global::Conjecture.Strategy.Compose<" + fqn + ">(ctx => new " + fqn + "(");

            for (var i = 0; i < model.Members.Length; i++)
            {
                var member = model.Members[i];
                var isLast = i == model.Members.Length - 1;
                var suffix = isLast ? "));" : ",";
                var tryGet = "cfg.TryGet<" + StrategyEmitter.ResolveStrategyType(member) + ">(\"" + member.Name + "\") ?? _ov" + i;
                sb.AppendLine("            ctx.Generate(" + tryGet + ")" + suffix);
            }
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static bool ImplementsStrategyProvider(INamedTypeSymbol symbol)
    {
        foreach (var iface in symbol.AllInterfaces)
        {
            if (iface.Name == "IStrategyProvider" &&
                iface.ContainingNamespace is { Name: "Conjecture", ContainingNamespace.IsGlobalNamespace: true })
            {
                return true;
            }
        }

        return false;
    }

    private static string EmitRegistry(List<(string TypeFqn, string ProviderFqn)> entries)
    {
        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.");
        sb.AppendLine();
        sb.AppendLine("using System.Runtime.CompilerServices;");
        sb.AppendLine();
        sb.AppendLine("namespace Conjecture.Generated;");
        sb.AppendLine();
        sb.AppendLine("internal static class StrategyRegistration");
        sb.AppendLine("{");
        sb.AppendLine("    [ModuleInitializer]");
        sb.AppendLine("    internal static void Register()");
        sb.AppendLine("    {");
        foreach ((var typeFqn, var providerFqn) in entries)
        {
            sb.AppendLine($"        global::Conjecture.Generated.StrategyRegistry.Register(");
            sb.AppendLine($"            typeof(global::{typeFqn}),");
            sb.AppendLine($"            static () => new global::{providerFqn}());");
            sb.AppendLine($"        global::Conjecture.Generated.StrategyRegistry.RegisterOverride(");
            sb.AppendLine($"            typeof(global::{typeFqn}),");
            sb.AppendLine($"            static cfg => (object)new global::{providerFqn}().CreateWithOverrides((global::Conjecture.ForConfiguration<global::{typeFqn}>)cfg));");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}