using FileExplorer.UnitTests.Helpers;
using Shouldly;

namespace FileExplorer.UnitTests;

public class FileOperationTests(TempDirectoryFixture fixture) : IClassFixture<TempDirectoryFixture>
{
    private readonly TempDirectoryFixture _fixture = fixture;

    #region Make Directory

    [Fact]
    public void MakeDirectory_ValidName_CreatesDirectoryAndReturnsEntry()
    {
        var svc    = _fixture.CreateService();
        var parent = $"mkdir-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(parent);

        var entry = svc.MakeDirectory(parent, "new-folder");

        // Verify the returned entry
        entry.IsDirectory.ShouldBeTrue();
        entry.Name.ShouldBe("new-folder");
        entry.ChildCount.ShouldBe(0, "newly created folder should have no children");

        // Verify the directory actually exists on disk
        var expectedPath = Path.Combine(_fixture.RootPath, parent, "new-folder");
        Directory.Exists(expectedPath).ShouldBeTrue(
            "directory must physically exist after MakeDirectory");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void MakeDirectory_EmptyOrWhitespaceName_ThrowsArgumentException(string name)
    {
        var svc    = _fixture.CreateService();
        var parent = $"mkdir-empty-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(parent);

        Should.Throw<ArgumentException>(() => svc.MakeDirectory(parent, name))
              .Message.ShouldNotBeNullOrEmpty("exception should explain why the name was rejected");
    }

    [Fact]
    public void MakeDirectory_DuplicateName_ThrowsIOException()
    {
        var svc    = _fixture.CreateService();
        var parent = $"mkdir-dup-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(parent);
        _fixture.CreateDirectory($"{parent}/already-exists");

        Should.Throw<IOException>(() => svc.MakeDirectory(parent, "already-exists"),
            "creating a duplicate folder name should throw, not silently succeed");
    }


    [Fact]
    public void MakeDirectory_PathSeparatorInName_CannotEscapeParent()
    {
        // "sub/evil" as a name might be stripped to "evil" or rejected.
        // What it must never do is create something outside the parent.
        var svc    = _fixture.CreateService();
        var parent = $"mkdir-sep-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(parent);

        try { svc.MakeDirectory(parent, "sub/evil"); }
        catch (ArgumentException) { /* acceptable — name rejected as invalid */ }
        catch (IOException)       { /* acceptable — treated as existing name  */ }

        // The key assertion: no directory was created at an unexpected location
        var unexpectedPath = Path.Combine(_fixture.RootPath, parent, "sub", "evil");
        Directory.Exists(unexpectedPath).ShouldBeFalse(
            "a separator in the folder name must not create nested directories outside the parent");
    }

    #endregion

    #region Delete

    [Fact]
    public void Delete_ExistingFile_RemovesFileFromDisk()
    {
        var svc     = _fixture.CreateService();
        var dir     = $"del-file-{Guid.NewGuid():N}";
        var relPath = $"{dir}/to-delete.txt";
        _fixture.CreateFile(relPath);

        File.Exists(Path.Combine(_fixture.RootPath, relPath)).ShouldBeTrue(
            "file should exist before deletion");

        svc.Delete(relPath);

        File.Exists(Path.Combine(_fixture.RootPath, relPath)).ShouldBeFalse(
            "file should not exist after deletion");
    }

    [Fact]
    public void Delete_DirectoryWithContents_DeletesRecursively()
    {
        var svc = _fixture.CreateService();
        var dir = $"del-dir-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/nested/file.txt");
        _fixture.CreateFile($"{dir}/nested/deep/another.txt");

        svc.Delete(dir);

        Directory.Exists(Path.Combine(_fixture.RootPath, dir)).ShouldBeFalse(
            "deleting a directory should remove it and all its contents");
    }

    [Fact]
    public void Delete_NonExistentPath_ThrowsFileNotFoundException()
    {
        var svc = _fixture.CreateService();

        Should.Throw<FileNotFoundException>(() =>
            svc.Delete("this-does-not-exist/file.txt"));
    }

    #endregion

    #region Move

    [Fact]
    public void Move_File_SourceNoLongerExistsAndDestinationDoes()
    {
        var svc = _fixture.CreateService();
        var dir = $"move-file-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/source.txt", "content");

        svc.Move($"{dir}/source.txt", $"{dir}/destination.txt");

