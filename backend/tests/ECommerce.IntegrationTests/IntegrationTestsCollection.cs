namespace ECommerce.IntegrationTests;

[CollectionDefinition("IntegrationTests", DisableParallelization = true)]
public sealed class IntegrationTestsCollection : ICollectionFixture<CustomWebApplicationFactory>
{
}
