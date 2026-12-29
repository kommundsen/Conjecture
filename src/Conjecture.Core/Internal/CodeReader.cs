// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Conjecture.Internal;

/// <summary>
/// Finds constants in compiled code. Starts at a test and follows each call into the projects of the solution, but not into
/// packages or .NET itself. The constants of the test don't count, because the test is not what can be wrong.
/// </summary>
[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Code that was trimmed has no constants to find.")]
[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Code that was trimmed has no constants to find.")]
[UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Code that was trimmed has no constants to find.")]
[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Code that was trimmed has no constants to find.")]
internal sealed class CodeReader
{
    // Takes about a tenth of a second.
    private const int DefaultMaxMethods = 5000;

    // The compiler adds this method for a switch on many strings.
    private const string StringHash = "ComputeStringHash";

    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    // The names of the projects that a test assembly uses, by its folder.
    private static readonly ConcurrentDictionary<string, HashSet<string>> ProjectNames = [];

    private static readonly Dictionary<short, OpCode> Instructions = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    private static readonly HashSet<Type> ComputedTypes =
        [typeof(decimal), typeof(DateTime), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan)];

    private readonly CodeConstants constants = new();
    private readonly MemberInfo test;
    private readonly Type testClass;
    private readonly string testName;
    private readonly int maxMethods;
    private readonly Func<Assembly, bool> isProject;
    private readonly Lazy<Type[]> projectTypes;
    private readonly HashSet<MethodBase> seen = [];
    private readonly HashSet<Type> seenTypes = [];
    private readonly Queue<(MethodBase Method, int Depth, bool Counts)> queue = [];

    // The method that is being read.
    private int depth;
    private bool counts;

    private CodeReader(MemberInfo test, Func<Assembly, bool>? isProject, int maxMethods)
    {
        this.test = test;
        this.maxMethods = maxMethods;
        var assembly = test.Module.Assembly;
        this.isProject = isProject ?? IsProject;
        projectTypes = new(() => [.. LoadProjects(assembly).SelectMany(GetTypes)]);
        testClass = Outermost(test as Type ?? test.DeclaringType!);

        // A lambda or local function has the name of its method between brackets.
        testName = test.Name.StartsWith('<') ? test.Name[1..test.Name.IndexOf('>')] : test.Name;
        if (test is Type machine)
        {
            foreach (var method in Members(machine))
            {
                Add(method, 0, counts: false);
            }
        }
        else
        {
            var isTest = test.Name.StartsWith('<') || test.GetCustomAttributes().Any(attribute => attribute is IPropertyTest);
            Add((MethodBase)test, 0, counts: !isTest);
        }

        bool IsProject(Assembly candidate)
        {
            return candidate == assembly
                || (candidate.GetName().Name is { } name && ProjectNames.GetOrAdd(FolderOf(assembly), FindProjectNames).Contains(name));
        }
    }

    /// <summary>Reads the code that <paramref name="test"/> can reach. The test is a method or a state machine type.</summary>
    /// <param name="test">Where to start.</param>
    /// <param name="isProject">Tells which assemblies to read. By default, the one of the test and the projects it uses.</param>
    /// <param name="maxMethods">How many methods to read at most.</param>
    internal static CodeConstants Read(MemberInfo test, Func<Assembly, bool>? isProject = null, int maxMethods = DefaultMaxMethods)
    {
        try
        {
            CodeReader reader = new(test, isProject, maxMethods);
            reader.ReadQueue();
            return reader.constants;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A test must not fail because its code can't be read, which can happen with code made at run time.
            return new();
        }
    }

    private static IEnumerable<MethodBase> Members(Type type)
    {
        return type.GetMethods(Declared).Concat<MethodBase>(type.GetConstructors(Declared));
    }

    private static Type Outermost(Type type)
    {
        return type.DeclaringType is { } outer ? Outermost(outer) : type;
    }

    /// <summary>Every project that the test uses, loaded or not, so that the constants don't depend on which tests ran before.</summary>
    private List<Assembly> LoadProjects(Assembly test)
    {
        List<Assembly> projects = [test];
        for (var i = 0; i < projects.Count; i++)
        {
            foreach (var name in projects[i].GetReferencedAssemblies().OrderBy(name => name.Name, StringComparer.Ordinal))
            {
                if (Try(() => Assembly.Load(name)) is { } assembly && isProject(assembly) && !projects.Contains(assembly))
                {
                    projects.Add(assembly);
                }
            }
        }

        return projects;
    }

    private static Type[] GetTypes(Assembly assembly)
    {
        return Try(assembly.GetTypes) ?? [];
    }

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "Falls back to the folder of the app.")]
    private static string FolderOf(Assembly assembly)
    {
        return Path.GetDirectoryName(assembly.Location) is { Length: > 0 } folder ? folder : AppContext.BaseDirectory;
    }

    /// <summary>The build lists every project and package that the tests use in a .deps.json file.</summary>
    private static HashSet<string> FindProjectNames(string folder)
    {
        HashSet<string> names = [];
        foreach (var file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.deps.json") : [])
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(file));
            var libraries = document.RootElement.GetProperty("libraries");
            foreach (var library in document.RootElement.GetProperty("targets").EnumerateObject().SelectMany(target => target.Value.EnumerateObject()))
            {
                if (libraries.TryGetProperty(library.Name, out var about)
                    && about.GetProperty("type").GetString() == "project"
                    && library.Value.TryGetProperty("runtime", out var files))
                {
                    names.UnionWith(files.EnumerateObject().Select(f => Path.GetFileNameWithoutExtension(f.Name)));
                }
            }
        }

        // They are projects in the solution of Conjecture itself.
        names.ExceptWith(FailureOrigin.ConjectureAssemblies);
        return names;
    }

    /// <summary>Returns <see langword="null"/> when code refers to an assembly or member that isn't there.</summary>
    private static T? Try<T>(Func<T> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or IOException
            or TypeLoadException or ReflectionTypeLoadException or BadImageFormatException or MissingMemberException)
        {
            return null;
        }
    }

    private void ReadQueue()
    {
        while (queue.TryDequeue(out var next))
        {
            (var method, depth, counts) = next;
            ReadMethod(method);
        }
    }

    /// <summary>Returns <see langword="false"/> if the method was added before, or if there are too many.</summary>
    private bool Add(MethodBase method, int methodDepth, bool counts)
    {
        if (seen.Count >= maxMethods || !seen.Add(method))
        {
            return false;
        }

        queue.Enqueue((method, methodDepth, counts));
        return true;
    }

    private void Follow(MethodBase target)
    {
        // A call to a package can still create one of the solution's types, such as a service.
        foreach (var argument in target.IsGenericMethod ? target.GetGenericArguments() : [])
        {
            if (!argument.IsGenericParameter && isProject(argument.Assembly))
            {
                foreach (var constructor in argument.GetConstructors(Declared).Where(c => !c.IsStatic))
                {
                    Follow(constructor);
                }
            }
        }

        if (target.DeclaringType is not { } type || !isProject(type.Assembly))
        {
            return;
        }

        // A lambda in the test is part of the test.
        var isTest = IsPartOfTest(target, type);
        if (!Add(target, depth + 1, counts: !isTest))
        {
            // Following it anyway could go on forever, because a default method of an interface implements itself.
            return;
        }

        FollowInitializer(type);
        if (target is ConstructorInfo && seenTypes.Add(type))
        {
            foreach (var method in CalledByOthers(type))
            {
                Add(method, depth + 1, counts: !isTest);
            }
        }
        else if (target is MethodInfo { IsVirtual: true, IsFinal: false } called)
        {
            foreach (var method in Implementations(called))
            {
                Follow(method);
            }
        }
    }

    private bool IsPartOfTest(MethodBase target, Type type)
    {
        if (test is Type machine)
        {
            return type == machine || (type.DeclaringType is { } outer && IsPartOfTest(target, outer));
        }

        return Outermost(type) == testClass && target.Name.StartsWith($"<{testName}>", StringComparison.Ordinal);
    }

    private void FollowInitializer(Type type)
    {
        // The static fields of the test class are for all of its tests.
        if (type.TypeInitializer is { } initializer && Outermost(type) != testClass && isProject(type.Assembly))
        {
            Add(initializer, depth + 1, counts: true);
        }
    }

    /// <summary>Methods that a package or .NET can call, such as those of a comparer or a state machine.</summary>
    private IEnumerable<MethodBase> CalledByOthers(Type type)
    {
        var overrides = type.GetMethods(Declared)
            .Where(method => method.IsVirtual && method.GetBaseDefinition().DeclaringType is { } origin && origin != type && !isProject(origin.Assembly));
        var implementations = type.ContainsGenericParameters
            ? []
            : type.GetInterfaces().Where(contract => !isProject(contract.Assembly))
                .SelectMany(contract => Try(() => type.GetInterfaceMap(contract).TargetMethods) ?? []);
        return overrides.Concat(implementations).Where(method => method.DeclaringType is { } declaring && isProject(declaring.Assembly));
    }

    private IEnumerable<MethodBase> Implementations(MethodInfo called)
    {
        var declaring = called.DeclaringType!;
        foreach (var type in projectTypes.Value)
        {
            if (type.IsInterface || type == declaring || type.ContainsGenericParameters || !declaring.IsAssignableFrom(type))
            {
                continue;
            }

            var method = declaring.IsInterface
                ? FindInMap(type)
                : type.GetMethods(Declared).FirstOrDefault(m => m.IsVirtual && m.GetBaseDefinition() == called.GetBaseDefinition());
            if (method is not null)
            {
                yield return method;
            }
        }

        MethodInfo? FindInMap(Type type)
        {
            var definition = called.IsGenericMethod ? called.GetGenericMethodDefinition() : called;
            return Try(() =>
            {
                var map = type.GetInterfaceMap(declaring);
                var i = Array.IndexOf(map.InterfaceMethods, definition);
                return i >= 0 ? map.TargetMethods[i] : null!;
            });
        }
    }

    private void ReadMethod(MethodBase method)
    {
        // An async method or an iterator has its code in a type that the compiler made.
        if (method.GetCustomAttribute<StateMachineAttribute>() is { } machine && machine.StateMachineType.GetMethod("MoveNext", Declared) is { } moveNext)
        {
            ReadMethod(moveNext);
        }

        // The numbers in a hash code are never compared with an input.
        counts &= method.Name is not (nameof(GetHashCode) or StringHash);
        if (Try(() => method.GetMethodBody()?.GetILAsByteArray()!) is { } il)
        {
            new BodyReader(this, method, il).Read();
        }
    }

    /// <summary>Reads the instructions of one method.</summary>
    private sealed class BodyReader(CodeReader reader, MethodBase method, byte[] il)
    {
        private readonly Type[]? typeArguments = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        private readonly Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;

        // Constants that nothing was done with yet: long, double or string.
        private readonly List<object> loaded = [];
        private long? subtracted;
        private bool comparesHashes;

        internal void Read()
        {
            for (var i = 0; i < il.Length;)
            {
                var code = Instructions[il[i] == 0xFE ? unchecked((short)(0xFE00 | il[i + 1])) : il[i]];
                i += code.Size;
                ReadInstruction(code, i);
                i += OperandSize(code, i);
            }

            AddLoaded();
        }

        private int OperandSize(OpCode code, int start)
        {
            return code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, start)),
                _ => 4,
            };
        }

        private void ReadInstruction(OpCode code, int start)
        {
            switch (code.OperandType)
            {
                case OperandType.ShortInlineI when code == OpCodes.Ldc_I4_S:
                    loaded.Add((long)(sbyte)il[start]);
                    break;
                case OperandType.InlineI:
                    loaded.Add((long)BitConverter.ToInt32(il, start));
                    break;
                case OperandType.InlineI8:
                    loaded.Add(BitConverter.ToInt64(il, start));
                    break;
                case OperandType.InlineNone when code.Value >= OpCodes.Ldc_I4_M1.Value && code.Value <= OpCodes.Ldc_I4_8.Value:
                    loaded.Add((long)(code.Value - OpCodes.Ldc_I4_0.Value));
                    break;
                case OperandType.InlineNone when code == OpCodes.Conv_I8 || code == OpCodes.Conv_U8 || code == OpCodes.Conv_R8:
                    // A constant of type long that fits an int is loaded as one, and then converted.
                    break;
                case OperandType.InlineR:
                    loaded.Add(BitConverter.ToDouble(il, start));
                    break;
                case OperandType.ShortInlineR:
                    loaded.Add((double)BitConverter.ToSingle(il, start));
                    break;
                case OperandType.InlineString:
                    loaded.Add(method.Module.ResolveString(BitConverter.ToInt32(il, start)));
                    break;
                case OperandType.InlineSwitch:
                    AddLoaded();
                    for (var i = 0; subtracted is { } first && i < BitConverter.ToInt32(il, start); i++)
                    {
                        AddInteger(first + i);
                    }

                    break;
                case OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineField:
                    var token = BitConverter.ToInt32(il, start);
                    ReadMember(Try(() => method.Module.ResolveMember(token, typeArguments, methodArguments)!));
                    subtracted = null;
                    break;
                default:
                    // A switch from 400 to 409 subtracts 400 first.
                    subtracted = code == OpCodes.Sub && loaded is [.., long number] ? number
                        : code.FlowControl == FlowControl.Next ? subtracted
                        : null;
                    AddLoaded();
                    break;
            }
        }

        private void ReadMember(MemberInfo? member)
        {
            if (member is MethodBase called)
            {
                if (IsForMessage(called))
                {
                    RemoveArguments(called);
                }
                else if (Compute(called) is { } value)
                {
                    RemoveArguments(called);
                    Add(value);
                }

                // A switch on many strings compares hash codes before it compares the strings.
                comparesHashes |= called.Name == StringHash;
                AddLoaded();
                reader.Follow(called);
                return;
            }

            AddLoaded();
            if (member is FieldInfo { IsStatic: true, DeclaringType: { } owner })
            {
                reader.FollowInitializer(owner);
            }
        }

        private void RemoveArguments(MethodBase called)
        {
            var count = Math.Min(called.GetParameters().Length, loaded.Count);
            loaded.RemoveRange(loaded.Count - count, count);
        }

        private static bool IsForMessage(MethodBase called)
        {
            return called.DeclaringType is { } type
                && (type.IsAssignableTo(typeof(Exception)) || type == typeof(DefaultInterpolatedStringHandler));
        }

        /// <summary>The value of a call such as <c>new DateTime(2024, 2, 29)</c>, when all of its arguments are constants.</summary>
        private object? Compute(MethodBase called)
        {
            var isFactory = called is ConstructorInfo or MethodInfo { IsStatic: true, IsGenericMethod: false, Name: "op_Implicit" }
                || (called is MethodInfo { IsStatic: true } && called.Name.StartsWith("From", StringComparison.Ordinal));
            var parameters = called.GetParameters();
            if (!isFactory || called.DeclaringType is not { } type || !ComputedTypes.Contains(type)
                || (called is MethodInfo { ReturnType: { } result } && result != type)
                || parameters.Length == 0 || parameters.Length > loaded.Count)
            {
                return null;
            }

            try
            {
                object[] arguments = [.. loaded.TakeLast(parameters.Length).Zip(parameters, (value, parameter) => Convert(value, parameter.ParameterType))];
                return called is ConstructorInfo constructor ? constructor.Invoke(arguments) : called.Invoke(null, arguments);
            }
            catch (Exception ex) when (ex is TargetInvocationException or ArgumentException or InvalidCastException or FormatException or OverflowException)
            {
                return null;
            }

            static object Convert(object value, Type type)
            {
                return type.IsEnum ? Enum.ToObject(type, value) : System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
            }
        }

        private void AddLoaded()
        {
            loaded.ForEach(Add);
            loaded.Clear();
        }

        private void Add(object value)
        {
            if (!reader.counts)
            {
                return;
            }

            var constants = reader.constants;
            var depth = reader.depth;
            switch (value)
            {
                case long number:
                    AddInteger(number);
                    break;
                case double number when double.IsFinite(number) && number != 0:
                    constants.Doubles.TryAdd(number, depth);
                    break;
                case decimal number:
                    constants.Decimals.TryAdd(number, depth);
                    break;
                case string text when text.Length > 0:
                    constants.Strings.TryAdd(text, depth);
                    break;
                case DateTime moment:
                    constants.Moments.TryAdd(moment.Ticks, depth);
                    break;
                case DateOnly day:
                    constants.Moments.TryAdd(day.DayNumber * TimeSpan.TicksPerDay, depth);
                    break;
                case TimeSpan duration:
                    constants.Durations.TryAdd(duration.Ticks, depth);
                    break;
                case TimeOnly time:
                    constants.TimesOfDay.TryAdd(time.Ticks, depth);
                    break;
            }
        }

        private void AddInteger(long number)
        {
            // Strategies try the smallest numbers often already.
            if (reader.counts && !comparesHashes && number is < -2 or > 2)
            {
                reader.constants.Integers.TryAdd(number, reader.depth);
            }
        }
    }
}