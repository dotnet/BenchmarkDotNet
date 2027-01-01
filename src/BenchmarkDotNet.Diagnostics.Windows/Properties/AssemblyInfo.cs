using System.Runtime.CompilerServices;
using BenchmarkDotNet.Properties;

[assembly: CLSCompliant(true)]

[assembly: InternalsVisibleTo("BenchmarkDotNet.IntegrationTests,PublicKey=" + BenchmarkDotNetInfo.PublicKey)]
