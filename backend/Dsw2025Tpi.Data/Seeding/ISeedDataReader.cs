namespace Dsw2025Tpi.Data.Seeding;

public interface ISeedDataReader
{
    IReadOnlyList<T> ReadList<T>(string fileName);
}
