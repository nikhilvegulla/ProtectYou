using ProtectYou.Infrastructure.Storage;

namespace ProtectYou.Infrastructure.Tests.Storage;

/// <summary>The local-disk document store, in a temporary directory deleted after each test.</summary>
public sealed class LocalDocumentStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ProtectYou.StorageTests", Guid.NewGuid().ToString("N"));
    private readonly LocalDocumentStorage _storage;

    public LocalDocumentStorageTests() => _storage = new LocalDocumentStorage(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Save_WritesUnderTheClaimFolder_AndReturnsARelativeKey()
    {
        Guid claimId = Guid.NewGuid();

        string key = await _storage.SaveAsync(claimId, "abc.pdf", new MemoryStream("%PDF-1.7"u8.ToArray()));

        Assert.Equal($"{claimId:N}/abc.pdf", key);
        Assert.False(Path.IsPathRooted(key));
        Assert.Equal("%PDF-1.7"u8.ToArray(), await File.ReadAllBytesAsync(Path.Combine(_root, $"{claimId:N}", "abc.pdf")));
    }

    [Fact]
    public async Task Save_NeverOverwritesAnExistingFile()
    {
        Guid claimId = Guid.NewGuid();
        string key = await _storage.SaveAsync(claimId, "same.png", new MemoryStream([1, 2, 3]));

        await Assert.ThrowsAsync<IOException>(() => _storage.SaveAsync(claimId, "same.png", new MemoryStream([9])));

        await using Stream stream = (await _storage.OpenReadAsync(key))!;
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        Assert.Equal([1, 2, 3], copy.ToArray());
    }

    [Fact]
    public async Task Save_WhenTheContentFailsMidway_LeavesNoPartialFile()
    {
        Guid claimId = Guid.NewGuid();

        await Assert.ThrowsAsync<IOException>(() => _storage.SaveAsync(claimId, "broken.pdf", new FailingStream()));

        Assert.False(File.Exists(Path.Combine(_root, $"{claimId:N}", "broken.pdf")));
    }

    [Theory]
    [InlineData("../outside.pdf")]
    [InlineData("a/b.pdf")]
    [InlineData("")]
    public async Task Save_RejectsAStoredNameThatIsNotAPlainFileName(string storedFileName) =>
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.SaveAsync(Guid.NewGuid(), storedFileName, new MemoryStream([1])));

    [Theory]
    [InlineData("../../Windows/win.ini")]
    [InlineData(@"C:\Windows\win.ini")]
    [InlineData("missing/none.pdf")]
    [InlineData("")]
    public async Task OpenRead_ReturnsNullForMissingOrEscapingKeys(string key) =>
        Assert.Null(await _storage.OpenReadAsync(key));

    [Fact]
    public async Task Delete_RemovesTheFile_AndIgnoresMissingOrEscapingKeys()
    {
        string key = await _storage.SaveAsync(Guid.NewGuid(), "gone.jpg", new MemoryStream([0xFF, 0xD8, 0xFF]));

        await _storage.DeleteAsync(key);
        await _storage.DeleteAsync(key);
        await _storage.DeleteAsync("../../outside.txt");

        Assert.Null(await _storage.OpenReadAsync(key));
    }

    /// <summary>Returns a few bytes, then fails as a dropped connection would.</summary>
    private sealed class FailingStream : MemoryStream
    {
        private bool _returnedData;

        public FailingStream() : base([0x25, 0x50, 0x44, 0x46, 0x2D]) { }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_returnedData)
            {
                throw new IOException("The client disconnected.");
            }

            _returnedData = true;
            return base.ReadAsync(buffer, cancellationToken);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
