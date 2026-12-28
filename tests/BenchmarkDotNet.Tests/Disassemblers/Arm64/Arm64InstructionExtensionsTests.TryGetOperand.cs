using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionExtensionsTests
{
    [Fact]
    public void TryGetOperand_Register_ShouldReturnRegister()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X1, 5));

        // Act
        var result = instruction.TryGetOperand(1, out Arm64RegisterOperand registerOperand);

        // Assert
        result.Should().BeTrue();
        registerOperand.Value.Should().Be(X1);
    }

    [Fact]
    public void TryGetOperand_Immediate_ShouldReturnImmediate()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X1, 5));

        // Act
        var result = instruction.TryGetOperand(2, out Arm64ImmediateOperand immediateOperand);

        // Assert
        result.Should().BeTrue();
        immediateOperand.Value.Should().Be(5L);
    }

    [Fact]
    public void TryGetOperand_Label_ShouldReturnLabel()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(B(0x100));

        // Act
        var result = instruction.TryGetOperand(0, out Arm64LabelOperand labelOperand);

        // Assert
        result.Should().BeTrue();
        labelOperand.Offset.Should().Be(0x100L);
    }

    [Fact]
    public void TryGetOperand_Shift_ShouldReturnShift()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X0, 0x05, amount: 12));

        // Act
        var result = instruction.TryGetOperand(3, out Arm64ShiftOperand shiftOperand);

        // Assert
        result.Should().BeTrue();
        shiftOperand.ShiftKind.Should().Be(Arm64ShiftKind.LSL);
        shiftOperand.Amount.Should().Be((byte) 12);
    }

    [Fact]
    public void TryGetOperand_Enum_ShouldReturnEnum()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(B(Arm64ConditionalKind.EQ, 0x100));

        // Act
        var result = instruction.TryGetOperand(0, out Arm64EnumOperand enumOperand);

        // Assert
        result.Should().BeTrue();
        enumOperand.AsConditional.Should().Be(Arm64ConditionalKind.EQ);
    }

    [Fact]
    public void TryGetOperand_Memory_ShouldReturnMemory()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(LDR(X1, new Arm64ImmediateMemoryAccessor(X0, 0)));

        // Act
        var result = instruction.TryGetOperand(1, out Arm64MemoryOperand memoryOperand);

        // Assert
        result.Should().BeTrue();
        memoryOperand.Accessor.BaseRegister.Should().Be(X0);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(99)]
    public void TryGetOperand_OutOfRangeIndex_ShouldReturnFalse(int index)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X1, 5));

        // Act
        var result = instruction.TryGetOperand(index, out Arm64RegisterOperand registerOperand);

        // Assert
        result.Should().BeFalse();
        registerOperand.Value.Should().Be(default(Arm64RegisterAny));
    }

    [Fact]
    public void TryGetOperand_KindMismatch_ShouldReturnFalse()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X1, 5));

        // Act
        var result = instruction.TryGetOperand(2, out Arm64RegisterOperand registerOperand);

        // Assert
        result.Should().BeFalse();
        registerOperand.Value.Should().Be(default(Arm64RegisterAny));
    }
}
