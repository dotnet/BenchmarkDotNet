using AsmArm64;
using AwesomeAssertions;
using Arm64Disassembler = BenchmarkDotNet.Disassemblers.Arm64Disassembler;
using Arm64RegisterX = AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64DisassemblerTests
{
    [Fact]
    public void TryReadStubHead()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD),  // dmb ishld
            Arm64InstructionFactory.LDR(Arm64RegisterX.X10, 0x100),             // ldr x10 0x100
            Arm64InstructionFactory.LDR(Arm64RegisterX.X12, 0x200),             // ldr x12 0x200
            Arm64InstructionFactory.BR(Arm64RegisterX.X10),                     // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var dataReader = clrRuntime.DataTarget.DataReader;

        // Act
        var result = Arm64Disassembler.TryReadStubHead(
            dataReader,
            BaseAddress,
            out ulong parseBase,
            out uint instr0,
            out uint instr1,
            out uint instr2);

        // Assert
        result.Should().BeTrue();
        parseBase.Should().Be(BaseAddress + 4); // Skip `dmb ishld` instruction
        instr0.Should().Be(rawInstructions[1]); // ldr x10 0x100
        instr1.Should().Be(rawInstructions[2]); // ldr x12 0x200
        instr2.Should().Be(rawInstructions[3]); // br x10
    }

    [Fact]
    public void TryReadStubHead_PreDotNet10()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.LDR(Arm64RegisterX.X10, 0x100), // ldr x10 0x100
            Arm64InstructionFactory.LDR(Arm64RegisterX.X12, 0x200), // ldr x12 0x200
            Arm64InstructionFactory.BR(Arm64RegisterX.X10),         // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var dataReader = clrRuntime.DataTarget.DataReader;

        // Act
        var result = Arm64Disassembler.TryReadStubHead(
            dataReader,
            BaseAddress,
            out ulong parseBase,
            out uint instr0,
            out uint instr1,
            out uint instr2);

        // Assert
        result.Should().BeTrue();
        parseBase.Should().Be(BaseAddress);
        instr0.Should().Be(rawInstructions[0]); // ldr x10 0x100
        instr1.Should().Be(rawInstructions[1]); // ldr x12 0x200
        instr2.Should().Be(rawInstructions[2]); // br x10
    }

    [Fact]
    public void TryReadStubHead_InsufficientInstructions_ShouldReturnFalse()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(Arm64RegisterX.X10, 0x100),            // ldr x10 0x100
            Arm64InstructionFactory.LDR(Arm64RegisterX.X12, 0x200),            // ldr x12 0x200
            // Arm64InstructionFactory.BR(Arm64RegisterX.X10),                 // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var dataReader = clrRuntime.DataTarget.DataReader;

        // Act
        var result = Arm64Disassembler.TryReadStubHead(
            dataReader,
            BaseAddress,
            out ulong parseBase,
            out uint instr0,
            out uint instr1,
            out uint instr2);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void TryReadStubHead_PreDotNet10_InsufficientInstructions_ShouldReturnFalse()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.LDR(Arm64RegisterX.X10, 0x100), // ldr x10 0x100
            Arm64InstructionFactory.LDR(Arm64RegisterX.X12, 0x200), // ldr x12 0x200
            // Arm64InstructionFactory.BR(Arm64RegisterX.X10),      // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var dataReader = clrRuntime.DataTarget.DataReader;

        // Act
        var result = Arm64Disassembler.TryReadStubHead(
            dataReader,
            BaseAddress,
            out ulong parseBase,
            out uint instr0,
            out uint instr1,
            out uint instr2);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void TryReadStubHead_WithPartialReads_ShouldReturnTrue()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(Arm64RegisterX.X10, 0x100),             // ldr x10 0x100
            Arm64InstructionFactory.LDR(Arm64RegisterX.X12, 0x200),             // ldr x12 0x200
            Arm64InstructionFactory.BR(Arm64RegisterX.X10),                     // br x10
        };
        var bytes = rawInstructions.ToLittleEndianBytes();
        var offset = 0;
        var dataReader = new MockDataReader(
            read: (ulong _, Span<byte> buffer) =>
            {
                var count = Math.Min(Math.Min(5, buffer.Length), bytes.Length - offset);
                if (count <= 0)
                    return 0;
                bytes.AsSpan(offset, count).CopyTo(buffer);
                offset += count;
                return count;
            },
            tryReadPointer: (ulong _, out ulong value) =>
            {
                value = 0;
                return false;
            });

        // Act
        var result = Arm64Disassembler.TryReadStubHead(
            dataReader,
            DummyBaseAddress,
            out ulong parseBase,
            out uint instr0,
            out uint instr1,
            out uint instr2);

        // Assert
        result.Should().BeTrue();
        parseBase.Should().Be(DummyBaseAddress + 4);
        instr0.Should().Be(rawInstructions[1]);
        instr1.Should().Be(rawInstructions[2]);
        instr2.Should().Be(rawInstructions[3]);
    }
}
