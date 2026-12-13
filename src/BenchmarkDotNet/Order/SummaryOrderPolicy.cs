namespace BenchmarkDotNet.Order
{
    public enum SummaryOrderPolicy
    {
        Default,
        FastestToSlowest,
        SlowestToFastest,
        Method,
        Declared,
    }
}
