using Xunit.Sdk;
using Xunit.v3;

[assembly: CaptureConsole]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
[assembly: Parallelization(Mode = ParallelMode.None)]
