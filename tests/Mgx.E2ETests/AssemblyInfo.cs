using Mgx.E2ETests.Infrastructure;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(WireMockGraphFixture))]

// Every Mgx cmdlet reaches process-wide static state, so these tests cannot run in parallel.
[assembly: Parallelization(Mode = ParallelMode.None)]
