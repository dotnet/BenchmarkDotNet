using AsmArm64;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Disassemblers;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionFormatterTests : Arm64DisassemblerTestBase
{
    private static readonly Iced.Intel.FormatterOptions IcedDefaultFormatterOptions = new()
    {
        FirstOperandCharIndex = 10, // Use DisassemblyDiagnoserConfig default config value.
    };

    private static readonly Iced.Intel.FormatterOptions IcedEmptyFormatterOptions = new();

    private static readonly Arm64InstructionFormattingOptions FormattingOptions = Arm64InstructionFormatter.DefaultFormattingOptions;

    public Arm64InstructionFormatterTests(ITestOutputHelper output)
        : base(output)
    {
    }

    [Theory]
    [MemberData(nameof(TestData.TestData01), MemberType = typeof(TestData))]
    public void FormatInstruction(uint rawInstruction, string expected)
    {
        // Arrange
        var asm = rawInstruction.ToArm64Asm(address: 0);

        // Act
        var result = asm.Format(new FormatterOptions());

        // Assert
        result.Should().Be(expected);

        // Verify AsmArm64 compatibility
        var instruction = rawInstruction.ToAsmArm64Instruction();
        var text = instruction.ToString(AsmArm64FormattingOptions);

        text.Should().Be(expected);
    }

    [Fact]
    public void FormatInstruction_IntroDisassembly_SumLocal()
    {
        // Arrange
        var rawInstructions = new[]
        {
            Arm64InstructionFactory.STP(X29, X30, new Arm64ImmediateMemoryAccessor(Arm64RegisterSP.SP, -0x10).Pre),
            Arm64InstructionFactory.MOV(X29, Arm64RegisterSP.SP),
            Arm64InstructionFactory.LDR(X0, new Arm64ImmediateMemoryAccessor(X0, 8)),
            Arm64InstructionFactory.MOV(W1, WZR),
            Arm64InstructionFactory.LDR(W2, new Arm64ImmediateMemoryAccessor(X0, 8)),
            Arm64InstructionFactory.CMP(W2, 0),
            Arm64InstructionFactory.B(Arm64ConditionalKind.LE, 24),
            Arm64InstructionFactory.ADD(X0, X0, 0x10),
            // M00_L00:
            Arm64InstructionFactory.LDR(W3, new Arm64BaseMemoryAccessor(X0), 4),
            Arm64InstructionFactory.ADD(W1, W3, W1),
            Arm64InstructionFactory.SUB(W2, W2, 1),
            Arm64InstructionFactory.CBNZ(W2, -12),
            // M00_L01:
            Arm64InstructionFactory.MOV(W0, W1),
            Arm64InstructionFactory.LDP(X29, X30, new Arm64BaseMemoryAccessor(Arm64RegisterSP.SP), 0x10),
            Arm64InstructionFactory.RET(),
        };
        PrintInstructions(rawInstructions);

        const ulong BaseAddress = 0xFF01097000A0;
        var symbols = new Dictionary<ulong, string>
        {
            [0xFF01097000C0] = "M00_L00",
            [0xFF01097000D0] = "M00_L01",
        };
        Arm64Asm[] asms = GetArm64Asms(rawInstructions, BaseAddress, symbols);

        // Act
        List<string> results = new();
        foreach (var asm in asms)
        {
            var result = Arm64InstructionFormatter.Format(asm, DefaultFormatterOptions, printInstructionAddresses: true, pointerSize: 8, symbols);
            results.Add(result);
        }

        // Assert
        results.Should().BeEquivalentTo(
        [
            "FF01097000A0 stp       x29, x30, [sp, #-0x10]!",
            "FF01097000A4 mov       x29, sp",
            "FF01097000A8 ldr       x0, [x0, #8]",
            "FF01097000AC mov       w1, wzr",
            "FF01097000B0 ldr       w2, [x0, #8]",
            "FF01097000B4 cmp       w2, #0",
            "FF01097000B8 b.le      M00_L01",
            "FF01097000BC add       x0, x0, #0x10",
            // M00_L00:
            "FF01097000C0 ldr       w3, [x0], #4",
            "FF01097000C4 add       w1, w3, w1",
            "FF01097000C8 sub       w2, w2, #1",
            "FF01097000CC cbnz      w2, M00_L00",
            // M00_L01:
            "FF01097000D0 mov       w0, w1",
            "FF01097000D4 ldp       x29, x30, [sp], #0x10",
            "FF01097000D8 ret",
        ], options => options.WithStrictOrdering());
    }

    private static Arm64Asm[] GetArm64Asms(uint[] rawInstructions, ulong baseAddress, Dictionary<ulong, string> symbols)
    private static Arm64Asm[] Decode(
        uint[] rawInstructions,
        ulong baseAddress,
        Dictionary<ulong, string> symbols)
    {
        using var clrRuntime = CreateMockClrRuntime();
        var state = new State(clrRuntime, DummyTargetFrameworkVersion);
        foreach (var symbol in symbols)
        {
            state.AddressToNameMapping.Add(symbol.Key, symbol.Value);
        }

        var bytes = rawInstructions.ToLittleEndianBytes();
        var helper = new Arm64DisassemblerHelper();
        return helper.Decode(bytes, baseAddress, state, depth: 0, DummyCurrentMethod, DisassemblySyntax.Masm);
    }

    private static Arm64Asm ToArm64Asm(
        uint rawInstruction,
        ulong address,
        ulong? referencedAddress = null,
        bool isReferencedAddressIndirect = false)
    {
        if (referencedAddress <= ushort.MaxValue)
            referencedAddress = null;

        return new Arm64Asm
        {
            InstructionPointer = address,
            RawInstruction = rawInstruction,
            ReferencedAddress = referencedAddress,
            IsReferencedAddressIndirect = isReferencedAddressIndirect,
            DisassembleSyntax = DisassembleSyntax.Gas,
        };
    }

    private static string Format(
        Arm64Asm asm,
        Iced.Intel.FormatterOptions? formatterOptions = null,
        bool printInstructionAddresses = false,
        Dictionary<ulong, string>? addressMappings = null)
    {
        formatterOptions ??= IcedEmptyFormatterOptions;
        return Arm64InstructionFormatter.Format(asm, formatterOptions, printInstructionAddresses, pointerSize: 8, addressMappings ?? []);
    }
}
