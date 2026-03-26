using FileExplorer.Controllers;
using FileExplorer.Models;
using FileExplorer.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace FileExplorer.UnitTests;

public class FileSystemControllerTests
{
    private static (FileSystemController controller, Mock<IFileSystemService> mockService) BuildController()
    {
        var fileSystemServiceMock = new Mock<IFileSystemService>(MockBehavior.Strict);
        var logger = NullLogger<FileSystemController>.Instance;
        
        FileSystemController controller = new(fileSystemServiceMock.Object, logger);

        return (controller, fileSystemServiceMock);
    }

    private static BrowseResult EmptyBrowseResult(string path = "")
    {
        return new(
            RequestedPath: path,
            Entries: Array.Empty<FileSystemEntry>(),
            FileCount: 0,
            FolderCount: 0,
            TotalSize: 0
            );
    }

    #region Browse

    [Fact]
    public void Browse_ServiceReturnsResult_Returns200WithBody()
    {
        var (controller, fileSystemService) = BuildController();
        var expected = EmptyBrowseResult("documents");

        fileSystemService.Setup(s => s.Browse("documents")).Returns(expected);

        var result = controller.Browse("documents");

        var ok = result.Result.ShouldBeOfType<OkObjectResult>();
        ok.StatusCode.ShouldBe(200);
        ok.Value.ShouldBe(expected);

        fileSystemService.Verify(s => s.Browse("documents"), Times.Once);
    }

