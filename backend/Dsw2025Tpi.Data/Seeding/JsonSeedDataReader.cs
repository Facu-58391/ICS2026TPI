using System.Text.Json;

namespace Dsw2025Tpi.Data.Seeding;

public sealed class JsonSeedDataReader : ISeedDataReader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string _sourceDirectory;

    public JsonSeedDataReader(string? sourceDirectory = null)
    {
        _sourceDirectory = sourceDirectory ?? Path.Combine(AppContext.BaseDirectory, "Sources");
    }

    public IReadOnlyList<T> ReadList<T>(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var path = Path.Combine(_sourceDirectory, fileName);

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<T>>(json, JsonOptions)
                ?? throw new InvalidDataException($"Seed file '{path}' contains a null JSON value.");
        }
        catch (FileNotFoundException exception)
        {
            throw new InvalidOperationException($"Seed file '{path}' was not found.", exception);
        }
        catch (DirectoryNotFoundException exception)
        {
            throw new InvalidOperationException($"Seed directory for '{path}' was not found.", exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new InvalidOperationException($"Seed file '{path}' could not be read due to insufficient permissions.", exception);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException($"Seed file '{path}' could not be read.", exception);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Seed file '{path}' contains invalid JSON.", exception);
        }
    }
}
