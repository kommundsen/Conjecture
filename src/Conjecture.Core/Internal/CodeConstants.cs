// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Conjecture.Internal;

/// <summary>The constants that fit one strategy, with how many calls each one is away from the test.</summary>
internal sealed class ConstantPool<T>(CodeConstants source, IEnumerable<(T Value, int Depth)> values)
{
    private readonly T[][] levels = [.. values.GroupBy(v => v.Value).Select(g => (Value: g.Key, Depth: g.Min(v => v.Depth)))
        .GroupBy(v => v.Depth, v => v.Value).OrderBy(g => g.Key).Select(g => g.ToArray())];

    internal CodeConstants Source => source;

    /// <summary>
    /// Chooses a constant for one in eight values. Half of them come from the nearest method that has any, a quarter from
    /// the next one, and so on. So a large code base doesn't hide the constants that matter most.
    /// </summary>
    internal bool TryChoose(IRandom random, [MaybeNullWhen(false)] out T chosen)
    {
        if (levels.Length == 0 || random.Below(8) != 0)
        {
            chosen = default;
            return false;
        }

        var level = 0;
        while (level < levels.Length - 1 && random.Below(2) == 0)
        {
            level++;
        }

        chosen = levels[level][random.Below(levels[level].Length)];
        return true;
    }
}

