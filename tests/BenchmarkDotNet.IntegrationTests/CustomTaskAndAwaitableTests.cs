using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace BenchmarkDotNet.IntegrationTests;

public class CustomTaskAndAwaitableTests(ITestOutputHelper output) : BenchmarkTestExecutor(output)
{
    public static TheoryData<IToolchain> GetToolchains() => new(
    [
        Job.Default.GetToolchain(),
        InProcessEmitToolchain.Default,
    ]);

    public class BenchmarkCustomAwaitableSimple
    {
        [GlobalSetup]
        public CustomAwaitable GlobalSetup() => new();

        [GlobalCleanup]
        public CustomAwaitable GlobalCleanup() => new();

        [IterationSetup]
        public CustomAwaitable IterationSetup() => new();

        [IterationCleanup]
        public CustomAwaitable IterationCleanup() => new();

        [Benchmark]
        public CustomAwaitable Benchmark() => new();
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnCustomAwaitableType(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkCustomAwaitableSimple>(config);
    }

    public class BenchmarkCustomAwaitableOverrideCaller
    {
        [GlobalSetup]
        public CustomAwaitable GlobalSetup()
        {
            // GlobalSetup runs before the engine starts the workload loop.
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return new();
        }

        [GlobalCleanup]
        public CustomAwaitable GlobalCleanup()
        {
            // GlobalCleanup runs after the engine has stopped the workload loop.
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return new();
        }

        [IterationSetup]
        public CustomAwaitable IterationSetup()
        {
            // The workload loop state machine is alive between iterations.
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            return new();
        }

        [IterationCleanup]
        public CustomAwaitable IterationCleanup()
        {
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            return new();
        }

        [Benchmark]
        [AsyncCallerType(typeof(CustomTask))]
        public CustomAwaitable Benchmark()
        {
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            return new();
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnCustomAwaitableTypeAndOverrideCaller(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkCustomAwaitableOverrideCaller>(config);
    }

    public class BenchmarkCustomTask
    {
        [GlobalSetup]
        public CustomTask GlobalSetup()
        {
            // GlobalSetup runs before the engine starts the workload loop.
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [GlobalCleanup]
        public CustomTask GlobalCleanup()
        {
            // GlobalCleanup runs after the engine has stopped the workload loop.
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [IterationSetup]
        public CustomTask IterationSetup()
        {
            // The workload loop state machine is alive between iterations.
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [IterationCleanup]
        public CustomTask IterationCleanup()
        {
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [Benchmark]
        public async CustomTask Benchmark()
        {
            Assert.Equal(2, AsyncCustomTaskMethodBuilder.InUseCounter);
            await default(ValueTask);
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnCustomTask(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkCustomTask>(config);
    }

    public class BenchmarkCustomTaskOverrideCaller
    {
        [GlobalSetup]
        public CustomTask GlobalSetup()
        {
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [GlobalCleanup]
        public CustomTask GlobalCleanup()
        {
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [IterationSetup]
        public CustomTask IterationSetup()
        {
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [IterationCleanup]
        public CustomTask IterationCleanup()
        {
            Assert.Equal(0, AsyncCustomTaskMethodBuilder.InUseCounter);
            return default;
        }

        [Benchmark]
        [AsyncCallerType(typeof(ValueTask))]
        public async CustomTask Benchmark()
        {
            Assert.Equal(1, AsyncCustomTaskMethodBuilder.InUseCounter);
            await default(ValueTask);
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnCustomTaskAndOverrideCaller(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkCustomTaskOverrideCaller>(config);
    }

    // [AsyncMethodBuilder] on methods is C# 10 feature, but it also requires the attribute be allowed on methods, which only works in .Net 5+.
    // It can technically be poly-filled to work, but it's not worth the extra complexity to make it work for the generated project.
#if NET5_0_OR_GREATER
    public class BenchmarkCustomBuilder
    {
        [GlobalSetup]
        public void GlobalSetup()
        {
            // GlobalSetup runs before the engine starts the workload loop.
            Assert.Equal(0, AsyncWrapperTaskMethodBuilder.InUseCounter);
        }

        [GlobalCleanup]
        public void GlobalCleanup()
        {
            // GlobalCleanup runs after the engine has stopped the workload loop.
            Assert.Equal(0, AsyncWrapperTaskMethodBuilder.InUseCounter);
        }

        [IterationSetup]
        public void IterationSetup()
        {
            // The workload loop state machine is alive between iterations.
            Assert.Equal(1, AsyncWrapperTaskMethodBuilder.InUseCounter);
        }

        [IterationCleanup]
        public void IterationCleanup()
        {
            Assert.Equal(1, AsyncWrapperTaskMethodBuilder.InUseCounter);
        }

        [Benchmark]
        [AsyncMethodBuilder(typeof(AsyncWrapperTaskMethodBuilder))]
        public async Task Benchmark()
        {
            Assert.Equal(2, AsyncWrapperTaskMethodBuilder.InUseCounter);
            await default(ValueTask);
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnCustomBuilder(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkCustomBuilder>(config);
    }
#endif

#if NET6_0_OR_GREATER
    public class BenchmarkOpenGenericBuilder
    {
        [Benchmark]
        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
        public async ValueTask<int> Benchmark()
        {
            await Task.Yield();
            return 1;
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnOpenGenericBuilder(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkOpenGenericBuilder>(config);
    }

    public class BenchmarkOpenGenericBuilderGenericClass<T>
    {
        [Benchmark]
        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
        public async ValueTask<T> Benchmark()
        {
            await Task.Yield();
            return default!;
        }
    }

    [Theory]
    [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
    public void ReturnOpenGenericBuilderFromGenericClass(IToolchain toolchain)
    {
        var config = CreateSimpleConfig(job: Job.Dry.WithToolchain(toolchain));
        CanExecute<BenchmarkOpenGenericBuilderGenericClass<int>>(config);
        CanExecute<BenchmarkOpenGenericBuilderGenericClass<string>>(config);
    }
#endif
}
