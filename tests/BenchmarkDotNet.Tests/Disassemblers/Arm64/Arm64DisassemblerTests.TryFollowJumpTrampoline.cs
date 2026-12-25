using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64RegisterW;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64DisassemblerTests : Arm64DisassemblerTestBase
{
    private const int DmbIshldOffset = 4;

    [Fact]
    public void TryFollowJumpTrampoline_B()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.B(0x10000), // b 0x10000
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(BaseAddress + 0x10000);
    }

    [Fact]
    public void TryFollowJumpTrampoline_B_MinusOffset()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.B(-0x10000), // b 0x10000
        };

        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(BaseAddress - 0x10000);
    }

    [Fact]
    public void TryFollowJumpTrampoline_StubPrecode()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(X10, 0x10000), // ldr x10, #0x10000
            Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
            Arm64InstructionFactory.BR(X10),           // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        const ulong MdSlotAddress = BaseAddress + DmbIshldOffset + 0x10000;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .AddPointer(MdSlotAddress, ExpectedResultAddress)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(ExpectedResultAddress);
    }


    [Fact]
    public void TryFollowJumpTrampoline_StubPrecode_WithoutDmbIshLd()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.LDR(X10, 0x10000), // ldr x10, #0x10000
            Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
            Arm64InstructionFactory.BR(X10),           // br x10
        };

        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        const ulong MdSlotAddress = BaseAddress + 0x10000;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .AddPointer(MdSlotAddress, ExpectedResultAddress)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(ExpectedResultAddress);
    }

    [Fact]
    public void TryFollowJumpTrampoline_FixupPrecode()
    {
        // Arrange
        var rawInstructions = new uint[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(X11, 0x10000), // ldr x11, #0x10000
            Arm64InstructionFactory.BR(X11),           // br x11
            Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        const ulong MdSlotAddress = BaseAddress + DmbIshldOffset + 0x10000;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .AddPointer(MdSlotAddress, ExpectedResultAddress)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(ExpectedResultAddress);
    }

    [Fact]
    public void TryFollowJumpTrampoline_CallCountingStub()
    {
        // Arrange
        var rawInstructions = new uint[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD),          // dmb ishld
            Arm64InstructionFactory.LDR(X9, 0x10000),                                   // ldr x9, #0x10000
            Arm64InstructionFactory.LDRH(W10, new Arm64ImmediateMemoryAccessor(X9, 0)), // ldrh w10, [x9]
            Arm64InstructionFactory.SUBS(W10, W10, 1),                                  // subs w10, w10, #1
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        const ulong CountSlotAddress = BaseAddress + DmbIshldOffset + 0x10000 + 8;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .AddPointer(CountSlotAddress, ExpectedResultAddress)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeTrue();
        target.Should().Be(ExpectedResultAddress);
    }

    // TODO: Need to confirm .NET JIT specification later.
    // Currently TryFollowJumpTrampoline is not support FixupPrecode with pre-backpatch form.
    // See: https://github.com/dotnet/BenchmarkDotNet/pull/3245#discussion_r3961711836
    [Fact]
    public void TryFollowJumpTrampoline_FixupPrecodeCode_Fixup_ShouldReturnFalse()
    {
        // Arrange
        var rawInstructions = new uint[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(X12, 0x10000), // ldr x12, #0x10000
            Arm64InstructionFactory.LDR(X11, 0x20000), // ldr x11, #0x20000
            Arm64InstructionFactory.BR(X11),           // br x11
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        const ulong MdSlotAddress = BaseAddress + DmbIshldOffset + 0x10000;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .AddPointer(MdSlotAddress, ExpectedResultAddress)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeFalse();
    }


    [Fact]
    public void TryFollowJumpTrampoline_NonStubHead_ShouldReturnFalse()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD),  // dmb ishld
            Arm64InstructionFactory.BL(0x10000), // BL instruction is not handled as StubHead
            Arm64InstructionFactory.NOP(),
            Arm64InstructionFactory.NOP(),
            Arm64InstructionFactory.NOP(),
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
          .AddInstructions(BaseAddress, rawInstructions)
          .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void TryFollowJumpTrampoline_ShortRead_ShouldReturnFalse()
    {
        // Arrange
        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddBytes(BaseAddress, new byte[] { 0x00, 0x00 })
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeFalse();
        target.Should().Be(0);
    }

    [Fact]
    public void TryFollowJumpTrampoline_StubPrecode_UnreadableTarget_ShouldReturnFalse()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
            Arm64InstructionFactory.LDR(X10, 0x10000), // ldr x10, #0x10000
            Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
            Arm64InstructionFactory.BR(X10),           // br x10
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = DummyBaseAddress;
        using var clrRuntime = new MockMemory()
           .AddInstructions(BaseAddress, rawInstructions)
           .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        // Act
        var helper = new Arm64DisassemblerHelper();
        var result = helper.TryFollowJumpTrampoline(state, BaseAddress, out var target);

        // Assert
        result.Should().BeFalse();
        target.Should().Be(0);
    }
}
