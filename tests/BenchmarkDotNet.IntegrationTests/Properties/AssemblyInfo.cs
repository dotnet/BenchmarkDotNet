using BenchmarkDotNet.IntegrationTests.Xunit;
using Xunit.Sdk;

[assembly: CaptureConsole]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
[assembly: Parallelization(Mode = ParallelMode.None)]
[assembly: TestCollectionOrderer(typeof(CustomTestCollectionOrderer))]
