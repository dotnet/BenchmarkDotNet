using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Running;
using System.ComponentModel;

namespace BenchmarkDotNet.Tests
{
    public class FullNameProviderTests
    {
        private void AssertBenchmarkName<T>(string expectedBenchmarkName)
        {
            var benchmark = BenchmarkConverter.TypeToBenchmarks(typeof(T)).BenchmarksCases.Single();

            Assert.Equal(expectedBenchmarkName, FullNameProvider.GetBenchmarkName(benchmark));
        }

        [Fact]
        public void MethodsWithoutArgumentsAreSupported()
            => AssertBenchmarkName<SimplestCase>("BenchmarkDotNet.Tests.SimplestCase.Method");

        [Fact]
        public void NestedTypesAreSupported()
        {
            AssertBenchmarkName<Level0.Level1>("BenchmarkDotNet.Tests.Level0+Level1.Method"); // '+' is used for nested types
            AssertBenchmarkName<Level0.Level1.Level2>("BenchmarkDotNet.Tests.Level0+Level1+Level2.Method"); // '+' is used for nested types
        }

        [Fact]
        public void IntegerArgumentsAreSupported()
            => AssertBenchmarkName<SingleIntArgument>("BenchmarkDotNet.Tests.SingleIntArgument.Method(arg: 1)");

        [Fact]
        public void CharacterArgumentsAreSupported()
            => AssertBenchmarkName<SingleCharArgument>("BenchmarkDotNet.Tests.SingleCharArgument.Method(arg: 'c')");

        [Fact]
        public void NullArgumentsAreSupported()
            => AssertBenchmarkName<SingleNullArgument>("BenchmarkDotNet.Tests.SingleNullArgument.Method(arg: null)"); // null is just a null (not "null")

        [Fact]
        public void EnumArgumentsAreSupported()
            => AssertBenchmarkName<SingleEnumArgument>("BenchmarkDotNet.Tests.SingleEnumArgument.Method(arg: Read)"); // no enum type name, just value

        [Fact]
        public void MultipleArgumentsAreSupported()
            => AssertBenchmarkName<FewStringArguments>("BenchmarkDotNet.Tests.FewStringArguments.Method(arg1: \"a\", arg2: \"b\", arg3: \"c\", arg4: \"d\")");

        [Fact]
        public void DateTimeArgumentsAreSupported()
            => AssertBenchmarkName<SingleDateTimeArgument>("BenchmarkDotNet.Tests.SingleDateTimeArgument.Method(arg: 9999-12-31T23:59:59.9999999)");

        [Fact]
        public void GuidArgumentsAreSupported()
            => AssertBenchmarkName<SingleGuidArgument>("BenchmarkDotNet.Tests.SingleGuidArgument.Method(arg: 00000000-0000-0000-0000-000000000000)");

        [Fact]
        public void GenericArgumentsAreSupported()
            => AssertBenchmarkName<SimpleGeneric<int>>("BenchmarkDotNet.Tests.SimpleGeneric<Int32>.Method");

        [Fact]
        public void ArraysAreSupported()
            => AssertBenchmarkName<WithArray>("BenchmarkDotNet.Tests.WithArray.Method(array: [1, 2, 3], value: 4)");

        [Fact]
        public void UnicodeIsSupported()
            => AssertBenchmarkName<WithCrazyUnicodeCharacters>("BenchmarkDotNet.Tests.WithCrazyUnicodeCharacters.Method(arg1: \"" + "FOO" + "\", arg2: \"" + "\u03C3" + "\", arg3: \"" + "x\u0305" + "\")");

        [Fact]
        public void TabsAndEnters()
            => AssertBenchmarkName<WithTabAndEnter>("BenchmarkDotNet.Tests.WithTabAndEnter.Method(tab: \"1\\t2\", enter: \"3\\r\\n4\")");

        [Fact]
        public void VeryLongArraysAreSupported()
            => AssertBenchmarkName<WithBigArray>("BenchmarkDotNet.Tests.WithBigArray.Method(array: [0, 1, 2, 3, 4, ...])");

        [Fact]
        public void ArraysWithNullsAreSupported()
            => AssertBenchmarkName<WithArrayOfNullStrings>("BenchmarkDotNet.Tests.WithArrayOfNullStrings.Method(array: [null, null])");

        [Fact]
        public void MultipleParamsAreSupported()
            => AssertBenchmarkName<WithParameters>("BenchmarkDotNet.Tests.WithParameters.Method(Field1: 100, Field2: 200)");

