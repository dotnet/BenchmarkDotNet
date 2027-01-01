using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using System.Numerics;

namespace BenchmarkDotNet.IntegrationTests
{
    public class ArgumentsTests : BenchmarkTestExecutor
    {
        public static IEnumerable<object[]> GetToolchains()
        {
            yield return [InProcessEmitToolchain.Default];

            if (ContinuousIntegration.IsGitHubDraftPR())
                yield break;

            yield return [Job.Default.GetToolchain()];
        }

        public ArgumentsTests(ITestOutputHelper output) : base(output) { }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsArePassedToBenchmarks(IToolchain toolchain) => CanExecute<WithArguments>(toolchain);

        public class WithArguments
        {
            [Benchmark]
            [Arguments(true, 1)]
            [Arguments(false, 2)]
            public void Simple(bool boolean, int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [Arguments(true, 1)]
            [Arguments(false, 2)]
            public Task SimpleAsync(bool boolean, int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");

                return Task.CompletedTask;
            }

            [Benchmark]
            [Arguments(true, 1)]
            [Arguments(false, 2)]
            public ValueTask<int> SimpleValueTaskAsync(bool boolean, int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");

                return new ValueTask<int>(0);
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsFromSourceArePassedToBenchmarks(IToolchain toolchain) => CanExecute<WithArgumentsSource>(toolchain);

        public class WithArgumentsSource
        {
            [Benchmark]
            [ArgumentsSource(nameof(ArgumentsProvider))]
            public void Simple(bool boolean, int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            public IEnumerable<object[]> ArgumentsProvider()
            {
                yield return new object[] { true, 1 };
                yield return new object[] { false, 2 };
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsFromSourceInAnotherClassArePassedToBenchmarks(IToolchain toolchain) => CanExecute<WithArgumentsSourceInAnotherClass>(toolchain);

        public class WithArgumentsSourceInAnotherClass
        {
            [Benchmark]
            [ArgumentsSource(typeof(ExternalClassWithArgumentsSource), nameof(ExternalClassWithArgumentsSource.OnePrimitiveType))]
            public void OnePrimitiveType(int number)
            {
                if (number % 2 != 1)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(typeof(ExternalClassWithArgumentsSource), nameof(ExternalClassWithArgumentsSource.TwoPrimitiveTypes))]
            public void TwoPrimitiveTypes(bool boolean, int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(typeof(ExternalClassWithArgumentsSource), nameof(ExternalClassWithArgumentsSource.OneNonPrimitiveType))]
            public void OneNonPrimitiveType(Version version)
            {
                int[] versionNumbers = [version.Major, version.Minor, version.MinorRevision, version.Build];
                if (versionNumbers.Distinct().Count() != 4)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(typeof(ExternalClassWithArgumentsSource), nameof(ExternalClassWithArgumentsSource.TwoNonPrimitiveTypes))]
            public void TwoNonPrimitiveTypes(Version version, DateTime dateTime)
            {
                int[] versionNumbers = [version.Major, version.Minor, version.MinorRevision, version.Build];
                if (versionNumbers.Distinct().Count() != 4)
                    throw new InvalidOperationException("Incorrect values were passed");

                if (dateTime.Month != dateTime.Day)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(typeof(ExternalClassWithArgumentsSource), nameof(ExternalClassWithArgumentsSource.OnePrimitiveAndOneNonPrimitive))]
            public void OnePrimitiveAndOneNonPrimitive(Version version, int number)
            {
                int[] versionNumbers = [version.Major, version.Minor, version.MinorRevision, version.Build];
                if (versionNumbers.Distinct().Count() != 4)
                    throw new InvalidOperationException("Incorrect values were passed");

                if (number != version.Major)
                    throw new InvalidOperationException("Incorrect values were passed");
            }
        }
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsFromSourceInAClosedGenericClassArePassedToBenchmarks(IToolchain toolchain) => CanExecute<WithArgumentsSourceInAClosedGenericClass>(toolchain);

        public class WithArgumentsSourceInAClosedGenericClass
        {
            [Benchmark]
            [ArgumentsSource(typeof(ExternalGenericArgumentsSource<int>), nameof(ExternalGenericArgumentsSource<int>.SingleValue))]
            public void SingleValue(int number)
            {
                if (number != 3)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(typeof(ExternalGenericArgumentsSource<int>), nameof(ExternalGenericArgumentsSource<int>.ArgumentList))]
            public void ArgumentList(int number, string text)
            {
                if (number != 3 || text != "three")
                    throw new InvalidOperationException("Incorrect values were passed");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsTakenWholeByAnImplicitConversionArePassedToBenchmarks(IToolchain toolchain) => CanExecute<WithArgumentsTakenWholeByConversion>(toolchain);

        // A parameter is handed the element only where it is declared as the element type, or is by-ref-like and
        // built from it by a conversion no declaration expresses. ReadOnlySpan is the second; `ref byte[]` is the
        // first, a ref modifier changing nothing. ReadOnlyMemory is the third case: it declares a conversion from
        // byte[] and is not by-ref-like, so it has to name a source yielding what it takes. Memory and
        // ArraySegment stand in the same place and would only repeat it with another type name.
        public class WithArgumentsTakenWholeByConversion
        {
            public static IEnumerable<byte[]> Values()
            {
                yield return [1, 2, 3];
            }

            public static IEnumerable<ReadOnlyMemory<byte>> ReadOnlyMemoryValues()
            {
                yield return new byte[] { 1, 2, 3 };
            }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void Span(ReadOnlySpan<byte> a)
            {
                if (a.Length != 3)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(nameof(ReadOnlyMemoryValues))]
            public void ReadOnlyMemory(ReadOnlyMemory<byte> a)
            {
                if (a.Length != 3)
                    throw new InvalidOperationException("Incorrect values were passed");
            }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void RefArray(ref byte[] a)
            {
                if (a.Length != 3)
                    throw new InvalidOperationException("Incorrect values were passed");
            }
        }

        // The attribute closes the type, so what the source yields is fixed before anything reads it. The generated
        // code has to name the closed type to call back into it.
        public static class ExternalGenericArgumentsSource<T>
        {
            public static IEnumerable<T> SingleValue()
            {
                yield return (T) (object) 3;
            }

            public static IEnumerable<object[]> ArgumentList()
            {
                yield return new object[] { 3, "three" };
            }
        }

        public static class ExternalClassWithArgumentsSource
        {
            public static IEnumerable<int> OnePrimitiveType()
            {
                yield return 3;
                yield return 5;
            }

            public static IEnumerable<object[]> TwoPrimitiveTypes()
            {
                yield return new object[] { true, 1 };
                yield return new object[] { false, 2 };
            }

            public static IEnumerable<Version> OneNonPrimitiveType()
            {
                yield return new Version(1, 2, 3, 4);
                yield return new Version(5, 6, 7, 8);
            }

            public static IEnumerable<object[]> TwoNonPrimitiveTypes()
            {
                yield return new object[] { new Version(1, 2, 3, 4), new DateTime(2011, 11, 11) };
                yield return new object[] { new Version(5, 6, 7, 8), new DateTime(2002, 02, 02) };
            }

            public static IEnumerable<object[]> OnePrimitiveAndOneNonPrimitive()
            {
                yield return new object[] { new Version(1, 2, 3, 4), 1 };
                yield return new object[] { new Version(5, 6, 7, 8), 5 };
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsCanBePassedByReferenceToBenchmark(IToolchain toolchain) => CanExecute<WithRefArguments>(toolchain);

        public class WithRefArguments
        {
            [Benchmark]
            [Arguments(true, 1)]
            [Arguments(false, 2)]
            public void Simple(ref bool boolean, ref int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArgumentsCanBePassedByReadonlyReferenceToBenchmark(IToolchain toolchain) => CanExecute<WithInArguments>(toolchain);

        public class WithInArguments
        {
            [Benchmark]
            [Arguments(true, 1)]
            [Arguments(false, 2)]
            public void Simple(in bool boolean, in int number)
            {
                if (boolean && number != 1 || !boolean && number != 2)
                    throw new InvalidOperationException("Incorrect values were passed");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void NonCompileTimeConstantsCanBeReturnedFromSource(IToolchain toolchain) => CanExecute<WithComplexTypesReturnedFromSources>(toolchain);

        public class WithComplexTypesReturnedFromSources
        {
            [ParamsSource(nameof(DictionaryAsParam))]
            public required Dictionary<int, string> DictionaryParamInstance;

            [ParamsSource(nameof(SameButStatic))]
            public required Dictionary<int, string> DictionaryParamStatic;

            [Benchmark]
            [ArgumentsSource(nameof(NonPrimitive))]
            public void Simple(SomeClass someClass, SomeStruct someStruct)
            {
                if (DictionaryParamInstance[1234] != "it's an instance getter")
                    throw new InvalidOperationException("Incorrect dictionary (instance");

                if (DictionaryParamStatic[1234] != "it's a static getter")
                    throw new InvalidOperationException("Incorrect dictionary (static)");

                if (!(someStruct.RangeEnd == 100 || someStruct.RangeEnd == 1000))
                    throw new InvalidOperationException("Incorrect struct values were passed");

                if (someStruct.RangeEnd != someClass.Values.Length)
                    throw new InvalidOperationException("Incorrect length");

                for (int i = 0; i < someStruct.RangeEnd; i++)
                    if (someClass.Values[i] != i * 2)
                        throw new InvalidOperationException("Incorrect array values were passed");
            }

            public IEnumerable<object[]> NonPrimitive()
            {
                yield return new object[] { new SomeClass(Enumerable.Range(0, 100).ToArray()), new SomeStruct(100) };
                yield return new object[] { new SomeClass(Enumerable.Range(0, 1000).ToArray()), new SomeStruct(1000) };
            }

            public IEnumerable<object> DictionaryAsParam => [new Dictionary<int, string>() { { 1234, "it's an instance getter" } }];

            public static IEnumerable<object> SameButStatic => [new Dictionary<int, string>() { { 1234, "it's a static getter" } }];

            public class SomeClass
            {
                public SomeClass(int[] initialValues) => Values = initialValues.Select(val => val * 2).ToArray();

                public int[] Values { get; }
            }

            public struct SomeStruct
            {
                public SomeStruct(int rangeEnd) => RangeEnd = rangeEnd;

                public int RangeEnd { get; }
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArrayCanBeUsedAsArgument(IToolchain toolchain) => CanExecute<WithArray>(toolchain);

        public class WithArray
        {
            [Benchmark]
            [Arguments(new[] { 0, 1, 2 })]
            public void AcceptingArray(int[] array)
            {
                if (array.Length != 3)
                    throw new InvalidOperationException("Incorrect array length");

                for (int i = 0; i < 3; i++)
                    if (array[i] != i)
                        throw new InvalidOperationException($"Incorrect array element at index {i}, was {array[i]} instead of {i}");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void IEnumerableCanBeUsedAsArgument(IToolchain toolchain) => CanExecute<WithIEnumerable>(toolchain);

        public class WithIEnumerable
        {
            private static IEnumerable<int> Iterator() { yield return 1; }

            public IEnumerable<object[]> Sources()
            {
                yield return new object[] { "Empty", Enumerable.Empty<int>() };
                yield return new object[] { "Range", Enumerable.Range(0, 10) };
                yield return new object[] { "List", new List<int>() { 1, 2, 3 } };
                yield return new object[] { "int[]", new int[] { 1, 2, 3 } };
                yield return new object[] { "int[].Select", new int[] { 1, 2, 3 }.Select(i => i) };
                yield return new object[] { "int[].Select.Where", new int[] { 1, 2, 3 }.Select(i => i).Where(i => i % 2 == 0) };
                yield return new object[] { "Iterator", Iterator() };
                yield return new object[] { "Iterator.Select", Iterator().Select(i => i) };
                yield return new object[] { "Iterator.Select.Where", Iterator().Select(i => i).Where(i => i % 2 == 0) };
            }

            [Benchmark]
            [ArgumentsSource(nameof(Sources))]
            public void Any(string name, IEnumerable<int> source) => source.Any();
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void IEnumerableArgumentsCanBeGrouped(IToolchain toolchain)
        {
            var summary = CanExecute<EnumerableOnDifferentMethods>(toolchain, (config) => config.AddLogicalGroupRules(BenchmarkLogicalGroupRule.ByParams)); // We must group by params to test array argument grouping

            // There should be two logical groups, one for the first argument and one for the second argument
            // Thus there should be two pairs per descriptor, and each pair should be distinct because it belongs to a different group

            var descriptorGroupPairs = summary.BenchmarksCases.Select(benchmarkCase => (benchmarkCase.Descriptor, summary.GetLogicalGroupKey(benchmarkCase))).GroupBy(benchmarkCase => benchmarkCase.Descriptor);

            Assert.True(
                descriptorGroupPairs.All(group => group.Select(pair => pair.Item2).Distinct().Count() == 2)
            );
        }

        public class EnumerableOnDifferentMethods
        {
            public IEnumerable<IEnumerable<int>> GetEnumerables()
            {
                yield return Enumerable.Range(1, 10);
                yield return Enumerable.Range(2, 10);
            }

            [Benchmark(Baseline = true)]
            [ArgumentsSource(nameof(GetEnumerables))]
            public void AcceptsEnumerables(IEnumerable<int> arg)
            {
                if (arg.IsEmpty())
                    throw new ArgumentException("Incorrect length");
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetEnumerables))]
            public void AcceptsEnumerables2(IEnumerable<int> arg)
            {
                if (arg.IsEmpty())
                    throw new ArgumentException("Incorrect length");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void IEnumerableArgumentsOfDifferentLengthsCanBeGrouped(IToolchain toolchain)
        {
            var summary = CanExecute<EnumerableOfDiffLengthOnDifferentMethods>(toolchain, (config) => config.AddLogicalGroupRules(BenchmarkLogicalGroupRule.ByParams)); // We must group by params to test array argument grouping

            // There should be two logical groups, one for the first argument and one for the second argument
            // Thus there should be two pairs per descriptor, and each pair should be distinct because it belongs to a different group

            var descriptorGroupPairs = summary.BenchmarksCases.Select(benchmarkCase => (benchmarkCase.Descriptor, summary.GetLogicalGroupKey(benchmarkCase))).GroupBy(benchmarkCase => benchmarkCase.Descriptor);

            Assert.True(
                descriptorGroupPairs.All(group => group.Select(pair => pair.Item2).Distinct().Count() == 2)
            );
        }

        public class EnumerableOfDiffLengthOnDifferentMethods
        {
            public IEnumerable<IEnumerable<int>> GetEnumerables()
            {
                yield return Enumerable.Range(1, 10);
                yield return Enumerable.Range(1, 11);
            }

            [Benchmark(Baseline = true)]
            [ArgumentsSource(nameof(GetEnumerables))]
            public void AcceptsEnumerables(IEnumerable<int> arg)
            {
                if (arg.IsEmpty())
                    throw new ArgumentException("Incorrect length");
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetEnumerables))]
            public void AcceptsEnumerables2(IEnumerable<int> arg)
            {
                if (arg.IsEmpty())
                    throw new ArgumentException("Incorrect length");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void JaggedArrayCanBeUsedAsArgument(IToolchain toolchain) => CanExecute<WithJaggedArray>(toolchain);

        public class WithJaggedArray
        {
            [Benchmark]
            [ArgumentsSource(nameof(CreateMatrix))]
            public void Test(int[][] array)
            {
                for (int i = 0; i < 10; i++)
                    for (int j = 0; j < i; j++)
                        if (array[i][j] != i)
                            throw new ArgumentException("Invalid value");
            }

            public IEnumerable<object> CreateMatrix()
            {
                int[][] jagged = new int[10][];

                for (int i = 0; i < jagged.Length; i++)
                {
                    int[] row = new int[i];

                    for (int j = 0; j < i; j++)
                        row[j] = i;

                    jagged[i] = row;
                }

                yield return jagged;
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void GenericTypeCanBePassedByRefAsArgument(IToolchain toolchain) => CanExecute<WithGenericByRef>(toolchain);

        public class WithGenericByRef
        {
            public class Generic<T1, T2>
            {
                public T1 Item1;
                public T2 Item2;

                public Generic(T1 item1, T2 item2)
                {
                    Item1 = item1;
                    Item2 = item2;
                }
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetInputData))]
            public bool ValueTupleCompareNoOpt(ref Generic<int, string> byRef)
            {
                if (byRef.Item1 != 3 || byRef.Item2 != "red")
                    throw new ArgumentException("Wrong values");

                return true;
            }

            public IEnumerable<object> GetInputData()
            {
                yield return new Generic<int, string>(3, "red");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AnArrayOfTypeWithNoParameterlessCtorCanBePassedAsArgument(IToolchain toolchain) => CanExecute<WithArrayOfStringAsArgument>(toolchain);

        public class WithArrayOfStringAsArgument
        {
            [Benchmark]
            [Arguments([new string[0]])]
            // arguments accept "params object[]", when we pass just a string[] it's recognized as an array of params
            public void TypeReflectionArrayGetType(object anArray)
            {
                string[] strings = (string[]) anArray;

                if (strings.Length != 0)
                    throw new ArgumentException("The array should be empty");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void BoxedIntegersKeepTheirTypes(IToolchain toolchain) => CanExecute<WithBoxedIntegers>(toolchain);

        public class WithBoxedIntegers
        {
            [Params(3L)]
            public object? Param { get; set; }

            [Benchmark]
            [Arguments((byte) 1, new object[] { 2L, 5 })]
            public void FromAttribute(object number, object[] numbers)
            {
                if (number is not (byte) 1 || numbers[0] is not 2L || Param is not 3L)
                    throw new InvalidOperationException($"Incorrect types for the argument, array element and parameter: {number.GetType()}, {numbers[0].GetType()}, {Param?.GetType()}");
            }

            public IEnumerable<object> GetNumbers()
            {
                yield return 4UL;
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetNumbers))]
            public void FromSource(object number)
            {
                if (number is not 4UL)
                    throw new InvalidOperationException($"Incorrect type for the source argument: {number.GetType()}");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AnArrayCanBePassedToBenchmarkAsSpan(IToolchain toolchain) => CanExecute<WithArrayToSpan>(toolchain);

        public class WithArrayToSpan
        {
            [Benchmark]
            [Arguments(new[] { 0, 1, 2 })]
            public void AcceptsSpan(Span<int> span)
            {
                if (span.Length != 3)
                    throw new ArgumentException("Invalid length");

                for (int i = 0; i < 3; i++)
                    if (span[i] != i)
                        throw new ArgumentException("Invalid value");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AnArrayFromArgumentsSourceCanBePassedToBenchmarkAsSpan(IToolchain toolchain) => CanExecute<WithArrayFromArgumentsSourceToSpan>(toolchain);

        public class WithArrayFromArgumentsSourceToSpan
        {
            public IEnumerable<int[]> GetArray()
            {
                yield return new[] { 0, 1, 2 };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArray))]
            public void AcceptsSpanFromArgumentsSource(Span<int> span)
            {
                if (span.Length != 3)
                    throw new ArgumentException("Invalid length");

                for (int i = 0; i < 3; i++)
                    if (span[i] != i)
                        throw new ArgumentException("Invalid value");
            }
        }

        [Theory]
        [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void StringCanBePassedToBenchmarkAsReadOnlySpan(IToolchain toolchain) => CanExecute<WithStringToReadOnlySpan>(toolchain);

        public class WithStringToReadOnlySpan
        {
            private const string expectedString = "very nice string";

            [Benchmark]
            [Arguments(expectedString)]
            public void AcceptsReadOnlySpan(ReadOnlySpan<char> notString)
            {
                string aString = notString.ToString();

                if (aString != expectedString)
                    throw new ArgumentException("Invalid value");
            }
        }

        [Theory]
        [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void StringFromArgumentsSourceCanBePassedToBenchmarkAsReadOnlySpan(IToolchain toolchain) => CanExecute<WithStringFromArgumentsSourceToReadOnlySpan>(toolchain);

        public class WithStringFromArgumentsSourceToReadOnlySpan
        {
            private const string expectedString = "very nice string";

            public IEnumerable<string> GetString()
            {
                yield return expectedString;
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetString))]
            public void AcceptsReadOnlySpanFromArgumentsSource(ReadOnlySpan<char> notString)
            {
                string aString = notString.ToString();

                if (aString != expectedString)
                    throw new ArgumentException("Invalid value");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AnArrayOfStringsCanBeUsedAsArgument(IToolchain toolchain) =>
            CanExecute<WithArrayOfStringFromArgumentSource>(toolchain);

        public class WithArrayOfStringFromArgumentSource
        {
            public IEnumerable<object> GetArrayOfString()
            {
                yield return new string[123];
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArrayOfString))]
            public void TypeReflectionArrayGetType(string[] array)
            {
                if (array.Length != 123)
                    throw new ArgumentException("The array was empty");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)] // make sure BDN mimics xunit's MemberData behaviour
        public void AnIEnumerableOfObjectsCanBeUsedAsArgumentForBenchmarkAcceptingSingleArgument(IToolchain toolchain)
            => CanExecute<WithIEnumerableOfObjectsFromArgumentSource>(toolchain);

        public class WithIEnumerableOfObjectsFromArgumentSource
        {
            public IEnumerable<object> GetArguments()
            {
                yield return true;
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArguments))]
            public void SingleArgument(bool boolean)
            {
                if (boolean != true)
                    throw new ArgumentException("The value of boolean was incorrect");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void BenchmarkCanAcceptFewArrays(IToolchain toolchain) => CanExecute<FewArrays>(toolchain);

        public class FewArrays
        {
            public IEnumerable<object[]> GetArrays()
            {
                yield return new object[2]
                {
                    new int[] { 0, 2, 4 },
                    new int[] { 1, 3, 5 },
                };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArrays))]
            public void AcceptsArrays(int[] even, int[] notEven)
            {
                if (even.Length != 3 || notEven.Length != 3)
                    throw new ArgumentException("Incorrect length");

                if (!even.All(n => n % 2 == 0))
                    throw new ArgumentException("Not even");

                if (!notEven.All(n => n % 2 != 0))
                    throw new ArgumentException("Even");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ArrayArgumentsCanBeGrouped(IToolchain toolchain)
        {
            var summary = CanExecute<ArrayOnDifferentMethods>(toolchain, (config) => config.AddLogicalGroupRules(BenchmarkLogicalGroupRule.ByParams)); // We must group by params to test array argument grouping

            // There should be two logical groups, one for the first argument and one for the second argument
            // Thus there should be two pairs per descriptor, and each pair should be distinct because it belongs to a different group

            var descriptorGroupPairs = summary.BenchmarksCases.Select(benchmarkCase => (benchmarkCase.Descriptor, summary.GetLogicalGroupKey(benchmarkCase))).GroupBy(benchmarkCase => benchmarkCase.Descriptor);

            Assert.True(
                descriptorGroupPairs.All(group => group.Select(pair => pair.Item2).Distinct().Count() == 2)
            );
        }

        public class ArrayOnDifferentMethods
        {
            public IEnumerable<int[]> GetArrays()
            {
                yield return new int[] { 1, 2, 3 };
                yield return new int[] { 2, 3, 4 };
            }

            [Benchmark(Baseline = true)]
            [ArgumentsSource(nameof(GetArrays))]
            public void AcceptsArrays(int[] arr)
            {
                if (arr.Length != 3)
                    throw new ArgumentException("Incorrect length");
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArrays))]
            public void AcceptsArrays2(int[] arr)
            {
                if (arr.Length != 3)
                    throw new ArgumentException("Incorrect length");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void MultidimensionalArraysAreProperlyDisplayed(IToolchain toolchain)
        {
            var summary = CanExecute<WithMultidimensionalArrayArgument>(toolchain);

            Assert.Equal(
                "Int32[2, 3]",
                summary.Table.Columns.Where(col => col.Header == "arr").First().Content[0]
            );
        }

        public class WithMultidimensionalArrayArgument
        {
            public IEnumerable<int[,]> GetArrays()
            {
                yield return new int[,] { { 1, 2, 3 }, { 4, 5, 6 } };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArrays))]
            public void AcceptsMultidimensionalArray(int[,] arr)
            {
                if (arr.Length == 0)
                    throw new ArgumentException("Incorrect length");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void MultidimensionalAndJaggedArraysCanBeMixed(IToolchain toolchain)
        {
            var summary = CanExecute<WithMixedJaggedAndMultidimensionalArrays>(toolchain);

            Assert.Equal(
                "Int32[0, 0][][,][]",
                summary.Table.Columns.Where(col => col.Header == "arr").First().Content[0]
            );
        }

        public class WithMixedJaggedAndMultidimensionalArrays
        {
            public IEnumerable<int[,][][,][]> GetArrays()
            {
                yield return new int[,][][,][] { };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetArrays))]
            public void AcceptsMixedArray(int[,][][,][] arr)
            {
                if (arr.Length > 0)
                    throw new ArgumentException("Incorrect length");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void VeryBigIntegersAreSupported(IToolchain toolchain) => CanExecute<WithVeryBigInteger>(toolchain);

        public class WithVeryBigInteger
        {
            public IEnumerable<object> GetVeryBigInteger()
            {
                yield return BigInteger.Parse(new string(Enumerable.Repeat('1', 1000).ToArray()));
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetVeryBigInteger))]
            public void Method(BigInteger passed)
            {
                BigInteger expected = GetVeryBigInteger().OfType<BigInteger>().Single();

                if (expected != passed)
                    throw new ArgumentException("The BigInteger has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void SpecialDoubleValuesAreSupported(IToolchain toolchain) => CanExecute<WithSpecialDoubleValues>(toolchain);

        public class WithSpecialDoubleValues
        {
            public IEnumerable<object[]> GetSpecialDoubleValues()
            {
                yield return new object[] { double.Epsilon, nameof(double.Epsilon) };
                yield return new object[] { double.MinValue, nameof(double.MinValue) };
                yield return new object[] { double.MaxValue, nameof(double.MaxValue) };
                yield return new object[] { double.NaN, nameof(double.NaN) };
                yield return new object[] { double.NegativeInfinity, nameof(double.NegativeInfinity) };
                yield return new object[] { double.PositiveInfinity, nameof(double.PositiveInfinity) };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetSpecialDoubleValues))]
            public void Method(double passed, string name)
            {
                switch (name)
                {
                    case nameof(double.Epsilon):
                        if (passed != double.Epsilon) throw new InvalidOperationException($"Unable to pass {nameof(double.Epsilon)}");
                        break;
                    case nameof(double.MaxValue):
                        if (passed != double.MaxValue) throw new InvalidOperationException($"Unable to pass {nameof(double.MaxValue)}");
                        break;
                    case nameof(double.MinValue):
                        if (passed != double.MinValue) throw new InvalidOperationException($"Unable to pass {nameof(double.MinValue)}");
                        break;
                    case nameof(double.NaN):
                        if (!double.IsNaN(passed)) throw new InvalidOperationException($"Unable to pass {nameof(double.NaN)}");
                        break;
                    case nameof(double.PositiveInfinity):
                        if (!double.IsPositiveInfinity(passed)) throw new InvalidOperationException($"Unable to pass {nameof(double.PositiveInfinity)}");
                        break;
                    case nameof(double.NegativeInfinity):
                        if (!double.IsNegativeInfinity(passed)) throw new InvalidOperationException($"Unable to pass {nameof(double.NegativeInfinity)}");
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown case! {name}");
                }
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void SpecialFloatValuesAreSupported(IToolchain toolchain) => CanExecute<WithSpecialFloatValues>(toolchain);

        public class WithSpecialFloatValues
        {
            public IEnumerable<object[]> GetSpecialFloatValues()
            {
                yield return new object[] { float.Epsilon, nameof(float.Epsilon) };
                yield return new object[] { float.MinValue, nameof(float.MinValue) };
                yield return new object[] { float.MaxValue, nameof(float.MaxValue) };
                yield return new object[] { float.NaN, nameof(float.NaN) };
                yield return new object[] { float.NegativeInfinity, nameof(float.NegativeInfinity) };
                yield return new object[] { float.PositiveInfinity, nameof(float.PositiveInfinity) };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetSpecialFloatValues))]
            public void Method(float passed, string name)
            {
                switch (name)
                {
                    case nameof(float.Epsilon):
                        if (passed != float.Epsilon) throw new InvalidOperationException($"Unable to pass {nameof(float.Epsilon)}");
                        break;
                    case nameof(float.MaxValue):
                        if (passed != float.MaxValue) throw new InvalidOperationException($"Unable to pass {nameof(float.MaxValue)}");
                        break;
                    case nameof(float.MinValue):
                        if (passed != float.MinValue) throw new InvalidOperationException($"Unable to pass {nameof(float.MinValue)}");
                        break;
                    case nameof(float.NaN):
                        if (!float.IsNaN(passed)) throw new InvalidOperationException($"Unable to pass {nameof(float.NaN)}");
                        break;
                    case nameof(float.PositiveInfinity):
                        if (!float.IsPositiveInfinity(passed)) throw new InvalidOperationException($"Unable to pass {nameof(float.PositiveInfinity)}");
                        break;
                    case nameof(float.NegativeInfinity):
                        if (!float.IsNegativeInfinity(passed)) throw new InvalidOperationException($"Unable to pass {nameof(float.NegativeInfinity)}");
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown case! {name}");
                }
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void SpecialDecimalValuesAreSupported(IToolchain toolchain) => CanExecute<WithSpecialDecimalValues>(toolchain);

        public class WithSpecialDecimalValues
        {
            public IEnumerable<object[]> GetSpecialDecimalValues()
            {
                yield return new object[] { decimal.MaxValue, nameof(decimal.MaxValue) };
                yield return new object[] { decimal.MinValue, nameof(decimal.MinValue) };
            }

            [Benchmark]
            [ArgumentsSource(nameof(GetSpecialDecimalValues))]
            public void Method(decimal passed, string name)
            {
                switch (name)
                {
                    case nameof(decimal.MaxValue):
                        if (passed != decimal.MaxValue) throw new InvalidOperationException($"Unable to pass {nameof(decimal.MaxValue)}");
                        break;
                    case nameof(decimal.MinValue):
                        if (passed != decimal.MinValue) throw new InvalidOperationException($"Unable to pass {nameof(decimal.MinValue)}");
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown case! {name}");
                }
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void DateTimeCanBeUsedAsArgument(IToolchain toolchain) => CanExecute<WithDateTime>(toolchain);

        public class WithDateTime
        {
            public IEnumerable<object> DateTimeValues()
            {
                yield return new DateTime(2018, 8, 15);
            }

            [Benchmark]
            [ArgumentsSource(nameof(DateTimeValues))]
            public void Test(DateTime passed)
            {
                DateTime expected = DateTimeValues().OfType<DateTime>().Single();

                if (expected != passed)
                    throw new ArgumentException("The DateTime has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void CustomTypeThatAlsoExistsInTheSystemNamespaceAsArgument(IToolchain toolchain) => CanExecute<CustomTypeThatAlsoExistsInTheSystemNamespace>(toolchain);

        public class CustomTypeThatAlsoExistsInTheSystemNamespace
        {
            public enum Action
            {
                It, Is, A, Duplicate, Of, System, Dot, Action
            }

            [Benchmark]
            [Arguments(Action.System)]
            public void Test(Action passed)
            {
                Action expected = Action.System;

                if (expected != passed)
                    throw new ArgumentException("The passed enum has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void EnumFlagsAreSupported(IToolchain toolchain) => CanExecute<WithEnumFlags>(toolchain);

        public class WithEnumFlags
        {
            [Flags]
            public enum LongFlagEnum : long
            {
                None = 0,
                First = 1 << 0,
                Second = 1 << 1,
                Third = 1 << 2,
                Fourth = 1 << 3
            }

            [Flags]
            public enum ByteFlagEnum : byte
            {
                None = 0,
                First = 1 << 0,
                Second = 1 << 1,
                Third = 1 << 2,
                Fourth = 1 << 3
            }

            [Benchmark]
            [Arguments(LongFlagEnum.First | LongFlagEnum.Second, ByteFlagEnum.Third | ByteFlagEnum.Fourth)]
            public void Test(LongFlagEnum passedLongFlagEnum, ByteFlagEnum passedByteFlagEnum)
            {
                if ((LongFlagEnum.First | LongFlagEnum.Second) != passedLongFlagEnum)
                    throw new ArgumentException("The passed long flag enum has wrong value!");

                if ((ByteFlagEnum.Third | ByteFlagEnum.Fourth) != passedByteFlagEnum)
                    throw new ArgumentException("The passed byte flag enum has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void UndefinedEnumValuesAreSupported(IToolchain toolchain) => CanExecute<WithUndefinedEnumValue>(toolchain);

        public class WithUndefinedEnumValue
        {
            [Flags]
            public enum SomeEnum : long
            {
                First = 0, Last = 1
            }

            [Benchmark]
            [Arguments(SomeEnum.First, (SomeEnum) 100, (SomeEnum) (-100))]
            public void Test(SomeEnum defined, SomeEnum undefined, SomeEnum undefinedNegative)
            {
                if (SomeEnum.First != defined)
                    throw new ArgumentException("The passed defined enum has wrong value!");

                if ((SomeEnum) 100 != undefined)
                    throw new ArgumentException("The passed undefined enum has wrong value!");

                if ((SomeEnum) (-100) != undefinedNegative)
                    throw new ArgumentException("The passed undefined negative enum has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void StaticMethodsAndPropertiesCanBeUsedAsSources_EnumerableOfObjects(IToolchain toolchain)
            => CanExecute<WithStaticSources_EnumerableOfObjects>(toolchain);

        public class WithStaticSources_EnumerableOfObjects
        {
            public static IEnumerable<object> StaticMethod() { yield return 1; }

            public static IEnumerable<object> StaticProperty
            {
                get
                {
                    yield return 2;
                    yield return 3;
                }
            }

            [ParamsSource(nameof(StaticMethod))]
            public int ParamOne { get; set; }

            [ParamsSource(nameof(StaticProperty))]
            public int ParamTwo { get; set; }

            [Benchmark]
            [ArgumentsSource(nameof(StaticMethod))]
            public void TestMethod(int argument)
            {
                if (argument != 1)
                    throw new ArgumentException("The argument value is incorrect!");
                if (ParamOne != 1)
                    throw new ArgumentException("The ParamOne value is incorrect!");
                if (ParamTwo != 2 && ParamTwo != 3)
                    throw new ArgumentException("The ParamTwo value is incorrect!");
            }

            [Benchmark]
            [ArgumentsSource(nameof(StaticProperty))]
            public void TestProperty(int argument)
            {
                if (argument != 2 && argument != 3)
                    throw new ArgumentException("The argument value is incorrect!");
                if (ParamOne != 1)
                    throw new ArgumentException("The ParamOne value is incorrect!");
                if (ParamTwo != 2 && ParamTwo != 3)
                    throw new ArgumentException("The ParamTwo value is incorrect!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void StaticMethodsAndPropertiesCanBeUsedAsSources_EnumerableOfArrayOfObjects(IToolchain toolchain)
            => CanExecute<WithStaticSources_EnumerableOfArrayOfObjects>(toolchain);

        // object[] remains the argument list for a benchmark taking several arguments, whether the static source
        // is a method or a property.
        public class WithStaticSources_EnumerableOfArrayOfObjects
        {
            public static IEnumerable<object[]> StaticMethod() { yield return new object[] { 1, "one" }; }
            public static IEnumerable<object[]> StaticProperty
            {
                get
                {
                    yield return new object[] { 2, "two" };
                    yield return new object[] { 3, "three" };
                }
            }

            [Benchmark]
            [ArgumentsSource(nameof(StaticMethod))]
            public void TestMethod(int number, string text)
            {
                if (number != 1 || text != "one")
                    throw new ArgumentException("The argument values are incorrect!");
            }

            [Benchmark]
            [ArgumentsSource(nameof(StaticProperty))]
            public void TestProperty(int number, string text)
            {
                if ((number != 2 || text != "two") && (number != 3 || text != "three"))
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AValueTupleCanBeTheArgumentList(IToolchain toolchain) => CanExecute<WithValueTupleSource>(toolchain);

        public class WithValueTupleSource
        {
            // Neither item is a compilation-time constant, so both are rendered as reads into the row rather than
            // written into the generated source as literals - which is what puts the tuple accessor under test.
            public IEnumerable<(int[] numbers, int[] more)> Rows()
            {
                yield return ([1], [10, 11]);
                yield return ([2], [20, 21]);
            }

            [Benchmark]
            [ArgumentsSource(nameof(Rows))]
            public void TwoArguments(int[] numbers, int[] more)
            {
                if (numbers.Length != 1 || more.Length != 2 || more[0] != numbers[0] * 10 || more[1] != numbers[0] * 10 + 1)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        // A tuple item is judged against its parameter like any other value, so one that is null reaches a
        // by-ref-like parameter the same way a single argument does: the field holds the type the item is
        // declared as, and the operator turns the null it holds into the empty span. The other item is not a
        // compilation-time constant, so the row is read rather than written out as literals - a row of constants
        // would settle nothing about how the items are reached.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AByRefLikeParameterIsFedANullTupleItem(IToolchain toolchain) => CanExecute<WithTupleNullToByRefLike>(toolchain);

        public class WithTupleNullToByRefLike
        {
            public IEnumerable<(byte[]? bytes, int[] numbers)> Values() { yield return (null, [7]); }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void TwoArguments(ReadOnlySpan<byte> bytes, int[] numbers)
            {
                if (bytes.Length != 0 || numbers.Length != 1 || numbers[0] != 7)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        // And a by-ref-like parameter fed a tuple item that *is* read: the item is taken out of the row through
        // the tuple accessor as its own type, then converted where the argument is loaded.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AByRefLikeParameterIsFedATupleItemReadFromTheRow(IToolchain toolchain)
            => CanExecute<WithTupleReadToByRefLike>(toolchain);

        public class WithTupleReadToByRefLike
        {
            public IEnumerable<(byte[] bytes, int[] numbers)> Values() { yield return ([1, 2, 3], [7]); }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void TwoArguments(ReadOnlySpan<byte> bytes, int[] numbers)
            {
                if (bytes.Length != 3 || bytes[0] != 1 || numbers.Length != 1 || numbers[0] != 7)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        // A null is fed through the operator like any other value, because the field holds the type the source
        // declares rather than the type the value happens to be - which null is not any of.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AByRefLikeParameterIsFedANullValue(IToolchain toolchain) => CanExecute<WithNullToByRefLike>(toolchain);

        public class WithNullToByRefLike
        {
            public IEnumerable<byte[]?> Values() { yield return null; }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void OneArgument(ReadOnlySpan<byte> bytes)
            {
                if (bytes.Length != 0)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        // The conversion is looked for on the type the source declares, so a value of a type derived from it is
        // fed through the operator its base declares - the field holds it as the declared type too, which is what
        // keeps the cast the generated code writes and the field it writes into agreeing.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AByRefLikeParameterIsFedAValueOfADerivedType(IToolchain toolchain) => CanExecute<WithDerivedConvertible>(toolchain);

        public class WithDerivedConvertible
        {
            public IEnumerable<Convertible> Values() { yield return new DerivedConvertible(); }

            [Benchmark]
            [ArgumentsSource(nameof(Values))]
            public void OneArgument(ReadOnlySpan<byte> bytes)
            {
                if (bytes.Length != 3 || bytes[0] != 1)
                    throw new ArgumentException("The argument values are incorrect!");
            }

            public class Convertible
            {
                public byte[] Bytes = [1, 2, 3];

                public static implicit operator ReadOnlySpan<byte>(Convertible convertible) => convertible.Bytes;
            }

            public class DerivedConvertible : Convertible { }
        }

        // A by-ref-like parameter is reached through a conversion operator, and an explicit one serves as well as
        // an implicit one because both toolchains write the cast themselves. Every by-ref-like type the BCL offers
        // converts implicitly, so only a declared operator puts the other half of that rule under test.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AByRefLikeParameterIsFedThroughAnExplicitConversion(IToolchain toolchain)
            => CanExecute<InProcess.EmitTests.RunnableExplicitConversionCaseBenchmark>(toolchain);

        // A source names its element type through whatever it returns, not only through the interface itself: a
        // List<T> or any other implementer reads the same, because the element type is the same. The generated
        // code declares its local as the source's own return type, so this is the half a unit test cannot reach.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ASourceThatMerelyImplementsTheEnumerableIsRead(IToolchain toolchain) => CanExecute<WithListSource>(toolchain);

        public class WithListSource
        {
            public List<(int[] numbers, int[] more)> Rows() => [([1], [10, 11]), ([2], [20, 21])];

            [Benchmark]
            [ArgumentsSource(nameof(Rows))]
            public void TwoArguments(int[] numbers, int[] more)
            {
                if (numbers.Length != 1 || more.Length != 2 || more[0] != numbers[0] * 10 || more[1] != numbers[0] * 10 + 1)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AnArraySourceIsRead(IToolchain toolchain) => CanExecute<WithArraySource>(toolchain);

        public class WithArraySource
        {
            public int[][] Rows() => [[1], [2]];

            [Benchmark]
            [ArgumentsSource(nameof(Rows))]
            public void OneArgument(int[] numbers)
            {
                if (numbers.Length != 1 || (numbers[0] != 1 && numbers[0] != 2))
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        // From the eighth item a ValueTuple nests its tail in Rest, so an index past the seventh is reached through
        // it rather than directly - and the generated code and the in-process toolchains have to walk it the same
        // way. Fifteen items reach through two of them, which is what tells a walk that loops from one that
        // stops at the first Rest; SmartParamBuilderTests covers deeper nesting without a benchmark that wide.
        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void AValueTupleLongerThanSevenIsReadThroughItsRest(IToolchain toolchain) => CanExecute<WithLongValueTupleSource>(toolchain);

        public class WithLongValueTupleSource
        {
            // The eighth and fifteenth items are arrays rather than constants, so those two are the ones the
            // generated code has to reach - one Rest deep and two Rests deep respectively.
            public IEnumerable<(int, int, int, int, int, int, int, int[], int, int, int, int, int, int, int[])> Rows()
            {
                yield return (1, 2, 3, 4, 5, 6, 7, [8], 9, 10, 11, 12, 13, 14, [15]);
            }

            [Benchmark]
            [ArgumentsSource(nameof(Rows))]
            public void FifteenArguments(int a, int b, int c, int d, int e, int f, int g, int[] h,
                int i, int j, int k, int l, int m, int n, int[] o)
            {
                if (a != 1 || b != 2 || c != 3 || d != 4 || e != 5 || f != 6 || g != 7 || h[0] != 8
                    || i != 9 || j != 10 || k != 11 || l != 12 || m != 13 || n != 14 || o[0] != 15)
                    throw new ArgumentException("The argument values are incorrect!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void MethodsAndPropertiesFromAnotherClassCanBeUsedAsSources(IToolchain toolchain)
            => CanExecute<ParamsSourcePointingToAnotherClass>(toolchain);

        public class ParamsSourcePointingToAnotherClass
        {
            [ParamsSource(typeof(ExternalClassWithParamsSource), nameof(ExternalClassWithParamsSource.PrimitiveTypeMethod))]
            public int ParamOne { get; set; }

            [ParamsSource(typeof(ExternalClassWithParamsSource), nameof(ExternalClassWithParamsSource.PrimitiveTypeProperty))]
            public int ParamTwo { get; set; }

            [ParamsSource(typeof(ExternalClassWithParamsSource), nameof(ExternalClassWithParamsSource.NonPrimitiveTypeMethod))]
            public required Version ParamThree { get; set; }

            [ParamsSource(typeof(ExternalClassWithParamsSource), nameof(ExternalClassWithParamsSource.NonPrimitiveTypeProperty))]
            public required Version ParamFour { get; set; }

            [Benchmark]
            public void Test()
            {
                if (ParamOne != 123)
                    throw new ArgumentException("The ParamOne value is incorrect!");
                if (ParamTwo != 456)
                    throw new ArgumentException("The ParamTwo value is incorrect!");
                if (ParamThree != new Version(1, 2, 3, 4))
                    throw new ArgumentException("The ParamThree value is incorrect!");
                if (ParamFour != new Version(5, 6, 7, 8))
                    throw new ArgumentException("The ParamFour value is incorrect!");
            }
        }
        public static class ExternalClassWithParamsSource
        {
            public static IEnumerable<int> PrimitiveTypeMethod()
            {
                yield return 123;
            }
            public static IEnumerable<int> PrimitiveTypeProperty
            {
                get
                {
                    yield return 456;
                }
            }
            public static IEnumerable<Version> NonPrimitiveTypeMethod()
            {
                yield return new Version(1, 2, 3, 4);
            }
            public static IEnumerable<Version> NonPrimitiveTypeProperty
            {
                get
                {
                    yield return new Version(5, 6, 7, 8);
                }
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void VeryLongStringsAreSupported(IToolchain toolchain) => CanExecute<WithVeryLongString>(toolchain);

        public class WithVeryLongString
        {
            private readonly string LongString = new string('a', 200_000);
            private readonly string LongString2 = new string('a', 200_000 - 1) + "b";

            public IEnumerable<object[]> Arguments()
            {
                yield return new object[] { LongString, LongString2 };
            }

            [Benchmark]
            [ArgumentsSource(nameof(Arguments))]
            public void Test(string first, string second)
            {
                if (first != LongString)
                    throw new ArgumentException($"{nameof(first)} passed string has wrong value!");
                if (second != LongString2)
                    throw new ArgumentException($"{nameof(second)} passed string has wrong value!");
            }
        }

        [Theory, MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void ComplexStringPattersAreSupported(IToolchain toolchain) => CanExecute<Perf_Regex_Industry_RustLang_Sherlock>(toolchain);

        public class Perf_Regex_Industry_RustLang_Sherlock
        {
            [Params(@"[""'][^""']{0,30}[?!.][""']")]
            public required string Pattern { get; set; }

            [Benchmark]
            public int Consume() => Pattern.Length;
        }

        [Fact]
        public void UnusedDisposableParamsAreDisposed() => CanExecute<WithDisposableArguments>(Job.Default.GetToolchain());

        public class WithDisposableArguments
        {
            public IEnumerable<Disposable> GetDisposables()
            {
                yield return new Disposable(0);
                yield return new Disposable(1);
            }

            [ParamsSource(nameof(GetDisposables))]
            public required Disposable used;

            [Benchmark]
            public void CheckDisposed()
            {
                if (used.Id == 0)
                {
                    if (Disposable.Created != 1)
                        throw new ArgumentException("Only one instance should be created so far!");
                    if (Disposable.Disposed != 0)
                        throw new ArgumentException("None should be disposed as only one was created and is still in use");
                }
                if (used.Id == 1)
                {
                    if (Disposable.Created != 2)
                        throw new ArgumentException("Two instances should be created so far!");
                    if (Disposable.Disposed != 1)
                        throw new ArgumentException("The first one should be disposed as it's not used");
                }
            }

            public class Disposable : IDisposable
            {
                public static int Created = 0;
                public static int Disposed = 0;

                public int Id { get; private set; }

                public Disposable(int id)
                {
                    Id = id;
                    ++Created;
                }

                public void Dispose() => ++Disposed;
            }
        }

        private Reports.Summary CanExecute<T>(IToolchain toolchain, Func<IConfig, IConfig>? furtherConfigure = null)
        {
            var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));

            if (furtherConfigure is not null)
            {
                config = furtherConfigure(config);
            }

            return CanExecute<T>(config);
        }
    }
}
