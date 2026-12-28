using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using Microsoft.Diagnostics.Runtime.Interfaces;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64RegisterValueAccumulatorTests : Arm64DisassemblerTestBase
{
    private const ushort MovzOffset = 0x1000;

    private const long ExpectedResultAddress = 0x1234;

    public Arm64RegisterValueAccumulatorTests(ITestOutputHelper output) : base(output)
    {
    }

    private static Arm64RegisterValueAccumulator CreateValueAccumulator(IClrRuntime? clrRuntime = null)
    {
        var accumulator = new Arm64RegisterValueAccumulator();
        accumulator.Init(clrRuntime ?? CreateMockClrRuntime()); // Note: Currently MockClrRuntime is not disposed.
        return accumulator;
    }

    [Fact]
    public void InitialState_ShouldNotHaveValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();

        // Assert
        accumulator.HasValue.Should().BeFalse();
        accumulator.Value.Should().Be(0);
    }

    // State ordinals: LookingForPattern=0, ExpectingMovk=1, ExpectingAdd=2, LookingForPossibleLdr=3.
    // (The nested State enum is internal, so it cannot be used as a public test method parameter.)
    [Theory]
    [InlineData(0, 0x100UL, false)]
    [InlineData(1, 0x100UL, true)]
    [InlineData(2, 0x100UL, true)]
    [InlineData(3, 0x100UL, true)]
    [InlineData(1, 0UL, false)]
    [InlineData(0, 0UL, false)]
    public void HasValue_ByStateAndValue_ShouldMatch(
        int state,
        ulong value,
        bool expected)
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        accumulator.Reset(state: (Arm64RegisterValueAccumulator.State) state, value: value, register: AsmArm64.Arm64RegisterX.X0);

        // Act
        var result = accumulator.HasValue;

        // Assert
        result.Should().Be(expected);
    }
}
