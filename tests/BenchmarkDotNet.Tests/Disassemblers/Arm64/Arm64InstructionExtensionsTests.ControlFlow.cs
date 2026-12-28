using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64ConditionalKind;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionExtensionsTests
{
    [Theory]
    [MemberData(nameof(TestData.ConditionalBranchInstructions), MemberType = typeof(TestData))]
    public void IsConditionalBranch_Conditional_ShouldReturnTrue(uint rawInstruction)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.IsConditionalBranch();

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.NonConditionalBranchInstructions), MemberType = typeof(TestData))]
    public void IsConditionalBranch_NonConditional_ShouldReturnFalse(uint rawInstruction)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.IsConditionalBranch();

        // Assert
        result.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(TestData.UnconditionalControlFlowInstructions), MemberType = typeof(TestData))]
    public void IsUnconditionalControlFlow_Unconditional_ShouldReturnTrue(uint rawInstruction)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.IsUnconditionalControlFlow();

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.NonControlFlowInstructions), MemberType = typeof(TestData))]
    public void IsUnconditionalControlFlow_NonControlFlow_ShouldReturnFalse(uint rawInstruction)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.IsUnconditionalControlFlow();

        // Assert
        result.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(TestData.LdrFromTrackedRegisterInstructions), MemberType = typeof(TestData))]
    public void IsLdrFromTrackedRegister(uint rawInstruction, bool expected)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.IsLdrFromTrackedRegister(X0);

        // Assert
        result.Should().Be(expected);
    }

    public static partial class TestData
    {
        public static readonly TheoryData<uint> ConditionalBranchInstructions =
        [
            CBZ(X0, 0x100),
            CBNZ(X0, 0x100),
            TBZ(X0, imm: 0x10, 0x100),
            TBNZ(X0, imm: 0x10, 0x100),
            B(EQ, 0x100),
        ];

        public static readonly TheoryData<uint> NonConditionalBranchInstructions =
        [
            B(0x100),
            B(AL, 0x100),
            ADD(X0, X0, 1),
            RET(),
            PACIASP(),
            0xD503245F, // bti c
        ];

        public static readonly TheoryData<uint> UnconditionalControlFlowInstructions =
        [
            B(0x100),
            BL(0x100),
            BLR(X0),
            BR(X0),
            RET(),
            BRAA(X0, X1),
            BLRAAZ(X0),
            RETAA(),
        ];

        public static readonly TheoryData<uint> NonControlFlowInstructions =
        [
            ADD(X0, X0, 1),
            MOVZ(X0, 0x1234),
            NOP(),
            PACIASP(),
            XPACLRI(),
        ];

        public static readonly TheoryData<uint, bool> LdrFromTrackedRegisterInstructions = new()
        {
            { LDR(X1, new Arm64ImmediateMemoryAccessor(X0, 0)), true },
            { LDR(X0, new Arm64ImmediateMemoryAccessor(X0, 0)), true },
            { LDR(X1, new Arm64ImmediateMemoryAccessor(X1, 0)), false },
            { LDR(X1, new Arm64ImmediateMemoryAccessor(X0, 8)), false },
            { LDR(X1, new Arm64RegisterXExtendMemoryAccessor(X0, X1, new Arm64MemoryExtend())), false },
            { LDR(X1, 0x100), false },
            { STR(X1, new Arm64ImmediateMemoryAccessor(X0, 0)), false },
            { ADD(X1, X0, X0), false },
        };
    }
}
