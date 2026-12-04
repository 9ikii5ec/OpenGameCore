using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using OpenGameCore;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

internal static class ReleaseContractCheck
{
    private const BindingFlags PublicMembers =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    internal static void Verify(Version version)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic &&
                PackageInfo.FindForAssembly(assembly)?.name.StartsWith("com.opengamecore.", StringComparison.Ordinal) == true)
            .ToHashSet();
        var registry = new RuleRegistry();
        foreach (Type provider in TypeCache.GetTypesDerivedFrom<IRuleBlockProvider>())
        {
            if (assemblies.Contains(provider.Assembly) && !provider.IsAbstract
                && !provider.ContainsGenericParameters && provider.GetConstructor(Type.EmptyTypes) != null)
                ((IRuleBlockProvider)Activator.CreateInstance(provider)).Register(registry);
        }

        string output = Environment.GetEnvironmentVariable("OGC_CHECK_CONTRACT_OUTPUT");
        string baseline = Environment.GetEnvironmentVariable("OGC_CHECK_CONTRACT_BASELINE");
        string[] api = assemblies.SelectMany(ApiEntries).OrderBy(entry => entry, StringComparer.Ordinal).ToArray();
        string[] blocks = registry.Blocks.Select(BlockEntry).OrderBy(entry => entry, StringComparer.Ordinal).ToArray();
        File.WriteAllLines(Path.Combine(output, "public-api.txt"), api);
        File.WriteAllLines(Path.Combine(output, "rule-blocks.txt"), blocks);

        if (version.Major >= 1)
        {
            RequireBaseline(Path.Combine(baseline, "public-api.txt"), api);
            RequireBaseline(Path.Combine(baseline, "rule-blocks.txt"), blocks);
            VerifyRegisteredParameters();
            Debug.Log($"OGC_COMPAT_CONTRACT_PASS: {api.Length} API entries and {blocks.Length} rule blocks.");
        }
        else
        {
            Debug.Log($"OGC_COMPAT_CONTRACT_CAPTURE: {api.Length} API entries and {blocks.Length} rule blocks.");
        }
    }

    private static void VerifyRegisteredParameters()
    {
        var registry = new RuleRegistry();
        RuleParameter[] declared = { new RuleParameter("Count", VariableValue.From(1)) };
        registry.RegisterAction("release-check.parameters", "Compatibility check", (_, _) => true, declared);
        declared[0] = new RuleParameter("Changed after registration", VariableValue.From(false));
        if (!registry.TryGet("release-check.parameters", RuleBlockKind.Action, out var block)
            || block.Parameters[0].Label != "Count" || block.Parameters[0].Kind != VariableKind.Integer)
            throw new InvalidOperationException("The caller's parameter array changed a registered block.");
    }

    private static void RequireBaseline(string path, string[] actual)
    {
        string[] expected = File.ReadAllLines(path);
        if (expected.Length == 0)
            throw new InvalidOperationException($"Contract baseline '{path}' is empty.");
        string[] missing = expected.Except(actual, StringComparer.Ordinal).ToArray();
        if (missing.Length != 0)
            throw new InvalidOperationException($"Changes to stable contracts in {Path.GetFileName(path)}:\n{string.Join("\n", missing)}");
    }

    private static IEnumerable<string> ApiEntries(Assembly assembly)
    {
        string assemblyName = assembly.GetName().Name;
        yield return $"assembly {assemblyName}";
        foreach (Type type in assembly.GetExportedTypes())
        {
            string owner = $"{assemblyName} | {TypeName(type)}";
            string baseType = type.IsEnum ? TypeName(type.GetEnumUnderlyingType())
                : type.BaseType == null ? "" : TypeName(type.BaseType);
            var inheritedInterfaces = type.BaseType?.GetInterfaces() ?? Type.EmptyTypes;
            string interfaces = string.Join(", ", type.GetInterfaces().Except(inheritedInterfaces)
                .Select(TypeName).OrderBy(name => name, StringComparer.Ordinal));
            yield return $"{owner} | {TypeKind(type)}; base={baseType}; interfaces={interfaces}";

            foreach (ConstructorInfo constructor in type.GetConstructors(PublicMembers))
                yield return $"{owner} | constructor({Parameters(constructor.GetParameters())})";

            foreach (FieldInfo field in type.GetFields(PublicMembers))
            {
                if (field.IsLiteral)
                    yield return $"{owner} | const {TypeName(field.FieldType)} {field.Name} = {Literal(field.GetRawConstantValue())}";
                else
                    yield return $"{owner} | {Modifiers(field.IsStatic, field.IsInitOnly)}field {TypeName(field.FieldType)} {field.Name}";
            }

            foreach (PropertyInfo property in type.GetProperties(PublicMembers))
            {
                var accessor = property.GetGetMethod() ?? property.GetSetMethod();
                string access = (property.GetGetMethod() != null ? "get; " : "") + (property.GetSetMethod() != null ? "set;" : "");
                var index = property.GetIndexParameters();
                string suffix = index.Length == 0 ? "" : $"[{Parameters(index)}]";
                yield return $"{owner} | {Modifiers(accessor.IsStatic)}property {TypeName(property.PropertyType)} {property.Name}{suffix} {{ {access.TrimEnd()} }}";
            }

            foreach (EventInfo signal in type.GetEvents(PublicMembers))
                yield return $"{owner} | {Modifiers(signal.GetAddMethod().IsStatic)}event {TypeName(signal.EventHandlerType)} {signal.Name}";

            foreach (MethodInfo method in type.GetMethods(PublicMembers))
            {
                if (method.IsSpecialName && !method.Name.StartsWith("op_", StringComparison.Ordinal))
                    continue;
                string generic = method.IsGenericMethod ? $"<{string.Join(", ", method.GetGenericArguments().Select(TypeName))}>" : "";
                yield return $"{owner} | {Modifiers(method.IsStatic)}method {TypeName(method.ReturnType)} {method.Name}{generic}({Parameters(method.GetParameters())})";
            }
        }
    }

    private static string TypeKind(Type type)
    {
        if (type.IsEnum) return "enum";
        if (type.IsInterface) return "interface";
        if (type.IsValueType) return "struct";
        if (type.IsAbstract && type.IsSealed) return "static class";
        if (type.IsAbstract) return "abstract class";
        return type.IsSealed ? "sealed class" : "class";
    }

    private static string TypeName(Type type)
    {
        if (type.IsArray)
            return TypeName(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        if (type.IsByRef)
            return TypeName(type.GetElementType()) + "&";
        if (!type.IsGenericType)
            return type.FullName ?? type.Name;

        return type.GetGenericTypeDefinition().FullName.Split('`')[0]
            + "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">";
    }

    private static string Parameters(IEnumerable<ParameterInfo> parameters) => string.Join(", ", parameters.Select(parameter =>
    {
        Type type = parameter.ParameterType;
        string prefix = "";
        if (type.IsByRef)
        {
            prefix = parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ";
            type = type.GetElementType();
        }
        else if (parameter.IsDefined(typeof(ParamArrayAttribute), inherit: false))
        {
            prefix = "params ";
        }

        string optional = parameter.HasDefaultValue ? $" = {Literal(parameter.DefaultValue)}" : "";
        return $"{prefix}{TypeName(type)} {parameter.Name}{optional}";
    }));

    private static string Modifiers(bool isStatic, bool isReadOnly = false) =>
        (isStatic ? "static " : "") + (isReadOnly ? "readonly " : "");

    private static string Literal(object value) => value switch
    {
        null => "null",
        bool boolean => boolean ? "true" : "false",
        string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    private static string BlockEntry(RuleBlockDefinition block) =>
        $"{block.Id} | {block.Kind} | {string.Join("; ", block.Parameters.Select(ParameterEntry))}".TrimEnd();

    private static string ParameterEntry(RuleParameter parameter)
    {
        VariableValue value = parameter.DefaultValue;
        object scalar = value.Kind switch
        {
            VariableKind.Boolean => value.Boolean,
            VariableKind.Integer => value.Integer,
            VariableKind.Float => value.Float,
            VariableKind.String => value.Text,
            _ => throw new InvalidOperationException($"Unexpected variable kind {value.Kind}.")
        };
        return $"{parameter.Label}: {parameter.Kind?.ToString() ?? "Any"} ({value.Kind} default {Literal(scalar)})";
    }
}
