---
uid: docs.exporters
name: Exporters
---

# Exporters

An *exporter* allows you to export results of your benchmark in different formats.
By default, files with results will be located in 
`.\BenchmarkDotNet.Artifacts\results` directory, but this can be changed via the `ArtifactsPath` property in the `IConfig`. 
Default exporters are: csv, html and markdown.

The exported files are named after the title of the summary they belong to, which by default is the full name of
the benchmarked type (or `BenchmarkRun-joined` when the results of many types are joined into a single summary).
You can override it via the `Title` property in the `IConfig` (`--title` on the command line); when the run reports
more than one summary, the name of the benchmarked type is appended to the title, so that the results of one type
don't overwrite the results of another:

```cs
ManualConfig.Create(DefaultConfig.Instance).WithTitle("MyBenchmarks"); // MyBenchmarks-report-github.md
```

---

[!include[IntroExport](../samples/IntroExport.md)]

[!include[IntroExportJson](../samples/IntroExportJson.md)]

[!include[IntroExportXml](../samples/IntroExportXml.md)]


## Plots

[You can install R](https://www.r-project.org/) to automatically get nice plots of your benchmark results.
First, make sure `Rscript.exe` or `Rscript` is in your path,
  or define an R_HOME environment variable pointing to the R installation directory.  
_eg: If `Rscript` is located in `/path/to/R/R-1.2.3/bin/Rscript`, then `R_HOME` must point to `/path/to/R/R-1.2.3/`, it **should not** point to `/path/to/R/R-1.2.3/bin`_  
Use `RPlotExporter.Default` and `CsvMeasurementsExporter.Default` in your config,
  and the `BuildPlots.R` script in your bin directory will take care of the rest.

Examples:

```
<BenchmarkName>-barplot.png
<BenchmarkName>-boxplot.png
<BenchmarkName>-<MethodName>-density.png
<BenchmarkName>-<MethodName>-facetTimeline.png
<BenchmarkName>-<MethodName>-facetTimelineSmooth.png
<BenchmarkName>-<MethodName>-<JobName>-timelineSmooth.png
<BenchmarkName>-<MethodName>-<JobName>-timelineSmooth.png
```

A config example in C#:

```cs
public class Config : ManualConfig
{
    public Config()
    {
        AddExporter(CsvMeasurementsExporter.Default);
        AddExporter(RPlotExporter.Default);
    }
}
```

A config example in F#:

```fs
module MyBenchmark

open BenchmarkDotNet.Attributes
open BenchmarkDotNet.Configs
open BenchmarkDotNet.Exporters
open BenchmarkDotNet.Exporters.Csv
open MyProjectUnderTest

type MyConfig() as this =
    inherit ManualConfig()
    do
        this.AddExporter(CsvMeasurementsExporter.Default) |> ignore
        this.AddExporter(RPlotExporter.Default) |> ignore

[<
  MemoryDiagnoser; 
  Config(typeof<MyConfig>);
  RPlotExporter
>]
type MyPerformanceTests() =

    let someTestData = getTestDataAsList ()

    [<Benchmark>]
    member __.SomeTestCase() = 
        someTestData |> myFunctionUnderTest
```

To plot with your own R script, derive from `RPlotExporter` and override `GetScriptAsync`.
The script it returns is written as `BuildPlots.R` and gets the full path of the measurements CSV file as its only argument:

```cs
public class MyRPlotExporter : RPlotExporter
{
    protected override ValueTask<string> GetScriptAsync(Summary summary, CancellationToken cancellationToken)
        => new(File.ReadAllText("MyPlots.R"));
}
```

## CSV

The CSV file format is often used to graph the output or to analyze the results programmatically. The CSV exporter may be configured to produce sanitized output, where cell values are numerals and their units are predefined.

The CSV exporter and other compatible exporters may consume an instance of `ISummaryStyle` that defines how the output should look like:

| Property            | Remarks                                            | Default |
| ------------------- | -------------------------------------------------- | ------- |
| PrintUnitsInHeader  | If true, units will be displayed in the header row | false   |
| PrintUnitsInContent | If true, units will be appended to the value       | true    |
| TimeUnit            | If null, unit will be automatically selected       | null    |
| SizeUnit            | If null, unit will be automatically selected       | null    |

Example of CSV exporter configured to always use microseconds, kilobytes, and to render units only in column headers:

```cs
var exporter = new CsvExporter(
    CsvSeparator.CurrentCulture,
    new SummaryStyle(
        cultureInfo: System.Globalization.CultureInfo.CurrentCulture,
        printUnitsInHeader: true,
        printUnitsInContent: false,
        timeUnit: Perfolizer.Horology.TimeUnit.Microsecond,
        sizeUnit: SizeUnit.KB
    ));

var config = ManualConfig.CreateMinimumViable().AddExporter(exporter);
```

Excerpt from the resulting CSV file:

```
Method,...,Mean [us],Error [us],StdDev [us],Min [us],Max [us],Allocated [KB]
Benchmark,...,"37,647.6","32,717.9","21,640.9","11,209.2","59,492.6",1.58
```