        [Fact]
        public void ArgumentsAndParamsUsedTogetherAreSupported()
            => AssertBenchmarkName<WithArgumentsAndParameters>("BenchmarkDotNet.Tests.WithArgumentsAndParameters.Method(arg: \"anArgument\", Field: 100)");

        [Fact]
        public void TypeArgumentsAreWrappedWithTypeofKeywordAndShortTypeNamesAreUsed()
            => AssertBenchmarkName<WithTypesAsArguments>("BenchmarkDotNet.Tests.WithTypesAsArguments.GetConverter(typeToConvert: typeof(bool), expectedConverter: typeof(System.ComponentModel.BooleanConverter))");

        [Fact]
        public void NullableTypesAsArgumentsAreSupported()
            => AssertBenchmarkName<WithNullableTypeAsArgument>("BenchmarkDotNet.Tests.WithNullableTypeAsArgument.GetConverter(typeToConvert: typeof(BenchmarkDotNet.Tests.SomeValueType?), expectedConverter: typeof(System.ComponentModel.NullableConverter))");

        [Fact]
        public void VoidTypeAsArgumentIsTranslatedToSystemDotVoid()
            => AssertBenchmarkName<WithVoidTypeAsArgument>("BenchmarkDotNet.Tests.WithVoidTypeAsArgument.GetConverter(typeToConvert: typeof(System.Void), expectedConverter: typeof(System.ComponentModel.TypeConverter))");

        [Fact]
        public void NestedTypesInsideGenericTypesAreSupported()
        {
            AssertBenchmarkName<GenericOuter<int>.NonGenericInner>("BenchmarkDotNet.Tests.GenericOuter<Int32>+NonGenericInner.Method");
            AssertBenchmarkName<GenericOuter<int>.GenericInner<string>>("BenchmarkDotNet.Tests.GenericOuter<Int32>+GenericInner<String>.Method");
            AssertBenchmarkName<GenericOuter<int>.NonGenericInner.DeepGenericInner<long>>(
                "BenchmarkDotNet.Tests.GenericOuter<Int32>+NonGenericInner+DeepGenericInner<Int64>.Method");
            AssertBenchmarkName<SimpleGeneric<List<int>.Enumerator>>(
                "BenchmarkDotNet.Tests.SimpleGeneric<List<Int32>+Enumerator>.Method");
            AssertBenchmarkName<InternalNestedBenchmark>("BenchmarkDotNet.Tests.FullNameProviderTests+InternalNestedBenchmark.Method");
        }

        [Fact]
        public void NestedTypeInsideGenericTypeAsArgumentIsSupported()
            => AssertBenchmarkName<WithNestedGenericTypeAsArgument>(
                "BenchmarkDotNet.Tests.WithNestedGenericTypeAsArgument.Method(type: typeof(System.Collections.Generic.List<Int32>+Enumerator))");

        [Fact]
        public void TypeArgumentsPreserveArrayAndByRefModifiers()
            => AssertBenchmarkName<WithModifiedTypeArguments>(
                "BenchmarkDotNet.Tests.WithModifiedTypeArguments.Method(vector: typeof(System.Int32[]), array: typeof(System.Int32[*]), byRef: typeof(System.Int32&))");

        [Fact]
        public void GetTypeNameSupportsNestedTypesInsideGenericTypes()
        {
            Assert.Equal("Enumerator", FullNameProvider.GetTypeName(typeof(List<int>.Enumerator)));
            Assert.Equal("NonGenericInner", FullNameProvider.GetTypeName(typeof(GenericOuter<int>.NonGenericInner)));
            Assert.Equal("GenericInner<String>", FullNameProvider.GetTypeName(typeof(GenericOuter<int>.GenericInner<string>)));
        }

        internal class InternalNestedBenchmark
        {
            [Benchmark]
            public void Method() { }
        }
    }

    public class Level0
    {
        public class Level1
        {
            [Benchmark]
            public void Method() { }

            public class Level2
            {
                [Benchmark]
                public void Method() { }
            }
        }
    }

    public class SimplestCase
    {
        [Benchmark]
        public void Method() { }
    }

    public class SingleIntArgument
    {
        [Benchmark]
        [Arguments(1)]
        public void Method(int arg) { }
    }

    public class SingleNullArgument
    {
        [Benchmark]
        [Arguments(null)]
        public void Method(object arg) { }
    }

    public class SingleEnumArgument
    {
        [Benchmark]
        [Arguments(FileAccess.Read)]
        public void Method(FileAccess arg) { }
    }

    public class SingleCharArgument
    {
        [Benchmark]
        [Arguments('c')]
        public void Method(char arg) { }
    }

