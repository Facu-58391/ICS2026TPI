namespace Dsw2025Tpi.IntegrationTests;

[Collection("IntegrationTests")]
public class UnitTest1
{
    private readonly CustomWebApplicationFactory _factory;

    public UnitTest1(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void Test1()
    {
        using var client = _factory.CreateClient();
        Assert.True(true);
    }
}