    [Fact]
    public void Browse_NullPath_PassesThroughToService()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Browse(null)).Returns(EmptyBrowseResult());

        controller.Browse(null);

        fileSystemService.Verify(s => s.Browse(null), Times.Once,
            "controller must pass null path through to service without modification");
    }


    [Fact]
    public void Browse_DirectoryNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Browse("missing"))
           .Throws(new DirectoryNotFoundException("Directory not found: missing"));

        var result = controller.Browse("missing");

        var notFound = result.Result.ShouldBeOfType<NotFoundObjectResult>();
        notFound.StatusCode.ShouldBe(404);

        var error = notFound.Value.ShouldBeOfType<ErrorResponse>();
        error.Error.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void Browse_UnauthorizedAccess_Returns403()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Browse(It.IsAny<string?>()))
           .Throws(new UnauthorizedAccessException("Access outside home directory"));

        var result = controller.Browse("../escape");

        var forbidden = result.Result.ShouldBeOfType<ObjectResult>();
        forbidden.StatusCode.ShouldBe(403);
    }

    [Fact]
    public void Browse_UnexpectedException_Returns500()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Browse(It.IsAny<string?>()))
           .Throws(new Exception("Unexpected disk error"));

        var result = controller.Browse("docs");

        var serverError = result.Result.ShouldBeOfType<ObjectResult>();
        serverError.StatusCode.ShouldBe(500);
    }

    #endregion

    #region Search

    [Fact]
    public void Search_EmptyQuery_Returns400WithoutCallingService()
    {
        var (controller, fileSystemService) = BuildController();
        // MockBehavior.Strict means any unexpected call will throw —
        // so if the controller calls the service with a blank query, this test fails.

        var result = controller.Search(null, "");

        result.Result.ShouldBeOfType<BadRequestObjectResult>()
              .StatusCode.ShouldBe(400);

        // Strict mock verifies Search was never called with an empty query
        fileSystemService.VerifyNoOtherCalls();
    }

    [Fact]
    public void Search_WhitespaceQuery_Returns400WithoutCallingService()
    {
        var (controller, fileSystemService) = BuildController();

        var result = controller.Search(null, "   ");

        result.Result.ShouldBeOfType<BadRequestObjectResult>();
        fileSystemService.VerifyNoOtherCalls();
    }

    [Fact]
    public void Search_ValidQuery_Returns200WithSearchResult()
    {
        var (controller, fileSystemService) = BuildController();
        var expected = new SearchResult(
            Query: "quarterly",
            SearchRoot: "documents",
            Results: Array.Empty<FileSystemEntry>(),
            TotalFound: 0,
            IsTruncated: false);

        fileSystemService.Setup(s => s.Search("documents", "quarterly")).Returns(expected);

        var result = controller.Search("documents", "quarterly");

        var ok = result.Result.ShouldBeOfType<OkObjectResult>();
        ok.StatusCode.ShouldBe(200);
        ok.Value.ShouldBe(expected);
    }

    [Fact]
    public void Search_DirectoryNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Search(It.IsAny<string?>(), It.IsAny<string>()))
           .Throws(new DirectoryNotFoundException("Search root not found"));

        var result = controller.Search("missing", "query");

        result.Result.ShouldBeOfType<NotFoundObjectResult>()
              .StatusCode.ShouldBe(404);
    }

    #endregion

    #region Delete

    [Fact]
    public void Delete_ServiceSucceeds_Returns200()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Delete("docs/file.txt"));

        var result = controller.Delete("docs/file.txt");

        result.ShouldBeOfType<OkObjectResult>().StatusCode.ShouldBe(200);
        fileSystemService.Verify(s => s.Delete("docs/file.txt"), Times.Once);
    }

    [Fact]
    public void Delete_FileNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Delete(It.IsAny<string>()))
           .Throws(new FileNotFoundException("Path not found"));

        var result = controller.Delete("ghost.txt");

        result.ShouldBeOfType<NotFoundObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Delete_Unauthorized_Returns403()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Delete(It.IsAny<string>()))
           .Throws(new UnauthorizedAccessException("Forbidden"));

        var result = controller.Delete("../escape.txt");

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
    }

    #endregion

    #region Move

    [Fact]
    public void Move_ServiceSucceeds_Returns200()
    {
        var (controller, fileSystemService) = BuildController();
        var request = new MoveRequest("docs/old.txt", "docs/new.txt");
        fileSystemService.Setup(s => s.Move("docs/old.txt", "docs/new.txt"));

        var result = controller.Move(request);

        result.ShouldBeOfType<OkObjectResult>().StatusCode.ShouldBe(200);
    }

    [Fact]
    public void Move_SourceNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Move(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new FileNotFoundException("Source not found"));

        var result = controller.Move(new MoveRequest("ghost.txt", "dest.txt"));

        result.ShouldBeOfType<NotFoundObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Move_DestinationExists_Returns409Conflict()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Move(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new IOException("Destination already exists"));

        var result = controller.Move(new MoveRequest("src.txt", "existing.txt"));

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(409);
    }

    #endregion

    #region Copy

    [Fact]
    public void Copy_ServiceSucceeds_Returns200()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Copy("src.txt", "dest.txt"));

        var result = controller.Copy(new MoveRequest("src.txt", "dest.txt"));

        result.ShouldBeOfType<OkObjectResult>().StatusCode.ShouldBe(200);
    }

    [Fact]
    public void Copy_SourceNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Copy(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new FileNotFoundException("Source not found"));

        var result = controller.Copy(new MoveRequest("ghost.txt", "dest.txt"));

        result.ShouldBeOfType<NotFoundObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Copy_DestinationExists_Returns409Conflict()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Copy(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new IOException("Destination already exists"));

        var result = controller.Copy(new MoveRequest("src.txt", "existing.txt"));

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(409);
    }

    #endregion

    #region Make Directory

    [Fact]
    public void MakeDirectory_ServiceSucceeds_Returns200WithEntry()
    {
        var (controller, fileSystemService) = BuildController();
        var entry = new FileSystemEntry("new-folder", "docs/new-folder",
                              true, 0, DateTime.UtcNow, "", 0);
        fileSystemService.Setup(s => s.MakeDirectory("docs", "new-folder")).Returns(entry);

        var result = controller.MakeDirectory(new MkdirRequest("docs", "new-folder"));

        var ok = result.Result.ShouldBeOfType<OkObjectResult>();
        ok.StatusCode.ShouldBe(200);
        ok.Value.ShouldBe(entry);
    }

    [Fact]
    public void MakeDirectory_InvalidName_Returns400()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.MakeDirectory(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new ArgumentException("Folder name cannot be empty"));

        var result = controller.MakeDirectory(new MkdirRequest("docs", ""));

        result.Result.ShouldBeOfType<BadRequestObjectResult>().StatusCode.ShouldBe(400);
    }

    [Fact]
    public void MakeDirectory_AlreadyExists_Returns409Conflict()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.MakeDirectory(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new IOException("Directory already exists"));

        var result = controller.MakeDirectory(new MkdirRequest("docs", "existing"));

        result.Result.ShouldBeOfType<ConflictObjectResult>().StatusCode.ShouldBe(409);
    }

    [Fact]
    public void MakeDirectory_ParentNotFound_Returns404()
    {
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.MakeDirectory(It.IsAny<string>(), It.IsAny<string>()))
           .Throws(new DirectoryNotFoundException("Parent directory not found"));

        var result = controller.MakeDirectory(new MkdirRequest("missing-parent", "folder"));

        result.Result.ShouldBeOfType<NotFoundObjectResult>().StatusCode.ShouldBe(404);
    }

    #endregion

    #region Basic Behavior

    [Fact]
    public void Browse_CalledOnce_ServiceIsInvokedExactlyOnce()
    {
        // Verifying call count catches subtle bugs where a refactor accidentally
        // causes the controller to call the service multiple times per request.
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Browse(It.IsAny<string?>())).Returns(EmptyBrowseResult());

        controller.Browse("docs");

        fileSystemService.Verify(s => s.Browse(It.IsAny<string?>()), Times.Once,
            "controller should invoke Browse exactly once per request");
    }

    [Fact]
    public void Delete_OnSuccess_NeverCallsBrowse()
    {
        // Verifying that success paths don't trigger additional service calls
        // — the controller should not re-browse after a delete.
        var (controller, fileSystemService) = BuildController();
        fileSystemService.Setup(s => s.Delete(It.IsAny<string>()));

        controller.Delete("docs/file.txt");

        fileSystemService.Verify(s => s.Browse(It.IsAny<string?>()), Times.Never,
            "successful delete should not trigger an implicit browse");
    }

    #endregion
}