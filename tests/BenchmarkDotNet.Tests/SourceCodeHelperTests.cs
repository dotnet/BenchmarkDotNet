using BenchmarkDotNet.Helpers;
using System.Reflection;

namespace BenchmarkDotNet.Tests
{
    // TODO: add decimal, typeof, CreateInstance, TimeValue, IntPtr, IFormattable
    public class SourceCodeHelperTests
    {
        private readonly ITestOutputHelper output;

        public SourceCodeHelperTests(ITestOutputHelper output) => this.output = output;

        [Theory]
        [InlineData(null, "null")]
        [InlineData(false, "false")]
        [InlineData(true, "true")]
        [InlineData("string", "\"string\"")]
        [InlineData("string/\\", @"""string/\\""")]
        [InlineData('a', "'a'")]
        [InlineData('\\', "'\\\\'")]
        [InlineData(0.123f, "0.123f")]
        [InlineData(0.123d, "0.123d")]
        [InlineData(BindingFlags.Public, "(global::System.Reflection.BindingFlags)(16)")]
        public void ToSourceCodeSimpleTest(object? original, string expected)
        {
            string actual = SourceCodeHelper.ToSourceCode(original);
            output.WriteLine("ORIGINAL  : " + original + " (" + original?.GetType() + ")");
            output.WriteLine("ACTUAL    : " + actual);
            output.WriteLine("EXPECTED  : " + expected);
            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData((sbyte) -1, typeof(object), "(global::System.SByte)(-1)")]
        [InlineData((byte) 1, typeof(object), "(global::System.Byte)(1)")]
        [InlineData((short) -1, typeof(object), "(global::System.Int16)(-1)")]
        [InlineData((ushort) 1, typeof(object), "(global::System.UInt16)(1)")]
        [InlineData(1U, typeof(object), "(global::System.UInt32)(1)")]
        [InlineData(long.MinValue, typeof(IComparable), "(global::System.Int64)(-9223372036854775808)")]
        [InlineData(3L, typeof(IFormattable), "(global::System.Int64)(3)")]
        [InlineData(4UL, typeof(ValueType), "(global::System.UInt64)(4)")]
        public void BoxedIntegerKeepsItsType(object original, Type declaredType, string expected)
            => Assert.Equal(expected, SourceCodeHelper.ToSourceCode(original, declaredType));

        [Fact]
        public void BoxedIntegerPassedByReferenceKeepsItsType()
            => Assert.Equal("(global::System.Int64)(3)", SourceCodeHelper.ToSourceCode(3L, typeof(object).MakeByRefType()));

        [Fact]
        public void BoxedIntegerInJaggedArrayKeepsItsType()
        {
            object[][] original = [[2L, BindingFlags.Public], [5]];
            const string expected = "new global::System.Object[][] { new global::System.Object[] { (global::System.Int64)(2), (global::System.Reflection.BindingFlags)(16) }, new global::System.Object[] { 5 } }";
            Assert.Equal(expected, SourceCodeHelper.ToSourceCode(original));
        }

        [Fact]
        public void SupportsGuid()
        {
            const string guidAsString = "e9a42b02-d5df-448d-aa00-03f14749eb61";
            Assert.Equal($"System.Guid.Parse(\"{guidAsString}\")", SourceCodeHelper.ToSourceCode(Guid.Parse(guidAsString)));
        }

        [Fact]
        public void CanEscapeJson()
        {
            const string expected = "\"{ \\\"message\\\": \\\"Hello, World!\\\" }\"";

            var actual = SourceCodeHelper.ToSourceCode("{ \"message\": \"Hello, World!\" }");

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void CanEscapePath()
        {
            const string expected = @"""C:\\Projects\\BenchmarkDotNet\\samples\\BenchmarkDotNet.Samples""";

            var actual = SourceCodeHelper.ToSourceCode(@"C:\Projects\BenchmarkDotNet\samples\BenchmarkDotNet.Samples");

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void CanEscapeControlCharacters()
        {
            const string expected = @""" \0 \b \f \n \t \v \"" a a a a { } """;

            var actual = SourceCodeHelper.ToSourceCode(" \0 \b \f \n \t \v \" \u0061 \x0061 \x61 \U00000061 { } ");

            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData('\0', @"'\0'")]
        [InlineData('\b', @"'\b'")]
        [InlineData('\f', @"'\f'")]
        [InlineData('\n', @"'\n'")]
        [InlineData('\t', @"'\t'")]
        [InlineData('\v', @"'\v'")]
        [InlineData('\'', @"'\''")]
        [InlineData('\u0061', "'a'")]
        [InlineData('"', "'\"'")]
        [InlineData('{', "'{'")]
        [InlineData('}', "'}'")]
        public void CanEscapeControlCharactersInChar(char original, string excepted)
        {
            var actual = SourceCodeHelper.ToSourceCode(original);

            Assert.Equal(excepted, actual);
        }
    }
}
