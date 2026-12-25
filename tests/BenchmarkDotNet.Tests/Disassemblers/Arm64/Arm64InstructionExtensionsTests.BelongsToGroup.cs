using AsmArm64;
using AwesomeAssertions;
using BenchmarkDotNet.Disassemblers;
using static AsmArm64.Arm64ConditionalKind;
using static AsmArm64.Arm64InstructionFactory;
using static AsmArm64.Arm64RegisterW;
using static AsmArm64.Arm64RegisterX;

namespace BenchmarkDotNet.Tests.Disassemblers.Arm64;

public partial class Arm64InstructionExtensionsTests
{
    [Theory]
    [MemberData(nameof(TestData.JumpInstructions), MemberType = typeof(TestData))]
    public void BelongsToGroup_Jump(uint rawInstruction)
    {
        // Arrange
        var groupId = Arm64InstructionGroupId.ARM64_GRP_JUMP;
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.BelongsToGroup(groupId);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.CallInstructions), MemberType = typeof(TestData))]
    public void BelongsToGroup_Call(uint rawInstruction)
    {
        // Arrange
        var groupId = Arm64InstructionGroupId.ARM64_GRP_CALL;
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.BelongsToGroup(groupId);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.RetInstructions), MemberType = typeof(TestData))]
    public void BelongsToGroup_Ret(uint rawInstruction)
    {
        // Arrange
        var groupId = Arm64InstructionGroupId.ARM64_GRP_RET;
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.BelongsToGroup(groupId);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.BranchRelativeInstructions), MemberType = typeof(TestData))]
    public void BelongsToGroup_BranchRelative(uint rawInstruction)
    {
        // Arrange
        var groupId = Arm64InstructionGroupId.ARM64_GRP_BRANCH_RELATIVE;
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.BelongsToGroup(groupId);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TestData.NonMemberInstructions), MemberType = typeof(TestData))]
    public void BelongsToGroup_NonMember_ShouldReturnFalse(uint rawInstruction, Arm64InstructionGroupId groupId)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(rawInstruction);

        // Act
        var result = instruction.BelongsToGroup(groupId);

        // Assert
        result.Should().BeFalse();
    }

    [Theory]
    [InlineData(Arm64InstructionGroupId.Invalid)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_INT)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_PRIVILEGE)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_CRYPTO)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_FPARMV8)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_NEON)]
    [InlineData(Arm64InstructionGroupId.ARM64_GRP_CRC)]
    public void BelongsToGroup_UnsupportedGroup_ShouldThrow(Arm64InstructionGroupId groupId)
    {
        // Arrange
        var instruction = Arm64Instruction.Decode(B(0x100));

        // Act
        System.Action act = () => instruction.BelongsToGroup(groupId);

        // Assert
        act.Should().Throw<NotSupportedException>();
    }

    public static partial class TestData
    {
        // Following instructions is based on
        // Capstone's group mapping at https://github.com/capstone-engine/capstone/blob/6.0.0-Alpha10/arch/AArch64/AArch64GenCSMappingInsn.inc
        public static readonly TheoryData<uint> JumpInstructions =
        [
            B(0x100),                   // B_only_branch_imm:
            B(EQ, 0x100),               // B_only_condbranch:
            BC(EQ, 0x100),              // BC_only_condbranch:
            BR(X0),                     // BR_64_branch_reg:
            BRAA(X0, X1),               // BRAA_64p_branch_reg:
            BRAAZ(X0),                  // BRAAZ_64_branch_reg:
            BRAB(X0, X1),               // BRAB_64p_branch_reg:
            BRABZ(X0),                  // BRABZ_64_branch_reg:
            CBNZ(W0, 0x100),            // CBNZ_32_compbranch:
            CBNZ(X0, 0x100),            // CBNZ_64_compbranch:
            CBZ(W0, 0x100),             // CBZ_32_compbranch:
            CBZ(X0, 0x100),             // CBZ_64_compbranch:
            DRPS(),                     // DRPS_64e_branch_reg:
            ERET(),                     // ERET_64e_branch_reg:
            ERETAA(),                   // ERETAA_64e_branch_reg:
            ERETAB(),                   // ERETAB_64e_branch_reg:
            RET(X0),                    // RET_64r_branch_reg:
            RETAA(),                    // RETAA_64e_branch_reg:
            RETAASPPCR(X0),             // RETAASPPCR_64m_branch_reg:
            RETAASPPC(-0x100),          // RETAASPPC_only_miscbranch:
            RETAB(),                    // RETAB_64e_branch_reg:
            RETABSPPCR(X0),             // RETABSPPCR_64m_branch_reg:
            RETABSPPC(-0x100),          // RETABSPPC_only_miscbranch:
            TBNZ(X0, imm: 0x10, 0x100), // TBNZ_only_testbranch:
            TBZ(X0, imm: 0x10, 0x100),  // TBZ_only_testbranch:
        ];

        public static readonly TheoryData<uint> CallInstructions =
        [
            BL(0x100),     // BL_only_branch_imm
            BLR(X0),       // BLR_64_branch_reg
            BLRAA(X0, X1), // BLRAA_64p_branch_reg
            BLRAB(X0, X1), // BLRAB_64p_branch_reg
            BLRAAZ(X0),    // BLRAAZ_64_branch_reg
            BLRABZ(X0),    // BLRABZ_64_branch_reg
            HVC(0x100),    // HVC_ex_exception
            SMC(0x100),    // HVC_ex_exception
            SVC(0x100),    // SVC_ex_exception
        ];

        public static readonly TheoryData<uint> RetInstructions =
        [
            DRPS(),            // DRPS_64e_branch_reg:
            ERET(),            // ERET_64e_branch_reg:
            ERETAA(),          // ERETAA_64e_branch_reg:
            ERETAB(),          // ERETAB_64e_branch_reg:
            RET(X0),           // RET_64r_branch_reg:
            RETAA(),           // RETAA_64e_branch_reg:
            RETAASPPCR(X0),    // RETAASPPCR_64m_branch_reg:
            RETAASPPC(-0x100), // RETAASPPC_only_miscbranch:
            RETAB(),           // RETAB_64e_branch_reg:
            RETABSPPCR(X0),    // RETABSPPCR_64m_branch_reg:
            RETABSPPC(-0x100), // RETABSPPC_only_miscbranch:
        ];

        public static readonly TheoryData<uint> BranchRelativeInstructions =
        [
            B(0x100),                        // B_only_branch_imm
            B(EQ, 0x100),                    // B_only_condbranch
            BC(NE, 0x100),                   // BC_only_condbranch
            BL(0x100),                       // BL_only_branch_imm
            CBNZ(W0, 0x100),                 // CBNZ_32_compbranch
            CBNZ(X0, 0x100),                 // CBNZ_64_compbranch
            CBZ(W0, 0x100),                  // CBZ_32_compbranch
            CBZ(X0, 0x100),                  // CBZ_64_compbranch
            RETAASPPC(-0x100),               // RETAASPPC_only_miscbranch
            RETABSPPC(-0x100),               // RETABSPPC_only_miscbranch
            TBNZ(X0, imm:0x10, label: 0x20), // TBNZ_only_testbranch
            TBZ(X0, imm:0x10, label: 0x20),  // TBZ_only_testbranch
        ];

        public static readonly TheoryData<uint, Arm64InstructionGroupId> NonMemberInstructions = new()
        {
            { ADD(X0, X0, 1), Arm64InstructionGroupId.ARM64_GRP_JUMP },
            { ADD(X0, X0, 1), Arm64InstructionGroupId.ARM64_GRP_CALL },
            { ADD(X0, X0, 1), Arm64InstructionGroupId.ARM64_GRP_RET },
            { ADD(X0, X0, 1), Arm64InstructionGroupId.ARM64_GRP_BRANCH_RELATIVE },
            { BL(0x100), Arm64InstructionGroupId.ARM64_GRP_JUMP },
            { B(0x100), Arm64InstructionGroupId.ARM64_GRP_CALL },
            { RET(X0), Arm64InstructionGroupId.ARM64_GRP_CALL },
            { RET(X0), Arm64InstructionGroupId.ARM64_GRP_BRANCH_RELATIVE },
            { BRAA(X0, X1), Arm64InstructionGroupId.ARM64_GRP_BRANCH_RELATIVE },
            { BLRAA(X0, X1), Arm64InstructionGroupId.ARM64_GRP_JUMP },
            { PACIASP(), Arm64InstructionGroupId.ARM64_GRP_JUMP },
            { PACIASP(), Arm64InstructionGroupId.ARM64_GRP_CALL },
            { PACIASP(), Arm64InstructionGroupId.ARM64_GRP_RET },
            { PACIASP(), Arm64InstructionGroupId.ARM64_GRP_BRANCH_RELATIVE },
        };
    }
}
