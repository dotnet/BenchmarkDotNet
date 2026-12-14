using BenchmarkDotNet.Code;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Parameters;
using BenchmarkDotNet.Running;
using JetBrains.Annotations;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace BenchmarkDotNet.Exporters
{
    public static class FullNameProvider
    {
        private static readonly IReadOnlyDictionary<Type, string> Aliases = new Dictionary<Type, string>
        {
            { typeof(byte), "byte" },
            { typeof(sbyte), "sbyte" },
            { typeof(short), "short" },
            { typeof(ushort), "ushort" },
            { typeof(int), "int" },
            { typeof(uint), "uint" },
            { typeof(long), "long" },
            { typeof(ulong), "ulong" },
            { typeof(float), "float" },
            { typeof(double), "double" },
            { typeof(decimal), "decimal" },
            { typeof(object), "object" },
            { typeof(bool), "bool" },
            { typeof(char), "char" },
            { typeof(string), "string" },
            { typeof(byte?), "byte?" },
            { typeof(sbyte?), "sbyte?" },
            { typeof(short?), "short?" },
            { typeof(ushort?), "ushort?" },
            { typeof(int?), "int?" },
            { typeof(uint?), "uint?" },
            { typeof(long?), "long?" },
            { typeof(ulong?), "ulong?" },
            { typeof(float?), "float?" },
            { typeof(double?), "double?" },
            { typeof(decimal?), "decimal?" },
            { typeof(bool?), "bool?" },
            { typeof(char?), "char?" }
        };

        [PublicAPI("used by the dotnet/performance repository")]
        public static string GetBenchmarkName(BenchmarkCase benchmarkCase)
        {
            var type = benchmarkCase.Descriptor.Type;

            // we can't just use type.FullName because we need sth different for generics (it reports SimpleGeneric`1[[System.Int32, mscorlib, Version=4.0.0.0)
            var name = new StringBuilder();

            if (type.Namespace.IsNotBlank())
                name.Append(type.Namespace).Append('.');

            name.Append(GetNestedTypes(type));

            name.Append(GetTypeName(type)).Append('.');

            name.Append(GetMethodName(benchmarkCase));

            return name.ToString();
        }

        private static string GetNestedTypes(Type type)
        {
            if (!type.IsNested || type.DeclaringType == null)
                return string.Empty;

            var genericArguments = new Stack<Type>(type.GetGenericArguments());
            if (TryGetOwnGenericArity(type, out _, out int ownArity) && ownArity <= genericArguments.Count)
            {
                for (int i = 0; i < ownArity; i++)
                    genericArguments.Pop();
            }

            string nestedTypes = "";
            Type child = type, parent = type.DeclaringType;
            while (child.IsNested && parent != null)
            {
                nestedTypes = FormatNestedTypeName(parent, genericArguments) + "+" + nestedTypes;

                child = parent;
                parent = parent.DeclaringType!;
            }

            return nestedTypes;
        }

        private static string FormatNestedTypeName(Type type, Stack<Type> genericArguments)
        {
            if (!TryGetOwnGenericArity(type, out string mainName, out int arity) || arity > genericArguments.Count)
                return type.Name;

            var typeParameters = Enumerable
                .Range(0, arity)
                .Select(_ => genericArguments.Pop())
                .Reverse();
            string args = string.Join(", ", typeParameters.Select(GetTypeName));

            return $"{mainName}<{args}>";
        }

        private static bool TryGetOwnGenericArity(Type type, out string mainName, out int arity)
        {
            int backtickIndex = type.Name.IndexOf('`');
            if (backtickIndex >= 0
                && int.TryParse(type.Name.Substring(backtickIndex + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out arity)
                && arity > 0)
            {
                mainName = type.Name.Substring(0, backtickIndex);
                return true;
            }

            mainName = type.Name;
            arity = 0;
            return false;
        }

        internal static string GetTypeName(Type type)
        {
            if (!type.IsGenericType || !TryGetOwnGenericArity(type, out string mainName, out int arity))
                return type.Name;

            Type[] allArgs = type.GetGenericArguments();
            if (arity > allArgs.Length)
                return type.Name;

            string args = string.Join(", ", allArgs.Skip(allArgs.Length - arity).Select(GetTypeName));

            return $"{mainName}<{args}>";
        }

        internal static string GetMethodName(BenchmarkCase benchmarkCase)
        {
            var name = new StringBuilder(benchmarkCase.Descriptor.WorkloadMethod.Name);

            if (benchmarkCase.HasParameters)
                name.Append(GetBenchmarkParameters(benchmarkCase.Descriptor.WorkloadMethod, benchmarkCase.Parameters));

            return name.ToString();
        }

        private static string GetBenchmarkParameters(MethodInfo method, ParameterInstances benchmarkParameters)
        {
            var methodArguments = method.GetParameters();
            var benchmarkParams = benchmarkParameters.Items.Where(parameter => !parameter.IsArgument).ToArray();
            var parametersBuilder = new StringBuilder(methodArguments.Length * 20).Append('(');

            for (int i = 0; i < methodArguments.Length; i++)
            {
                if (i > 0)
                    parametersBuilder.Append(", ");

                parametersBuilder.Append(methodArguments[i].Name).Append(':').Append(' ');
                parametersBuilder.Append(GetArgument(benchmarkParameters.GetArgument(methodArguments[i].Name!).Value, methodArguments[i].ParameterType));
            }

            for (int i = 0; i < benchmarkParams.Length; i++)
            {
                var parameter = benchmarkParams[i];

                if (methodArguments.Length > 0 || i > 0)
                    parametersBuilder.Append(", ");

                parametersBuilder.Append(parameter.Name).Append(':').Append(' ');
                parametersBuilder.Append(GetArgument(parameter.Value, parameter.Definition.ParameterType));
            }

            return parametersBuilder.Append(')').ToString();
        }

        private static string GetArgument(object? argumentValue, Type? argumentType)
        {
            switch (argumentValue)
            {
                case null:
                    return "null";
                case object[] array when array.Length == 1:
                    return GetArgument(array[0], argumentType);
                case string text:
                    return text.EscapeSpecialCharacters(true);
                case char character:
                    return character.EscapeSpecialCharacter(true);
                case DateTime time:
                    return time.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss.fffffffK");
                case Type type:
                    return $"typeof({GetTypeArgumentName(type)})";
            }

            if (argumentType != null && argumentType.IsArray)
                return GetArray((IEnumerable) argumentValue);

            return argumentValue.ToString()!;
        }

        // it's not generic so I can't simply use .Skip and all other LINQ goodness
        private static string GetArray(IEnumerable collection)
        {
            var buffer = new StringBuilder().Append('[');

            int index = 0;
            foreach (var item in collection)
            {
                if (index > 0)
                    buffer.Append(", ");

                if (index > 4)
                {
                    buffer.Append("..."); // [0, 1, 2, 3, 4, ...]
                    break;
                }

                buffer.Append(GetArgument(item, item?.GetType()));

                ++index;
            }

            buffer.Append(']');

            return buffer.ToString();
        }

        private static string GetTypeArgumentName(Type type)
        {
            if (Aliases.TryGetValue(type, out var alias))
                return alias;

            if (type.IsNullable())
                return $"{GetTypeArgumentName(Nullable.GetUnderlyingType(type)!)}?";

            string typeName = GetNestedTypes(type) + GetTypeName(type);
            if (type.Namespace.IsNotBlank())
                return $"{type.Namespace}.{typeName}";

            return typeName;
        }
    }
}
