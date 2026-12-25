using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionExtensionsTests
{
    [Theory]
    [InlineData(0x1234UL, 0x1000UL)]
    [InlineData(0x1000UL, 0x1000UL)]
    [InlineData(0x1FFFUL, 0x1000UL)]
    public void GetTargetAddressBase_Adrp_ShouldAlignToContainingPage(ulong instructionAddress, ulong expected)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(ADRP(X0, 0x2000));

        // Act
        var result = instruction.GetTargetAddressBase(instructionAddress);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(0x1234UL, 0x1234UL)]
    [InlineData(0x1000UL, 0x1000UL)]
    public void GetTargetAddressBase_NonAdrp_ShouldReturnInstructionAddress(ulong instructionAddress, ulong expected)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(B(0x100));

        // Act
        var result = instruction.GetTargetAddressBase(instructionAddress);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(TestData.TargetAddressCases), MemberType = typeof(TestData))]
    public void GetTargetAddress_ShouldResolveWithWraparound(uint rawInstruction, ulong instructionAddress, long labelOffset, ulong expected)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.GetTargetAddress(instructionAddress, labelOffset);

        // Assert
        result.Should().Be(expected);
    }

    public static partial class TestData
    {
        public static readonly TheoryData<uint, ulong, long, ulong> TargetAddressCases = new()
        {
            { ADRP(X0, 0x2000), 0x1234UL, 0x2000L, 0x3000UL },
            { ADRP(X0, -0x1000), 0x1234UL, -0x1000L, 0x0UL },
            { B(0x100), 0x1000UL, -0x200L, 0xE00UL },
            { B(0x100), 0x1000UL, -0x2000L, 0xFFFFFFFFFFFFF000UL },
        };
    }
}