/// <summary>
/// Prototype. The constants in the compiled code that a test can reach. Starts at the test and follows each call into
/// the projects of the solution, but not into packages or .NET itself.
/// </summary>
[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Prototype.")]
[UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Prototype.")]
[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Prototype.")]
[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Prototype.")]
[UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "Prototype.")]
internal sealed class CodeConstants
{
    private const int MaxMethods = 5000;
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly ConcurrentDictionary<MethodBase, CodeConstants> Cache = new();
    private static readonly Lazy<HashSet<string>> ProjectAssemblies = new(FindProjectAssemblies);

    private static readonly Dictionary<short, OpCode> Instructions = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    internal Dictionary<Int128, int> Integers { get; } = [];

    internal Dictionary<double, int> Doubles { get; } = [];

    internal Dictionary<decimal, int> Decimals { get; } = [];

    internal Dictionary<string, int> Strings { get; } = [];

    // How many calls away from the test the method is that is being read.
    private int depth;

    internal int MethodCount { get; private set; }

    internal int Count => Integers.Count + Doubles.Count + Decimals.Count + Strings.Count;

    internal static CodeConstants For(MethodBase test)
    {
        return Cache.GetOrAdd(test, static test => Reachable(test));
    }

    /// <summary>Makes <paramref name="test"/> use other constants, to compare ways of finding them.</summary>
    internal static void Set(MethodBase test, CodeConstants constants)
    {
        Cache[test] = constants;
    }

    /// <summary>The constants in everything that <paramref name="test"/> can call. Those in the test itself don't count.</summary>
    internal static CodeConstants Reachable(MethodBase test)
    {
        CodeConstants constants = new();
        HashSet<MethodBase> seen = [test];
        Queue<(MethodBase Method, int Depth)> queue = new([(test, 0)]);
        HashSet<Type> types = [];
        var testClass = Outermost(test.DeclaringType!);
        while (queue.TryDequeue(out var next) && seen.Count < MaxMethods)
        {
            constants.depth = next.Depth;
            constants.Read(next.Method, collect: next.Method != test, Follow);
        }

        constants.MethodCount = seen.Count;
        return constants;

        void Follow(MethodBase target)
        {
            if (target.DeclaringType is not { } type || !IsProject(type.Assembly, test))
            {
                return;
            }

            // The fields of the test class are for the tests.
            if (types.Add(type) && Outermost(type) != testClass && type.TypeInitializer is { } initializer && seen.Add(initializer))
            {
                queue.Enqueue((initializer, constants.depth + 1));
            }

            if (seen.Add(target))
            {
                queue.Enqueue((target, constants.depth + 1));
                foreach (var implementation in target is MethodInfo { IsVirtual: true, IsFinal: false } called ? Implementations(called, test) : [])
                {
                    Follow(implementation);
                }
            }
        }
    }

    /// <summary>The constants in every method of an assembly.</summary>
    internal static CodeConstants In(Assembly assembly)
    {
        CodeConstants constants = new();
        foreach (var method in assembly.GetTypes().SelectMany(type => type.GetMethods(Declared).Concat<MethodBase>(type.GetConstructors(Declared))))
        {
            constants.MethodCount++;
            constants.Read(method, collect: true, static _ => { });
        }

        return constants;
    }

    private static IEnumerable<MethodBase> Implementations(MethodInfo called, MethodBase test)
    {
        var declaring = called.DeclaringType!;
        if (declaring.IsGenericType)
        {
            yield break;
        }

        foreach (var type in AppDomain.CurrentDomain.GetAssemblies().Where(a => IsProject(a, test)).SelectMany(a => a.GetTypes()))
        {
            if (type.IsInterface || type == declaring || type.ContainsGenericParameters || !declaring.IsAssignableFrom(type))
            {
                continue;
            }

            if (declaring.IsInterface)
            {
                var map = type.GetInterfaceMap(declaring);
                var i = Array.IndexOf(map.InterfaceMethods, called);
                if (i >= 0)
                {
                    yield return map.TargetMethods[i];
                }
            }
            else if (type.GetMethods(Declared).FirstOrDefault(m => m.IsVirtual && m.GetBaseDefinition() == called.GetBaseDefinition()) is { } overriding)
            {
                yield return overriding;
            }
        }
    }

    private static Type Outermost(Type type)
    {
        return type.DeclaringType is { } outer ? Outermost(outer) : type;
    }

    private static bool IsProject(Assembly assembly, MethodBase test)
    {
        return assembly == test.Module.Assembly || (assembly.GetName().Name is { } name && ProjectAssemblies.Value.Contains(name));
    }

    /// <summary>The build lists every project and package that the tests use in a .deps.json file.</summary>
    private static HashSet<string> FindProjectAssemblies()
    {
        HashSet<string> names = [];
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "*.deps.json"))
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(file));
            var libraries = document.RootElement.GetProperty("libraries");
            foreach (var library in document.RootElement.GetProperty("targets").EnumerateObject().SelectMany(target => target.Value.EnumerateObject()))
            {
                if (libraries.TryGetProperty(library.Name, out var about) && about.GetProperty("type").GetString() == "project"
                    && library.Value.TryGetProperty("runtime", out var files))
                {
                    names.UnionWith(files.EnumerateObject().Select(f => Path.GetFileNameWithoutExtension(f.Name)));
                }
            }
        }

        return names;
    }

    private void Read(MethodBase method, bool collect, Action<MethodBase> follow)
    {
        // An async method or an iterator has its code in a type that the compiler made.
        if (method.GetCustomAttribute<StateMachineAttribute>() is { } machine)
        {
            var moveNext = machine.StateMachineType.GetMethod("MoveNext", Declared);
            if (moveNext is not null)
            {
                Read(moveNext, collect, follow);
            }
        }

        // The numbers in a hash code are never compared with an input.
        collect &= method.Name is not ("GetHashCode" or "ComputeStringHash");
        byte[]? il;
        try
        {
            il = method.GetMethodBody()?.GetILAsByteArray();
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or FileNotFoundException)
        {
            return;
        }

        if (il is not null)
        {
            ReadInstructions(method, il, collect, follow);
        }
    }

    private void ReadInstructions(MethodBase method, byte[] il, bool collect, Action<MethodBase> follow)
    {
        var typeArguments = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        List<long> loaded = [];
        long? subtracted = null;
        for (var i = 0; i < il.Length;)
        {
            var value = il[i] == 0xFE ? unchecked((short)(0xFE00 | il[i + 1])) : il[i];
            var code = Instructions[value];
            i += code.Size;
            var isNumber = true;
            switch (code.OperandType)
            {
                case OperandType.ShortInlineI:
                    loaded.Add((sbyte)il[i++]);
                    break;
                case OperandType.InlineI:
                    loaded.Add(BitConverter.ToInt32(il, i));
                    i += 4;
                    break;
                case OperandType.InlineI8:
                    loaded.Add(BitConverter.ToInt64(il, i));
                    i += 8;
                    break;
                case OperandType.InlineNone when code.Value >= OpCodes.Ldc_I4_M1.Value && code.Value <= OpCodes.Ldc_I4_8.Value:
                    loaded.Add(code.Value - OpCodes.Ldc_I4_0.Value);
                    break;
                case OperandType.InlineR:
                    AddDouble(BitConverter.ToDouble(il, i));
                    i += 8;
                    isNumber = false;
                    break;
                case OperandType.ShortInlineR:
                    AddDouble(BitConverter.ToSingle(il, i));
                    i += 4;
                    isNumber = false;
                    break;
                case OperandType.InlineString:
                    AddString(method.Module.ResolveString(BitConverter.ToInt32(il, i)));
                    i += 4;
                    isNumber = false;
                    break;
                case OperandType.InlineSwitch:
                    var count = BitConverter.ToInt32(il, i);
                    for (var target = 0; target < count && subtracted is { } first; target++)
                    {
                        AddInteger(first + target);
                    }

                    i += 4 + (4 * count);
                    isNumber = false;
                    break;
                case OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineField:
                    var token = BitConverter.ToInt32(il, i);
                    i += 4;
                    var member = Resolve(token);
                    if (member is ConstructorInfo { DeclaringType: { } created } && created == typeof(decimal))
                    {
                        AddDecimal(loaded);
                        loaded.Clear();
                    }

                    if (member is MethodBase called)
                    {
                        follow(called);
                    }
                    else if (member is FieldInfo { IsStatic: true, DeclaringType: { TypeInitializer: { } initializer } owner } && Outermost(owner) != Outermost(method.DeclaringType!))
                    {
                        follow(initializer);
                    }

                    isNumber = false;
                    break;
                default:
                    i += code.OperandType switch
                    {
                        OperandType.InlineNone => 0,
                        OperandType.ShortInlineBrTarget or OperandType.ShortInlineVar => 1,
                        OperandType.InlineVar => 2,
                        _ => 4,
                    };
                    // A long or ulong constant that fits an int is loaded as one and then converted.
                    isNumber = code == OpCodes.Conv_I8 || code == OpCodes.Conv_U8;
                    break;
            }

            if (!isNumber)
            {
                // A switch from 400 to 409 subtracts 400 first.
                subtracted = code == OpCodes.Sub && loaded.Count > 0 ? loaded[^1] : code.OperandType == OperandType.InlineNone ? subtracted : null;
                loaded.ForEach(AddInteger);
                loaded.Clear();
            }
        }

        MemberInfo? Resolve(int token)
        {
            try
            {
                return method.Module.ResolveMember(token, typeArguments, methodArguments);
            }
            catch (Exception ex) when (ex is ArgumentException or TypeLoadException or FileNotFoundException or BadImageFormatException)
            {
                return null;
            }
        }

        // Strategies try these numbers often already.
        void AddInteger(long number)
        {
            if (collect && number is < -2 or > 2)
            {
                Integers.TryAdd(number, depth);
            }
        }

        void AddDouble(double number)
        {
            if (collect && double.IsFinite(number) && number != 0)
            {
                Doubles.TryAdd(number, depth);
            }
        }

        void AddString(string text)
        {
            if (collect && !string.IsNullOrWhiteSpace(text))
            {
                Strings.TryAdd(text, depth);
            }
        }

        void AddDecimal(List<long> parts)
        {
            if (collect && parts.Count == 1)
            {
                Decimals.TryAdd(parts[0], depth);
            }
            else if (collect && parts.Count == 5)
            {
                Decimals.TryAdd(new((int)parts[0], (int)parts[1], (int)parts[2], parts[3] != 0, (byte)parts[4]), depth);
            }
        }
    }

    public override string ToString()
    {
        StringBuilder text = new();
        text.AppendJoin(", ", Integers.Keys.Order()).Append(" | ").AppendJoin(", ", Doubles.Keys.Order()).Append(" | ").AppendJoin(", ", Decimals.Keys.Order());
        return text.Append(" | ").AppendJoin(", ", Strings.Keys.Order(StringComparer.Ordinal).Select(s => $"\"{s}\"")).ToString();
    }
}