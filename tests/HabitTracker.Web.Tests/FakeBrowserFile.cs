using System.Text;
using Microsoft.AspNetCore.Components.Forms;

namespace HabitTracker.Web.Tests;

/// <summary>A file the user picked, with its contents set by the test.</summary>
public sealed class FakeBrowserFile(string name, string contents) : IBrowserFile
{
    private readonly byte[] _bytes = Encoding.UTF8.GetBytes(contents);

    /// <summary>Thrown when the file is read, like a file moved or deleted after it was picked.</summary>
    public Exception? ReadError { get; init; }

    public string Name => name;

    public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;

    public long Size => _bytes.Length;

    public string ContentType => "application/json";

    /// <summary>Throws like the browser does if the file is bigger than allowed or can't be read.</summary>
    public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
        ReadError is not null ? throw ReadError
        : Size > maxAllowedSize ? throw new IOException("Supplied file is larger than the maximum allowed size.")
        : new MemoryStream(_bytes);
}