        File.Exists(Path.Combine(_fixture.RootPath, dir, "source.txt")).ShouldBeFalse(
            "source file should not exist after move");
        File.Exists(Path.Combine(_fixture.RootPath, dir, "destination.txt")).ShouldBeTrue(
            "destination file should exist after move");
    }

    [Fact]
    public void Move_File_PreservesFileContent()
    {
        var svc     = _fixture.CreateService();
        var dir     = $"move-content-{Guid.NewGuid():N}";
        var content = "this content must survive the move intact";
        _fixture.CreateFile($"{dir}/source.txt", content);

        svc.Move($"{dir}/source.txt", $"{dir}/moved.txt");

        var actual = File.ReadAllText(Path.Combine(_fixture.RootPath, dir, "moved.txt"));
        actual.ShouldBe(content, "file content must be identical after move");
    }

    [Fact]
    public void Move_Directory_MovesEntireTreeToNewLocation()
    {
        var svc = _fixture.CreateService();
        var dir = $"move-dir-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/src/file.txt");
        _fixture.CreateDirectory($"{dir}/dest-parent");

        svc.Move($"{dir}/src", $"{dir}/dest-parent/moved");

        Directory.Exists(Path.Combine(_fixture.RootPath, dir, "src")).ShouldBeFalse(
            "source directory should not exist after move");
        File.Exists(Path.Combine(_fixture.RootPath, dir, "dest-parent", "moved", "file.txt"))
            .ShouldBeTrue("file inside moved directory should be accessible at new location");
    }

    [Fact]
    public void Move_NonExistentSource_ThrowsFileNotFoundException()
    {
        var svc = _fixture.CreateService();

        Should.Throw<FileNotFoundException>(() =>
            svc.Move("ghost-file.txt", "anywhere.txt"));
    }

    #endregion

    #region Copy

    [Fact]
    public void Copy_File_OriginalRemainsAndCopyExists()
    {
        var svc     = _fixture.CreateService();
        var dir     = $"copy-file-{Guid.NewGuid():N}";
        var content = "original content";
        _fixture.CreateFile($"{dir}/original.txt", content);

        svc.Copy($"{dir}/original.txt", $"{dir}/copy.txt");

        File.Exists(Path.Combine(_fixture.RootPath, dir, "original.txt")).ShouldBeTrue(
            "original file must still exist after copy");
        File.Exists(Path.Combine(_fixture.RootPath, dir, "copy.txt")).ShouldBeTrue(
            "copy must exist after copy operation");
    }

    [Fact]
    public void Copy_File_ContentIsIdentical()
    {
        var svc     = _fixture.CreateService();
        var dir     = $"copy-content-{Guid.NewGuid():N}";
        var content = "content that must be identical in both places";
        _fixture.CreateFile($"{dir}/original.txt", content);

        svc.Copy($"{dir}/original.txt", $"{dir}/copy.txt");

        var originalContent = File.ReadAllText(Path.Combine(_fixture.RootPath, dir, "original.txt"));
        var copyContent     = File.ReadAllText(Path.Combine(_fixture.RootPath, dir, "copy.txt"));
        copyContent.ShouldBe(originalContent, "copy content must be identical to original");
    }

    [Fact]
    public void Copy_Directory_ReplicatesEntireTree()
    {
        var svc = _fixture.CreateService();
        var dir = $"copy-dir-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/source/a/b.txt", "deep content");
        _fixture.CreateFile($"{dir}/source/c.txt",   "top content");

        svc.Copy($"{dir}/source", $"{dir}/dest");

        // Original untouched
        Directory.Exists(Path.Combine(_fixture.RootPath, dir, "source")).ShouldBeTrue();

        // Both nested paths exist in the copy
        File.Exists(Path.Combine(_fixture.RootPath, dir, "dest", "a", "b.txt")).ShouldBeTrue(
            "nested file should exist in copied directory tree");
        File.Exists(Path.Combine(_fixture.RootPath, dir, "dest", "c.txt")).ShouldBeTrue(
            "top-level file should exist in copied directory tree");
    }

    [Fact]
    public void Copy_NonExistentSource_ThrowsFileNotFoundException()
    {
        var svc = _fixture.CreateService();

        Should.Throw<FileNotFoundException>(() =>
            svc.Copy("ghost.txt", "anywhere.txt"));
    }

    #endregion

    #region Upload

    [Fact]
    public async Task UploadAsync_ValidFiles_WritesToDirectoryAndReturnsEntries()
    {
        var svc = _fixture.CreateService();
        var dir = $"upload-{Guid.NewGuid():N}";
        _fixture.CreateDirectory(dir);

        FakeFormFile[] formFiles = [
            new("report.pdf", "pdf content"),
            new("notes.txt", "text content")];

        var uploaded = await svc.UploadAsync(dir, formFiles);

        uploaded.Count.ShouldBe(2, "should return one entry per uploaded file");

        File.Exists(Path.Combine(_fixture.RootPath, dir, "report.pdf")).ShouldBeTrue(
            "uploaded file should exist on disk");
        File.Exists(Path.Combine(_fixture.RootPath, dir, "notes.txt")).ShouldBeTrue(
            "uploaded file should exist on disk");
    }

    [Fact]
    public async Task UploadAsync_OverwritesExistingFile()
    {
        var svc = _fixture.CreateService();
        var dir = $"upload-overwrite-{Guid.NewGuid():N}";
        _fixture.CreateFile($"{dir}/data.txt", "old content");

        FakeFormFile[] formFiles = [new("data.txt", "new content")];
        await svc.UploadAsync(dir, formFiles);

        var actual = File.ReadAllText(Path.Combine(_fixture.RootPath, dir, "data.txt"));
        actual.ShouldBe("new content", "upload should overwrite existing files");
    }

    [Fact]
    public async Task UploadAsync_NonExistentDirectory_ThrowsDirectoryNotFoundException()
    {
        var svc       = _fixture.CreateService();
        FakeFormFile[] formFiles = [new("file.txt", "content")];

        await Should.ThrowAsync<DirectoryNotFoundException>(() =>
            svc.UploadAsync("non-existent-directory", formFiles));
    }

    #endregion
}
