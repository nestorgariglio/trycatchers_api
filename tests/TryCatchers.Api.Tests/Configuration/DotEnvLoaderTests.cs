using TryCatchers.Infrastructure.Configuration;

namespace TryCatchers.Api.Tests.Configuration;

public class DotEnvLoaderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly List<string> _setEnvVars = [];

    public DotEnvLoaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"trycatchers-env-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void LoadIfExists_ParsesValuesWithEqualsAndQuotes_IgnoresCommentsAndBlankLines()
    {
        var key1 = $"TC_TEST_URI_{Guid.NewGuid():N}";
        var key2 = $"TC_TEST_QUOTED_{Guid.NewGuid():N}";
        _setEnvVars.AddRange([key1, key2]);

        var envPath = Path.Combine(_tempDir, ".env");
        File.WriteAllText(envPath, $"""
            # Comment line
            
            {key1}=mongodb+srv://user:pass@cluster.mongodb.net/?retryWrites=true&w=majority
            {key2}="http://localhost:3000"
            """);

        DotEnvLoader.LoadFile(envPath);

        Assert.Equal("mongodb+srv://user:pass@cluster.mongodb.net/?retryWrites=true&w=majority", Environment.GetEnvironmentVariable(key1));
        Assert.Equal("http://localhost:3000", Environment.GetEnvironmentVariable(key2));
    }

    [Fact]
    public void LoadIfExists_DoesNotOverwriteExistingEnvironmentVariable()
    {
        var key = $"TC_TEST_EXISTING_{Guid.NewGuid():N}";
        _setEnvVars.Add(key);
        Environment.SetEnvironmentVariable(key, "existing-value");

        var envPath = Path.Combine(_tempDir, ".env");
        File.WriteAllText(envPath, $"{key}=from-dotenv-file");

        DotEnvLoader.LoadFile(envPath);

        Assert.Equal("existing-value", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void LoadIfExists_DoesNotOverwriteExistingEnvironmentVariable_EvenWhenEmpty()
    {
        var key = $"TC_TEST_EXISTING_{Guid.NewGuid():N}";
        _setEnvVars.Add(key);
        Environment.SetEnvironmentVariable(key, string.Empty);

        var envPath = Path.Combine(_tempDir, ".env");
        File.WriteAllText(envPath, $"{key}=from-dotenv-file");

        DotEnvLoader.LoadFile(envPath);

        Assert.Equal(string.Empty, Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void LoadIfExists_DoesNotThrowWhenFileDoesNotExist()
    {
        var missingPath = Path.Combine(_tempDir, "missing.env");
        var exception = Record.Exception(() => DotEnvLoader.LoadFile(missingPath));
        Assert.Null(exception);
    }

    public void Dispose()
    {
        foreach (var key in _setEnvVars)
        {
            Environment.SetEnvironmentVariable(key, null);
        }

        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
