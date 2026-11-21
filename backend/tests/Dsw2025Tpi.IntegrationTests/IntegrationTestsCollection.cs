namespace Dsw2025Tpi.IntegrationTests;

[CollectionDefinition("IntegrationTests", DisableParallelization = true)]
public sealed class IntegrationTestsCollection : ICollectionFixture<CustomWebApplicationFactory>
{
}
