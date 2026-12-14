using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Services;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Storage;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// The document service on the real repositories, SQL Server and local-disk storage in a temporary directory:
/// validation, storage and metadata consistency, claim scoping and downloads.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimDocumentIntegrationTests : IAsyncLifetime
{
    private static readonly byte[] PdfBytes = "%PDF-1.7\n% test document\n"u8.ToArray();
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    private readonly SqlServerDatabaseFixture _database;
    private readonly ServiceProvider _provider;
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "ProtectYou.DocumentTests", Guid.NewGuid().ToString("N"));
    private readonly LocalDocumentStorage _storage;
    private ClaimParties _parties = null!;

    public ClaimDocumentIntegrationTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _provider = database.CreateServiceProvider();
        _storage = new LocalDocumentStorage(_storageRoot);
    }

    public async Task InitializeAsync() => _parties = await ClaimParties.CreateAsync(_database);

    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();

        if (Directory.Exists(_storageRoot))
        {
            Directory.Delete(_storageRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Upload_StoresTheFileUnderAGeneratedName_AndRecordsItsMetadata()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result = await CreateService(scope).UploadAsync(
            claim.ClaimId, Upload(@"C:\Users\adjuster\Desktop\repair estimate.pdf", "application/pdf", PdfBytes));

        Assert.True(result.Succeeded);
        ClaimDocumentItem item = result.Value!;
        Assert.Equal("repair estimate.pdf", item.FileName);
        Assert.Equal("application/pdf", item.ContentType);
        Assert.Equal(PdfBytes.Length, item.FileSize);
        Assert.Equal(_parties.AdjusterId, item.UploadedBy);
        Assert.NotEqual(default, item.UploadedOn);

        StoredDocument stored = Assert.Single(await ReadDocumentsAsync(claim.ClaimId));
        Assert.Equal(item.DocumentId, stored.DocumentId);
        Assert.Matches("^[0-9a-f]{32}\\.pdf$", stored.StoredFileName);
        Assert.Equal($"{claim.ClaimId:N}/{stored.StoredFileName}", stored.StoragePath);
        Assert.DoesNotContain("repair", stored.StoragePath);
        Assert.Equal(PdfBytes, await File.ReadAllBytesAsync(Path.Combine(_storageRoot, stored.StoragePath)));
    }

    [Fact]
    public async Task Upload_FileWhoseContentDoesNotMatchItsType_IsRejected_AndNothingIsStored()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result = await CreateService(scope).UploadAsync(
            claim.ClaimId, Upload("estimate.pdf", "application/pdf", "<html><script>alert(1)</script></html>"u8.ToArray()));

        AssertFileError(result, "The file's content is not a valid PDF, although its name says it is.");
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_PngNamedAsJpeg_IsRejected()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result =
            await CreateService(scope).UploadAsync(claim.ClaimId, Upload("photo.jpg", "image/jpeg", PngBytes));

        AssertFileError(result, "The file's content is not a valid JPEG image, although its name says it is.");
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_UnsupportedExtension_IsRejected()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result = await CreateService(scope).UploadAsync(
            claim.ClaimId, Upload("notes.txt", "text/plain", "plain text"u8.ToArray()));

        AssertFileError(result, "Only .pdf, .jpg, .jpeg, .png files can be uploaded.");
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_EmptyFile_IsRejected()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result =
            await CreateService(scope).UploadAsync(claim.ClaimId, Upload("empty.pdf", "application/pdf", []));

        AssertFileError(result, "The file is empty.");
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_FileAboveTenMegabytes_IsRejected()
    {
        Claim claim = await InsertClaimAsync();
        byte[] content = new byte[DocumentFileRules.MaxFileSizeBytes + 1];
        PdfBytes.CopyTo(content, 0);
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result =
            await CreateService(scope).UploadAsync(claim.ClaimId, Upload("large.pdf", "application/pdf", content));

        AssertFileError(result, "The file is larger than the 10 MB limit.");
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_ToAMissingClaim_ReturnsNotFound_AndStoresNothing()
    {
        Guid missingClaimId = Guid.NewGuid();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result =
            await CreateService(scope).UploadAsync(missingClaimId, Upload("estimate.pdf", "application/pdf", PdfBytes));

        Assert.Equal(ServiceResultStatus.NotFound, result.Status);
        Assert.Equal(ServiceErrorCodes.ClaimNotFound, result.Error!.Code);
        Assert.False(Directory.Exists(Path.Combine(_storageRoot, $"{missingClaimId:N}")));
    }

    [Fact]
    public async Task Upload_ByAUserWhoIsNotAnAdjuster_IsRejected()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDocumentItem> result = await CreateService(scope, actingUserId: _parties.ClaimantId)
            .UploadAsync(claim.ClaimId, Upload("estimate.pdf", "application/pdf", PdfBytes));

        Assert.Equal(ServiceResultStatus.Invalid, result.Status);
        Assert.Contains("ActingUserId", result.ValidationErrors.Keys);
        await AssertNothingStoredAsync(claim.ClaimId);
    }

    [Fact]
    public async Task Upload_WhenTheDatabaseInsertFails_DeletesTheSavedFile()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var documents = new ForeignKeyViolatingDocumentRepository(scope.ServiceProvider.GetRequiredService<IDocumentRepository>());
        var service = new ClaimDocumentService(
            TestUnitOfWork.Create(scope.ServiceProvider, documents: documents),
            _storage,
            new TestUserContext(_parties.AdjusterId),
            new UploadDocumentRequestValidator());

        await Assert.ThrowsAsync<SqlException>(() =>
            service.UploadAsync(claim.ClaimId, Upload("estimate.pdf", "application/pdf", PdfBytes)));

        Assert.True(documents.InsertAttempted);
        Assert.Empty(await ReadDocumentsAsync(claim.ClaimId));
        string claimFolder = Path.Combine(_storageRoot, $"{claim.ClaimId:N}");
        Assert.Empty(Directory.Exists(claimFolder) ? Directory.GetFiles(claimFolder) : []);
    }

    [Fact]
    public async Task Upload_WhenStorageFails_CreatesNoDatabaseRecord()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var service = new ClaimDocumentService(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            new FailingDocumentStorage(),
            new TestUserContext(_parties.AdjusterId),
            new UploadDocumentRequestValidator());

        await Assert.ThrowsAsync<IOException>(() =>
            service.UploadAsync(claim.ClaimId, Upload("estimate.pdf", "application/pdf", PdfBytes)));

        Assert.Empty(await ReadDocumentsAsync(claim.ClaimId));
    }

    [Fact]
    public async Task List_ReturnsOnlyTheClaimsDocuments_NewestFirst()
    {
        Claim claim = await InsertClaimAsync();
        Claim otherClaim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IClaimDocumentService service = CreateService(scope);

        ClaimDocumentItem first = (await service.UploadAsync(claim.ClaimId, Upload("first.pdf", "application/pdf", PdfBytes))).Value!;
        ClaimDocumentItem second = (await service.UploadAsync(claim.ClaimId, Upload("second.png", "image/png", PngBytes))).Value!;
        await service.UploadAsync(otherClaim.ClaimId, Upload("other.pdf", "application/pdf", PdfBytes));

        ServiceResult<IReadOnlyList<ClaimDocumentItem>> result = await service.GetDocumentsAsync(claim.ClaimId);

        Assert.True(result.Succeeded);
        Assert.Equal([second.DocumentId, first.DocumentId], result.Value!.Select(item => item.DocumentId));
        Assert.Equal(["second.png", "first.pdf"], result.Value!.Select(item => item.FileName));
    }

    [Fact]
    public async Task List_ForAMissingClaim_ReturnsNotFound()
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<IReadOnlyList<ClaimDocumentItem>> result = await CreateService(scope).GetDocumentsAsync(Guid.NewGuid());

        Assert.Equal(ServiceResultStatus.NotFound, result.Status);
        Assert.Equal(ServiceErrorCodes.ClaimNotFound, result.Error!.Code);
    }

    [Fact]
    public async Task Download_ReturnsTheStoredBytesWithTheOriginalNameAndCanonicalType()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IClaimDocumentService service = CreateService(scope);
        ClaimDocumentItem uploaded =
            (await service.UploadAsync(claim.ClaimId, Upload("scan.PNG", "image/png", PngBytes))).Value!;

        ServiceResult<DocumentDownload> result = await service.DownloadAsync(claim.ClaimId, uploaded.DocumentId);

        Assert.True(result.Succeeded);
        await using Stream content = result.Value!.Content;
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy);
        Assert.Equal(PngBytes, copy.ToArray());
        Assert.Equal("scan.PNG", result.Value.FileName);
        Assert.Equal("image/png", result.Value.ContentType);
    }

    [Fact]
    public async Task Download_ThroughAnotherClaimsId_ReturnsNotFound()
    {
        Claim claim = await InsertClaimAsync();
        Claim otherClaim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IClaimDocumentService service = CreateService(scope);
        ClaimDocumentItem uploaded =
            (await service.UploadAsync(claim.ClaimId, Upload("estimate.pdf", "application/pdf", PdfBytes))).Value!;

        ServiceResult<DocumentDownload> wrongClaim = await service.DownloadAsync(otherClaim.ClaimId, uploaded.DocumentId);
        ServiceResult<DocumentDownload> unknownDocument = await service.DownloadAsync(claim.ClaimId, Guid.NewGuid());

        Assert.Equal(ServiceResultStatus.NotFound, wrongClaim.Status);
        Assert.Equal(ServiceErrorCodes.DocumentNotFound, wrongClaim.Error!.Code);
        Assert.Equal(ServiceErrorCodes.DocumentNotFound, unknownDocument.Error!.Code);
    }

    [Fact]
    public async Task Download_WhenTheMetadataExistsButTheFileDoesNot_ReturnsFileMissing()
    {
        Claim claim = await InsertClaimAsync();
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        Document document = _parties.NewDocument(claim.ClaimId);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Documents.CreateAsync(document);

        ServiceResult<DocumentDownload> result = await CreateService(scope).DownloadAsync(claim.ClaimId, document.DocumentId);

        Assert.Equal(ServiceResultStatus.NotFound, result.Status);
        Assert.Equal(ServiceErrorCodes.DocumentFileMissing, result.Error!.Code);
    }

    private IClaimDocumentService CreateService(AsyncServiceScope scope, Guid? actingUserId = null) => new ClaimDocumentService(
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
        _storage,
        new TestUserContext(actingUserId ?? _parties.AdjusterId),
        new UploadDocumentRequestValidator());

    private static UploadDocumentRequest Upload(string fileName, string contentType, byte[] content) => new()
    {
        FileName = fileName,
        ContentType = contentType,
        Length = content.Length,
        Content = new MemoryStream(content)
    };

    private static void AssertFileError(ServiceResult<ClaimDocumentItem> result, string message)
    {
        Assert.Equal(ServiceResultStatus.Invalid, result.Status);
        Assert.Contains(message, result.ValidationErrors["file"]);
    }

    private async Task AssertNothingStoredAsync(Guid claimId)
    {
        Assert.Empty(await ReadDocumentsAsync(claimId));
        Assert.False(Directory.Exists(Path.Combine(_storageRoot, $"{claimId:N}")));
    }

    private async Task<Claim> InsertClaimAsync()
    {
        Claim claim = _parties.NewClaim();
        claim.Status = ClaimStatus.UnderReview;

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim;
    }

    private Task<IReadOnlyList<StoredDocument>> ReadDocumentsAsync(Guid claimId) => _database.QueryAsync<StoredDocument>(
        "SELECT DocumentId, StoredFileName, StoragePath FROM dbo.Document WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId });

    private sealed record StoredDocument(Guid DocumentId, string StoredFileName, string StoragePath);

    /// <summary>Makes the insert fail inside SQL Server (a foreign-key violation on an unknown uploader).</summary>
    private sealed class ForeignKeyViolatingDocumentRepository(IDocumentRepository inner) : IDocumentRepository
    {
        public bool InsertAttempted { get; private set; }

        public Task CreateAsync(Document document, CancellationToken cancellationToken = default)
        {
            InsertAttempted = true;
            document.UploadedBy = Guid.NewGuid();
            return inner.CreateAsync(document, cancellationToken);
        }

        public Task<Document?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(documentId, cancellationToken);

        public Task<IReadOnlyList<Document>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
            inner.GetByClaimIdAsync(claimId, cancellationToken);
    }

    /// <summary>Storage whose write always fails, as a full or unavailable disk would.</summary>
    private sealed class FailingDocumentStorage : IDocumentStorage
    {
        public Task<string> SaveAsync(Guid claimId, string storedFileName, Stream content, CancellationToken cancellationToken = default) =>
            throw new IOException("There is not enough space on the disk.");

        public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
