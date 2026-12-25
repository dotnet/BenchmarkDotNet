using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterSP;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionExtensionsTests
{
    [Fact]
    public void GetWrittenRegisters_AddImmediate_ShouldReturnDestination()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADD(X0, X1, 5));

        // Act
        var result = instruction.GetWrittenRegisters().ToArray();

        // Assert
        result.Should().ContainSingle().Which.Should().Be(X0);
    }

    [Fact]
    public void GetWrittenRegisters_Ldp_ShouldReturnBothDestinations()
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(LDP(X0, X1, new Arm64ImmediateMemoryAccessor(SP, 0x10)));

        // Act
        var result = instruction.GetWrittenRegisters().ToArray();

        // Assert
        result.Should().Equal((Arm64RegisterAny) X0, (Arm64RegisterAny) X1);
    }

    [Theory]
    [MemberData(nameof(TestData.NoWrittenRegisterInstructions), MemberType = typeof(TestData))]
    public void GetWrittenRegisters_NoDestinationWrite_ShouldBeEmpty(uint rawInstruction)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.GetWrittenRegisters().ToArray();

        // Assert
        result.Should().BeEmpty();
    }

    public static partial class TestData
    {
        public static readonly TheoryData<uint> NoWrittenRegisterInstructions =
        [
            CMP(X0, X1),
            STR(X0, new Arm64ImmediateMemoryAccessor(X1, 0)),
            RET(),
            NOP(),
        ];
    }
}
