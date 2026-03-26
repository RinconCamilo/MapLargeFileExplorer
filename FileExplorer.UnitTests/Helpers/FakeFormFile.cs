using System.Net.Mime;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace FileExplorer.UnitTests.Helpers;

public sealed class FakeFormFile(string fileName, string content) : IFormFile
{
    private readonly byte[] _content = Encoding.UTF8.GetBytes(content);

    public string FileName { get; } = fileName;
    public string Name { get; } = "files";
    public long Length { get; } = content.Length;
    public string ContentType { get; } = MediaTypeNames.Application.Octet;

    public string ContentDisposition => $"form-data; name=\"files\"; filename=\"{FileName}\"";
    public IHeaderDictionary Headers => new HeaderDictionary();


    public Stream OpenReadStream() => new MemoryStream(_content);

    public void CopyTo(Stream target) => new MemoryStream(_content).CopyTo(target);

    public async Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
    {
        await new MemoryStream(_content).CopyToAsync(target, cancellationToken);
    }
}
