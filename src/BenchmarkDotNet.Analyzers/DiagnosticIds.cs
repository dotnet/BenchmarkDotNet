namespace BenchmarkDotNet.Analyzers;

public static class DiagnosticIds
{
    public const string BenchmarkRunner_Run_TypeArgumentClassMissingBenchmarkMethods = "BDN1000";
    public const string BenchmarkRunner_Run_TypeArgumentClassMustBePublic = "BDN1001";
    public const string BenchmarkRunner_Run_TypeArgumentClassMustBeUnsealed = "BDN1002";
    public const string BenchmarkRunner_Run_TypeArgumentClassMustBeNonAbstract = "BDN1003";
    public const string BenchmarkRunner_Run_GenericTypeArgumentClassMustBeAnnotatedWithAGenericTypeArgumentsAttribute = "BDN1004";
    public const string General_BenchmarkClass_ClassWithGenericTypeArgumentsAttributeMustBeGeneric = "BDN1101";
    public const string General_BenchmarkClass_GenericTypeArgumentsAttributeMustHaveMatchingTypeParameterCount = "BDN1102";
    public const string General_BenchmarkClass_MethodMustBePublic = "BDN1103";
    public const string General_BenchmarkClass_MethodMustBeNonGeneric = "BDN1104";
    public const string General_BenchmarkClass_ClassMustBeNonStatic = "BDN1105";
    public const string General_BenchmarkClass_SingleNullArgumentToBenchmarkCategoryAttributeNotAllowed = "BDN1106";
    public const string General_BenchmarkClass_OnlyOneMethodCanBeBaseline = "BDN1107";
    public const string General_BenchmarkClass_OnlyOneMethodCanBeBaselinePerCategory = "BDN1108";
    public const string General_BenchmarkClass_RequiredMemberCannotBeSet = "BDN1109";
    public const string General_BenchmarkClass_ConstructorMustNotSetRequiredMembers = "BDN1110";
    public const string Attributes_GeneralParameterAttributes_MutuallyExclusiveOnField = "BDN1200";
    public const string Attributes_GeneralParameterAttributes_MutuallyExclusiveOnProperty = "BDN1201";
    public const string Attributes_GeneralParameterAttributes_FieldMustBePublic = "BDN1202";
    public const string Attributes_GeneralParameterAttributes_PropertyMustBePublic = "BDN1203";
    public const string Attributes_GeneralParameterAttributes_NotValidOnReadonlyField = "BDN1204";
    public const string Attributes_GeneralParameterAttributes_NotValidOnConstantField = "BDN1205";
    public const string Attributes_GeneralParameterAttributes_PropertyMustHavePublicSetter = "BDN1207";
    public const string Attributes_ParamsAttribute_MustHaveValues = "BDN1300";
    public const string Attributes_ParamsAttribute_MustHaveMatchingValueType = "BDN1301";
    public const string Attributes_ParamsAttribute_UnnecessarySingleValuePassedToAttribute = "BDN1302";
    public const string Attributes_ParamsAllValuesAttribute_NotAllowedOnFlagsEnumPropertyOrFieldType = "BDN1303";
    public const string Attributes_ParamsAllValuesAttribute_PropertyOrFieldTypeMustBeEnumOrBool = "BDN1304";
    public const string Attributes_ParamsSourceAttribute_CannotUseWriteOnlyProperty = "BDN1305";
    public const string Attributes_ParamsSourceAttribute_MustReturnEnumerable = "BDN1306";
    public const string General_Source_MethodMustNotHaveRequiredParameters = "BDN1307";
    public const string General_Source_AmbiguousEnumerableShape = "BDN1308";
    public const string General_Source_MethodMustNotBeGeneric = "BDN1310";
    public const string General_Source_ElementMustNotBeByRefLike = "BDN1311";
    public const string General_Source_ElementMayBeByRefLike = "BDN1312";
    public const string Attributes_GeneralArgumentAttributes_MethodWithoutAttributeMustHaveNoParameters = "BDN1400";
    public const string Attributes_ArgumentsAttribute_RequiresBenchmarkAttribute = "BDN1500";
    public const string Attributes_ArgumentsAttribute_MustHaveMatchingValueCount = "BDN1501";
    public const string Attributes_ArgumentsAttribute_MustHaveMatchingValueType = "BDN1502";
    public const string Attributes_ArgumentsAttribute_RequiresParameters = "BDN1503";
    public const string Attributes_ArgumentsSourceAttribute_MustReturnEnumerable = "BDN1504";
    public const string Attributes_ArgumentsSourceAttribute_MustYieldArgumentList = "BDN1505";
    public const string Attributes_ArgumentsSourceAttribute_MustMatchParametersForEveryTypeArgument = "BDN1506";
    public const string Attributes_ArgumentsSourceAttribute_MustYieldWhatParametersTake = "BDN1507";
    public const string Attributes_ArgumentsSourceAttribute_ShouldYieldValueTuple = "BDN1508";
    public const string Attributes_ArgumentsSourceAttribute_ShouldYieldParameterType = "BDN1509";
    public const string Attributes_BenchmarkCancellationAttribute_MustBeCancellationTokenType = "BDN1600";
    public const string Attributes_BenchmarkCancellationAttribute_FieldMustBePublic = "BDN1601";
    public const string Attributes_BenchmarkCancellationAttribute_PropertyMustBePublic = "BDN1602";
    public const string Attributes_BenchmarkCancellationAttribute_NotValidOnReadonlyField = "BDN1603";
    public const string Attributes_BenchmarkCancellationAttribute_PropertyMustHavePublicSetter = "BDN1604";
    public const string General_AsyncBenchmark_ShouldHaveCancellationToken = "BDN1605";
    public const string Attributes_SetupCleanup_MustNotReturnAsyncEnumerable = "BDN1700";
    public const string General_AwaitableAsyncEnumerable_AmbiguousReturnType = "BDN1701";
    public const string General_Job_RuntimeAndToolchainBothSet = "BDN1800";

    // Not a diagnostic. The id of the suppressor that hides CA1001 on benchmark classes.
    public const string Ca1001_BenchmarkClassOwnsDisposableFields = "BDNCA1001";
}
