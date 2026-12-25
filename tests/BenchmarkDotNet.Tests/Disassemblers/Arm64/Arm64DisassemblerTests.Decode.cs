using AsmArm64;
using AwesomeAssertions;
using AwesomeAssertions.Equivalency;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64DisassemblerTests : Arm64DisassemblerTestBase
{
    // Check Arm64Instruction equivalency by ToString output.
    private static EquivalencyOptions<Arm64Asm> ConfigureCustomEquivalency(EquivalencyOptions<Arm64Asm> options)
        => options
            .Using<Arm64Instruction>(ctx => ctx.Subject.ToString().Should().Be(ctx.Expectation.ToString()))
            .When(info => info.Path == "Instruction");

    [Fact]
    public void Decode()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.MOVZ(X1, 0x1234),             // movz x1, #0x1234
            Arm64InstructionFactory.MOVK(X1, 0x5678, amount: 16), // movk x1, #0x5678, lsl #16
            Arm64InstructionFactory.BR(X1),                       // br x1
        };
        PrintInstructions(rawInstructions);

        byte[] bytes = rawInstructions.ToLittleEndianBytes();

        const ulong MdSlotAddress = 0x5678_1234 + 8 + 0x20000;

        using var clrRuntime = new MockMemory()
            .AddInstructions(0x5678_1234,
            [
                Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
                Arm64InstructionFactory.LDR(X10, 0x10000), // ldr x10, #0x10000
                Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
                Arm64InstructionFactory.BR(X10),           // br x10
            ])
            .AddPointer(MdSlotAddress, ExpectedResultAddress)    // Called by TryResolvePrecode
            .AddJitHelperFunctionName(ExpectedResultAddress, "") // Called by TryTranslateAddressToName
            .AddMethodByInstructionPointer(ExpectedResultAddress, DummyTargetMethod)
            .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        ulong baseAddress = DummyBaseAddress;
        DisassemblySyntax syntax = DisassemblySyntax.Masm;

        // Act
        var helper = new Arm64DisassemblerHelper();
        var results = helper.Decode(bytes, baseAddress, state, depth: 0, DummyCurrentMethod, syntax);

        // Assert
        results.Length.Should().Be(rawInstructions.Length);

        // movz x1, #0x1234
        results[0].Should().BeEquivalentTo(new Arm64Asm
        {
            InstructionPointer = baseAddress,
            RawInstruction = rawInstructions[0],
            DisassembleSyntax = DisassembleSyntax.Gas,
            ReferencedAddress = null,
            IsReferencedAddressIndirect = false,
        }, ConfigureCustomEquivalency);

        // movk x1, #0x5678, lsl #16
        results[1].Should().BeEquivalentTo(new Arm64Asm
        {
            InstructionPointer = baseAddress + 4,
            RawInstruction = rawInstructions[1],
            DisassembleSyntax = DisassembleSyntax.Gas,
            ReferencedAddress = null,
            IsReferencedAddressIndirect = false,
        }, ConfigureCustomEquivalency);

        // br x1
        results[2].Should().BeEquivalentTo(new Arm64Asm
        {
            InstructionPointer = baseAddress + 8,
            RawInstruction = rawInstructions[2],
            DisassembleSyntax = DisassembleSyntax.Gas,
            ReferencedAddress = ExpectedResultAddress,
            IsReferencedAddressIndirect = true,
        }, ConfigureCustomEquivalency);

        state.HandledMethods.Should().BeEmpty(); // HandledMethods is added when disassembled. It's not set on decode timing.

        state.AddressToNameMapping.Should().BeEquivalentTo(new Dictionary<ulong, string>()
        {
            [ExpectedResultAddress] = DummyTargetMethod.MethodName,
        });
    }

    [Fact]
    public void Decode_AuthenticatedBranch()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.MOVZ(X1, 0x1234),             // movz x1, #0x1234
            Arm64InstructionFactory.MOVK(X1, 0x5678, amount: 16), // movk x1, #0x5678, lsl #16
            Arm64InstructionFactory.BLRAA(X1, X17),               // blraa x1, x17
        };
        PrintInstructions(rawInstructions);

        byte[] bytes = rawInstructions.ToLittleEndianBytes();

        const ulong MdSlotAddress = 0x5678_1234 + 8 + 0x20000;

        using var clrRuntime = new MockMemory()
            .AddInstructions(0x5678_1234,
            [
                Arm64InstructionFactory.DMB(Arm64BarrierOperationLimitKind.ISHLD), // dmb ishld
                Arm64InstructionFactory.LDR(X10, 0x10000), // ldr x10, #0x10000
                Arm64InstructionFactory.LDR(X12, 0x20000), // ldr x12, #0x20000
                Arm64InstructionFactory.BR(X10),           // br x10
            ])
            .AddPointer(MdSlotAddress, ExpectedResultAddress)
            .AddJitHelperFunctionName(ExpectedResultAddress, "")
            .AddMethodByInstructionPointer(ExpectedResultAddress, DummyTargetMethod)
            .ToMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);

        ulong baseAddress = DummyBaseAddress;

        // Act
        var helper = new Arm64DisassemblerHelper();
        var results = helper.Decode(bytes, baseAddress, state, depth: 0, DummyCurrentMethod, DisassemblySyntax.Masm);

        // Assert
        results.Length.Should().Be(rawInstructions.Length);
        results[2].Should().BeEquivalentTo(new Arm64Asm
        {
            InstructionPointer = baseAddress + 8,
            RawInstruction = rawInstructions[2],
            DisassembleSyntax = DisassembleSyntax.Gas,
            ReferencedAddress = ExpectedResultAddress,
            IsReferencedAddressIndirect = true,
        }, ConfigureCustomEquivalency);
    }

    [Fact]
    public void Decode_EmptyCode_ShouldReturnEmpty()
    {
        // Arrange
        using var clrRuntime = CreateMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);
        var helper = new Arm64DisassemblerHelper();

        // Act
        var results = helper.Decode([], DummyBaseAddress, state, depth: 0, DummyCurrentMethod, DisassemblySyntax.Masm);

        // Assert
        results.Should().BeEmpty();
    }

    [Fact]
    public void Decode_TrailingPartialBytes_ShouldIgnoreIncompleteInstruction()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.NOP(), // nop
        };
        var bytes = rawInstructions.ToLittleEndianBytes()
            .Concat(new byte[] { 0xFF, 0xFF })
            .ToArray();
        using var clrRuntime = CreateMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);
        var helper = new Arm64DisassemblerHelper();

        // Act
        var results = helper.Decode(bytes, DummyBaseAddress, state, depth: 0, DummyCurrentMethod, DisassemblySyntax.Masm);

        // Assert
        results.Length.Should().Be(1);
        results[0].RawInstruction.Should().Be(rawInstructions[0]);
        results[0].InstructionPointer.Should().Be(DummyBaseAddress);
    }
}
