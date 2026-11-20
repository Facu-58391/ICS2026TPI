namespace ECommerce.IntegrationTests;

[Collection("IntegrationTests")]
public class UnitTest1
{
    public UnitTest1(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private readonly CustomWebApplicationFactory _factory;

    [Fact]
    public void Test1()
    {
        using var client = _factory.CreateClient();
        Assert.True(true);
    }
}