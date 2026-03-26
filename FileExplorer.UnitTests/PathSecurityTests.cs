using FileExplorer.UnitTests.Helpers;
using Shouldly;

namespace FileExplorer.UnitTests;

public class PathSecurityTests(TempDirectoryFixture fixture) : IClassFixture<TempDirectoryFixture>
{
    private readonly TempDirectoryFixture _fixture = fixture;

    #region Safe Path

    [Fact]
    public void ResolvePath_NullInput_ReturnsHomeDirectory()
    {
        var svc = _fixture.CreateService();

        var result = svc.ResolvePath(null);

        result.ShouldBe(_fixture.RootPath,
            "null path should resolve to the home directory root");
    }

    [Fact]
    public void ResolvePath_EmptyString_ReturnsHomeDirectory()
    {
        var svc = _fixture.CreateService();

        svc.ResolvePath("").ShouldBe(_fixture.RootPath);
    }

    [Fact]
    public void ResolvePath_Whitespace_ReturnsHomeDirectory()
    {
        var svc = _fixture.CreateService();

        svc.ResolvePath("   ").ShouldBe(_fixture.RootPath);
    }

    [Fact]
    public void ResolvePath_ValidRelativePath_ResolvesInsideHome()
    {
        var svc = _fixture.CreateService();
        _fixture.CreateDirectory("documents/reports");

        var result = svc.ResolvePath("documents/reports");

        result.ShouldBe(Path.Combine(_fixture.RootPath, "documents", "reports"));
    }

    [Theory]
    [InlineData("/docs")]
    [InlineData("//docs")]
    [InlineData("/docs/")]
    public void ResolvePath_LeadingSlashes_AreStrippedAndResolveSafely(string path)
    {
        var svc = _fixture.CreateService();
        _fixture.CreateDirectory("docs");

        var result = svc.ResolvePath(path);

        result.ShouldBe(Path.Combine(_fixture.RootPath, "docs"),
            $"Leading slashes in '{path}' should be stripped, not treated as absolute paths");
    }

    #endregion

    #region Path Traversal Attacks

    [Fact]
    public void ResolvePath_SingleDotDot_ThrowsUnauthorizedAccess()
    {
        var svc = _fixture.CreateService();

        var ex = Should.Throw<UnauthorizedAccessException>(() => svc.ResolvePath(".."));

        ex.Message.ShouldContain("home directory");
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("../../../windows/system32")]
    [InlineData("../../../../root")]
    public void ResolvePath_DeepTraversal_IsBlocked(string maliciousPath)
    {
        // Path.GetFullPath collapses ".." segments before the containment check,
        // so "../../etc/passwd" becomes "/etc/passwd" — clearly outside home.
        var svc = _fixture.CreateService();

        Should.Throw<UnauthorizedAccessException>(() => svc.ResolvePath(maliciousPath),
            $"Deep traversal '{maliciousPath}' must be blocked");
    }

    [Fact]
    public void ResolvePath_TraversalEmbeddedInValidPath_IsBlocked()
    {
        // "docs/../../etc" — starts with a valid-looking segment but escapes.
        // A naive StartsWith check without first calling Path.GetFullPath would
        // pass this because it sees "docs/" as a valid prefix.
        var svc = _fixture.CreateService();

        Should.Throw<UnauthorizedAccessException>(() =>
            svc.ResolvePath("docs/../../etc"));
    }

    [Fact]
    public void ResolvePath_BackslashTraversal_IsBlocked()
    {
        // Windows-style separators — GetFullPath normalises these on all platforms.
        var svc = _fixture.CreateService();

        Should.Throw<UnauthorizedAccessException>(() =>
            svc.ResolvePath(@"..\..\windows"));
    }

    [Fact]
    public void ResolvePath_PrefixCollisionAttack_IsBlocked()
    {
        // Without trailing-separator normalisation, "/tmp/home-abc" would be a
        // StartsWith match for "/tmp/home-abcEvil" — incorrectly passing the check.
        // Our implementation appends a separator first:
        //   "/tmp/home-abcEvil/" does NOT start with "/tmp/home-abc/"
        var svc        = _fixture.CreateService();
        var siblingName = Path.GetFileName(_fixture.RootPath) + "Evil";

        Should.Throw<UnauthorizedAccessException>(() =>
            svc.ResolvePath($"../{siblingName}"),
            "Prefix-collision traversal must be blocked by trailing separator normalisation");
    }

    #endregion

    #region To Relative Path

    [Fact]
    public void ToRelativePath_HomeDirectory_ReturnsEmptyString()
    {
        // JavaScript client expects "" not "." for the root.
        var svc = _fixture.CreateService();

        svc.ToRelativePath(_fixture.RootPath)
           .ShouldBeEmpty("home directory should return empty string, not '.'");
    }

    [Fact]
    public void ToRelativePath_NestedPath_UsesForwardSlashes()
    {
        // Regardless of host OS separator, paths must use forward slashes.
        var svc      = _fixture.CreateService();
        var absolute = Path.Combine(_fixture.RootPath, "a", "b", "c");

        var result = svc.ToRelativePath(absolute);

        result.ShouldBe("a/b/c");
        result.ShouldNotContain("\\");
    }

    [Theory]
    [InlineData("docs")]
    [InlineData("docs/reports")]
    [InlineData("docs/reports/2025")]
    public void ToRelativePath_RoundTrip_IsSymmetric(string relativePath)
    {
        // ResolvePath → ToRelativePath should give back the original.
        var svc = _fixture.CreateService();
        _fixture.CreateDirectory(relativePath);

        var absolute     = svc.ResolvePath(relativePath);
        var roundTripped = svc.ToRelativePath(absolute);

        roundTripped.ShouldBe(relativePath,
            "ResolvePath followed by ToRelativePath should be a lossless round-trip");
    }

    #endregion
}
