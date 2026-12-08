module Configs 

open BenchmarkDotNet.Configs
open BenchmarkDotNet.Diagnosers
open BenchmarkDotNet.Exporters
open BenchmarkDotNet.Validators

type BenchmarkConfig() as self =

    // Configure your benchmarks, see for more details: https://benchmarkdotnet.org/articles/configs/configs.html.
    inherit ManualConfig() 
    do
        self
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddExporter(MarkdownExporter.GitHub)
            .AddValidator(ExecutionValidator.FailOnError)
            |> ignore
