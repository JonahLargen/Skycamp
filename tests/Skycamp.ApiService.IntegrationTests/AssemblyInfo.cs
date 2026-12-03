using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(ApiFixture))]

// All tests share one database, which is reset before each test.
[assembly: Parallelization(Mode = ParallelMode.None)]
