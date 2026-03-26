using FileExplorer.UnitTests.Helpers;
using Shouldly;

namespace FileExplorer.UnitTests;

public class BrowseAndSearchTests(TempDirectoryFixture fixture) : IClassFixture<TempDirectoryFixture>
{
    private readonly TempDirectoryFixture _fixture = fixture;

    #region Browse

    [Fact]
    public void Browse_EmptyDirectory_ReturnsEmptyEntries()
    {
        var svc     = _fixture.CreateService();
        var dir     = $"empty-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(dir);

        var result = svc.Browse(dir);

        result.Entries.ShouldBeEmpty();
        result.FileCount.ShouldBe(0);
        result.FolderCount.ShouldBe(0);
        result.TotalSize.ShouldBe(0L);
    }

    [Fact]
    public void Browse_DirectoriesAppearBeforeFiles()
    {
        // Regardless of creation order or alphabetical position, directories
        // must always be listed before files — universal file browser convention.
        var svc = _fixture.CreateService();
        var dir = $"ordering-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/zebra.txt");         // file — Z comes after A
        _fixture.CreateDirectory($"{dir}/alpha-folder"); // folder — A comes before Z

        var result = svc.Browse(dir);

        result.Entries.ShouldNotBeEmpty();
        result.Entries[0].IsDirectory.ShouldBeTrue("first entry should be the directory");
        result.Entries[1].IsDirectory.ShouldBeFalse("second entry should be the file");
    }

    [Fact]
    public void Browse_AlphabeticallySortsWithinEachGroup()
    {
        var svc = _fixture.CreateService();
        var dir = $"sort-{Guid.NewGuid():N}";

        // Create in reverse order to confirm sorting is applied, not just enumeration order
        _fixture.CreateFile($"{dir}/charlie.txt");
        _fixture.CreateFile($"{dir}/alpha.txt");
        _fixture.CreateFile($"{dir}/bravo.txt");

        var result = svc.Browse(dir);
        var names  = result.Entries.Select(e => e.Name).ToList();

        names
            .ToArray()
            .ShouldBe(
            ["alpha.txt", "bravo.txt", "charlie.txt"],
            customMessage: "files should be sorted alphabetically regardless of creation order");
    }

    [Fact]
    public void Browse_CountsFilesAndFoldersSeparately()
    {
        var svc = _fixture.CreateService();
        var dir = $"counts-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/file1.txt");
        _fixture.CreateFile($"{dir}/file2.txt");
        _fixture.CreateDirectory($"{dir}/sub1");
        _fixture.CreateDirectory($"{dir}/sub2");
        _fixture.CreateDirectory($"{dir}/sub3");

        var result = svc.Browse(dir);

        result.FileCount.ShouldBe(2, "should count exactly 2 files");
        result.FolderCount.ShouldBe(3, "should count exactly 3 folders");
    }

    [Fact]
    public void Browse_TotalSizeSumsFileSizesOnly()
    {
        var svc = _fixture.CreateService();
        var dir = $"sizes-{Guid.NewGuid():N}";

        // ASCII text — each character is exactly one byte
        _fixture.CreateFile($"{dir}/ten.txt",    "1234567890");           // 10 bytes
        _fixture.CreateFile($"{dir}/twenty.txt", "12345678901234567890"); // 20 bytes
        _fixture.CreateDirectory($"{dir}/sub");  // directories contribute 0

        var result = svc.Browse(dir);

        result.TotalSize.ShouldBe(30L, "total size should sum file bytes only, not directories");
    }

    [Fact]
    public void Browse_FileExtension_IsLowercased()
    {
        // Extension must always be lowercase so the JS icon-lookup map works
        // without case handling for both "PDF" and "pdf".
        var svc = _fixture.CreateService();
        var dir = $"ext-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/report.PDF");

        var result = svc.Browse(dir);

        var entry = result.Entries.ShouldHaveSingleItem();
        entry.Extension.ShouldBe("pdf", "extension should always be lowercase");
    }

    [Fact]
    public void Browse_DirectoryEntry_HasCorrectChildCount()
    {
        var svc = _fixture.CreateService();
        var dir = $"childcount-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/sub/a.txt");
        _fixture.CreateFile($"{dir}/sub/b.txt");
        _fixture.CreateFile($"{dir}/sub/c.txt");

        var result  = svc.Browse(dir);
        var subEntry = result.Entries.ShouldHaveSingleItem();

        subEntry.IsDirectory.ShouldBeTrue();
        subEntry.ChildCount.ShouldBe(3,
            "child count should reflect the number of items directly inside the folder");
    }

    [Fact]
    public void Browse_NonExistentDirectory_ThrowsDirectoryNotFoundException()
    {
        var svc = _fixture.CreateService();

        Should.Throw<DirectoryNotFoundException>(() =>
            svc.Browse("this-path-does-not-exist-anywhere"));
    }

    [Fact]
    public void Browse_RequestedPath_IsReturnedNormalised()
    {
        // The requestedPath in the result should match the normalised form
        // so the breadcrumb renders the correct path without the client
        // having to clean up slashes itself.
        var svc = _fixture.CreateService();
        var dir = $"norm-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(dir);

        var result = svc.Browse(dir);

        result.RequestedPath.ShouldBe(dir,
            "RequestedPath should equal the normalised relative path passed in");
    }

    #endregion

    #region Search

    [Fact]
    public void Search_FindsMatchingFileByName()
    {
        var svc = _fixture.CreateService();
        var dir = $"search-basic-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/quarterly-report.pdf");
        _fixture.CreateFile($"{dir}/readme.txt");
        _fixture.CreateFile($"{dir}/notes.md");

        var result = svc.Search(dir, "quarterly");

        result.Results.ShouldHaveSingleItem()
              .Name.ShouldBe("quarterly-report.pdf");
    }

    [Fact]
    public void Search_IsCaseInsensitive()
    {
        var svc = _fixture.CreateService();
        var dir = $"search-case-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/README.txt");

        var result = svc.Search(dir, "readme");

        result.Results.ShouldHaveSingleItem(
            "lowercase query should match uppercase filename");
    }

    [Fact]
    public void Search_IsRecursive_FindsFilesInSubdirectories()
    {
        var svc = _fixture.CreateService();
        var dir = $"search-deep-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/top-level.txt");
        _fixture.CreateFile($"{dir}/sub/nested-target.txt");
        _fixture.CreateFile($"{dir}/sub/deep/deeply-nested-target.txt");

        var result = svc.Search(dir, "target");

        result.Results.Count.ShouldBe(2,
            "search must be recursive and find files at all nesting levels");
    }

    [Fact]
    public void Search_MatchesDirectoriesByName()
    {
        // Directories are first-class search results — not just files.
        var svc = _fixture.CreateService();
        var dir = $"search-dirs-{Guid.NewGuid():N}";
        _fixture.CreateDirectory($"{dir}/important-docs");
        _fixture.CreateFile($"{dir}/unrelated.txt");

        var result = svc.Search(dir, "important");

        var match = result.Results.ShouldHaveSingleItem();
        match.IsDirectory.ShouldBeTrue("directory names should be searchable");
        match.Name.ShouldBe("important-docs");
    }

    [Fact]
    public void Search_NoMatches_ReturnsEmptyResults()
    {
        var svc = _fixture.CreateService();
        var dir = $"search-empty-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/alpha.txt");
        _fixture.CreateFile($"{dir}/beta.txt");

        var result = svc.Search(dir, "zzz-no-match-anywhere");

        result.Results.ShouldBeEmpty();
        result.TotalFound.ShouldBe(0);
        result.IsTruncated.ShouldBeFalse();
    }

    [Fact]
    public void Search_NonExistentRoot_ThrowsDirectoryNotFoundException()
    {
        var svc = _fixture.CreateService();

        Should.Throw<DirectoryNotFoundException>(() =>
            svc.Search("does-not-exist", "query"));
    }

    [Fact]
    public void Search_ResultsContainCorrectRelativePaths()
    {
        // RelativePath on search results must be usable as input to Browse or Download
        // without further transformation on the client side.
        var svc = _fixture.CreateService();
        var dir = $"search-paths-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/sub/target.txt");

        var result = svc.Search(dir, "target");

        var match = result.Results.ShouldHaveSingleItem();
        match.RelativePath.ShouldBe($"{dir}/sub/target.txt");
        match.RelativePath.ShouldNotContain("\\");
    }

    [Fact]
    public void Search_ReturnsQueryAndSearchRootInResult()
    {
        // The frontend uses query and searchRoot to render the search context
        // in the breadcrumb — verify these are passed through faithfully.
        var svc = _fixture.CreateService();
        var dir = $"search-meta-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(dir);

        var result = svc.Search(dir, "myquery");

        result.Query.ShouldBe("myquery");
        result.SearchRoot.ShouldBe(dir);
    }

    #endregion
}
