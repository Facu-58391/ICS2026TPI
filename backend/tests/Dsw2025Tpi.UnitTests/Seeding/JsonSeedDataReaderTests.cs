using Dsw2025Tpi.Data.Seeding;
using Dsw2025Tpi.Domain.Entities;

namespace Dsw2025Tpi.UnitTests.Seeding;

public sealed class JsonSeedDataReaderTests
{
    [Fact]
    public void ReadList_DeserializesEntityFieldsCaseInsensitively()
    {
        using var source = new SeedSource();
        source.Write("customers.json", """
            [
              {
                "id": "8ee65b9a-6746-4401-a885-09a9f7c67ed4",
                "name": "Jose Sainz",
                "email": "jose.sainz@example.com",
                "phonenumber": "+54 9 11 1234 5678"
              }
            ]
            """);
        var reader = new JsonSeedDataReader(source.DirectoryPath);

        var customer = Assert.Single(reader.ReadList<Customer>("customers.json"));

        Assert.Equal("Jose Sainz", customer.Name);
        Assert.Equal("jose.sainz@example.com", customer.Email);
        Assert.Equal("+54 9 11 1234 5678", customer.PhoneNumber);
        Assert.Equal(Guid.Parse("8ee65b9a-6746-4401-a885-09a9f7c67ed4"), customer.Id);
    }

    [Fact]
    public void ReadList_MissingFileThrowsDescriptiveError()
    {
        using var source = new SeedSource();
        var reader = new JsonSeedDataReader(source.DirectoryPath);

        var exception = Assert.Throws<InvalidOperationException>(
            () => reader.ReadList<Customer>("missing.json"));

        Assert.Contains("missing.json", exception.Message);
        Assert.Contains("not found", exception.Message);
    }

    [Fact]
    public void ReadList_InvalidJsonThrowsDescriptiveError()
    {
        using var source = new SeedSource();
        source.Write("customers.json", "[ invalid json ]");
        var reader = new JsonSeedDataReader(source.DirectoryPath);

        var exception = Assert.Throws<InvalidDataException>(
            () => reader.ReadList<Customer>("customers.json"));

        Assert.Contains("customers.json", exception.Message);
        Assert.Contains("invalid JSON", exception.Message);
    }

    [Fact]
    public void ReadList_UsesConfiguredDirectory()
    {
        using var source = new SeedSource();
        source.Write("products.json", "[]");
        var reader = new JsonSeedDataReader(source.DirectoryPath);

        Assert.Empty(reader.ReadList<Product>("products.json"));
    }

    private sealed class SeedSource : IDisposable
    {
        public string DirectoryPath { get; } = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        public SeedSource()
        {
            Directory.CreateDirectory(DirectoryPath);
        }

        public void Write(string fileName, string content)
        {
            File.WriteAllText(Path.Combine(DirectoryPath, fileName), content);
        }

        public void Dispose()
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
