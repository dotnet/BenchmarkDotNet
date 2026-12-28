using AwesomeAssertions;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

// Tracked register overwrite tests.
public partial class Arm64RegisterValueAccumulatorTests
{
    [Fact]
    public void MovzThenAddOverwritingTrackedRegister_ShouldResetValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        var rawInstructions = new[]
        {
            MOVZ(X0, 0x1000),    // movz x0, #0x1000
            ADD(X0, X0, 0x100),  // add x0, x0, #0x100
        };
        var instructions = rawInstructions.ToArm64Instructions();
        PrintInstructions(instructions);

        // Act
        accumulator.Feed(instructions[0]);
        accumulator.Feed(instructions[1]);

        // Assert
        accumulator.HasValue.Should().BeFalse();
        accumulator.TrackedRegister.Should().Be(default);
    }

    [Fact]
    public void MovzThenAddWritingOtherRegister_ShouldKeepValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        var rawInstructions = new[]
        {
            MOVZ(X0, 0x1000),    // movz x0, #0x1000
            ADD(X1, X2, 0x100),  // add x1, x2, #0x100
        };
        var instructions = rawInstructions.ToArm64Instructions();
        PrintInstructions(instructions);

        // Act
        accumulator.Feed(instructions[0]);
        accumulator.Feed(instructions[1]);

        // Assert
        accumulator.HasValue.Should().BeTrue();
        accumulator.Value.Should().Be(0x1000UL);
        accumulator.TrackedRegister.Should().Be(X0);
    }
}
