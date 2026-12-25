using AwesomeAssertions;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

// Pointer authentication (PAC) instruction tests.
// RyuJIT emits hint-space PACIASP/AUTIASP (PACIBSP/AUTIBSP on Windows) in prologs/epilogues
// when DOTNET_JitPacEnabled=1. These have no operands, so they do not disturb tracking.
public partial class Arm64RegisterValueAccumulatorTests
{
    [Fact]
    public void MovzThenPaciasp_ShouldKeepValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        var rawInstructions = new[]
        {
            MOVZ(X0, 0x1000), // movz x0, #0x1000
            PACIASP(),        // paciasp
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

    [Fact]
    public void MovzThenXpaclri_ShouldKeepValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        var rawInstructions = new[]
        {
            MOVZ(X0, 0x1000), // movz x0, #0x1000
            XPACLRI(),        // xpaclri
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

    [Fact]
    public void MovzThenPaciaTrackedRegister_ShouldResetValue()
    {
        // Arrange
        var accumulator = CreateValueAccumulator();
        var rawInstructions = new[]
        {
            MOVZ(X0, 0x1000),   // movz x0, #0x1000
            PACIA(X0, X1),      // pacia x0, x1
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
}
