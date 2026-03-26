using FileExplorer.Models;
using FileExplorer.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FileExplorer.UnitTests.Helpers;

public sealed class TempDirectoryFixture : IDisposable
{
    public string RootPath { get; set; }

    public TempDirectoryFixture()
    {
        RootPath = Path.Combine(Path.GetTempPath(), $"file-explorer-tests-{Guid.NewGuid():N}");

        Directory.CreateDirectory(RootPath);
    }

    public FileSystemService CreateService()
    {
        var options = Options.Create(new FileExplorerOptions { HomeDirectory = RootPath });

        return new(options, NullLogger<FileSystemService>.Instance);
    }

    public string CreateFile(string relativePath, string content = "test content")
    {
        var absolute = Path.Combine(RootPath, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(absolute));

        File.WriteAllText(absolute, content);

        return absolute;
    }

    public string CreateDirectory(string relativePath)
    {
        var absolute = Path.Combine(RootPath, relativePath);

        Directory.CreateDirectory(absolute);

        return absolute;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(RootPath, recursive: true);
        }
        catch
        {
            // cleanup failure must not mask test failures
        }
    }
}