    public class FewStringArguments
    {
        [Benchmark]
        [Arguments("a", "b", "c", "d")]
        public void Method(string arg1, string arg2, string arg3, string arg4) { }
    }

    public class SingleDateTimeArgument
    {
        [Benchmark]
        [ArgumentsSource(nameof(Date))]
        public void Method(DateTime arg) { }

        public IEnumerable<DateTime> Date()
        {
            yield return DateTime.MaxValue;
        }
    }

    public class SingleGuidArgument
    {
        [Benchmark]
        [ArgumentsSource(nameof(Guid))]
        public void Method(Guid arg) { }

        public IEnumerable<Guid> Guid()
        {
            yield return System.Guid.Empty;
        }
    }

    public class WithArray
    {
        [Benchmark]
        [ArgumentsSource(nameof(Data))]
        public void Method(int[] array, int value) { }

        public IEnumerable<object[]> Data()
        {
            yield return new object[] { new int[] { 1, 2, 3 }, 4 };
        }
    }

    public class SimpleGeneric<T>
    {
        [Benchmark]
        public T Method() => default!;
    }

    public class WithCrazyUnicodeCharacters
    {
        [Benchmark]
        [ArgumentsSource(nameof(Data))]
        public void Method(string arg1, string arg2, string arg3) { }

        public IEnumerable<object[]> Data()
        {
            yield return new object[] { "FOO", "\u03C3", "x\u0305" }; // https://github.com/Microsoft/xunit-performance/blob/f1d1d62a934694d8cd19063e60e04c590711d904/tests/simpleharness/Program.cs#L29
        }
    }

    public class WithTabAndEnter
    {
        [Benchmark]
        [Arguments("1\t2", "3\r\n4")]
        public void Method(string tab, string enter) { }
    }

    public class WithBigArray
    {
        [Benchmark]
        [ArgumentsSource(nameof(Data))]
        public void Method(int[] array) { }

        public IEnumerable<int[]> Data()
        {
            yield return Enumerable.Range(0, 100).ToArray();
        }
    }

    public class WithArrayOfNullStrings
    {
        public IEnumerable<object> GetArrayOfStrings()
        {
            yield return new string[2];
        }

        [Benchmark]
        [ArgumentsSource(nameof(GetArrayOfStrings))]
        public int Method(string[] array) => array.Length;
    }

    public class WithParameters
    {
        [Params(100)]
        public int Field1;

        [Params(200)]
        public int Field2;

        [Benchmark]
        public int Method() => Field1 + Field2;
    }

    public class WithArgumentsAndParameters
    {
        [Params(100)]
        public int Field;

        [Benchmark]
        [Arguments("anArgument")]
        public int Method(string arg) => Field;
    }

    public class WithTypesAsArguments
    {
        [Benchmark]
        [Arguments(typeof(bool), typeof(BooleanConverter))]
        public TypeConverter GetConverter(Type typeToConvert, Type expectedConverter) => TypeDescriptor.GetConverter(typeToConvert);
    }

    public class WithNullableTypeAsArgument
    {
        [Benchmark]
        [Arguments(typeof(SomeValueType?), typeof(NullableConverter))]
        public TypeConverter GetConverter(Type typeToConvert, Type expectedConverter) => TypeDescriptor.GetConverter(typeToConvert);
    }

    public struct SomeValueType { }

    public class WithVoidTypeAsArgument
    {
        [Benchmark]
        [Arguments(typeof(void), typeof(TypeConverter))]
        public TypeConverter GetConverter(Type typeToConvert, Type expectedConverter) => TypeDescriptor.GetConverter(typeToConvert);
    }

    public class GenericOuter<T>
    {
        public class NonGenericInner
        {
            [Benchmark]
            public void Method() { }

            public class DeepGenericInner<U>
            {
                [Benchmark]
                public void Method() { }
            }
        }

        public class GenericInner<U>
        {
            [Benchmark]
            public void Method() { }
        }
    }

    public class WithNestedGenericTypeAsArgument
    {
        [Benchmark]
        [Arguments(typeof(List<int>.Enumerator))]
        public string Method(Type type) => type.Name;
    }

    public class WithModifiedTypeArguments
    {
        [Benchmark]
        [ArgumentsSource(nameof(Data))]
        public void Method(Type vector, Type array, Type byRef) { }

        public IEnumerable<object[]> Data()
        {
            yield return [typeof(int[]), typeof(int).MakeArrayType(1), typeof(int).MakeByRefType()];
        }
    }
}
