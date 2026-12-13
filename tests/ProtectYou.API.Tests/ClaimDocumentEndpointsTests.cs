using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Tests.Integration;

namespace ProtectYou.API.Tests;

/// <summary>
/// The document endpoints through the real API, a throwaway SQL Server database and a temporary storage
/// directory: multipart binding, status codes, response shapes and download headers.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimDocumentEndpointsTests : IAsyncLifetime
{
    private static readonly byte[] PdfBytes = "%PDF-1.7\n% api test\n"u8.ToArray();

    private readonly SqlServerDatabaseFixture _database;
    private ClaimParties _parties = null!;
    private ClaimsApiFactory _factory = null!;
    private HttpClient _client = null!;

    public ClaimDocumentEndpointsTests(SqlServerDatabaseFixture database)
    {
        _database = database;
    }

    public async Task InitializeAsync()
    {
        _parties = await ClaimParties.CreateAsync(_database);
        _factory = new ClaimsApiFactory(_database.ConnectionString, _parties.AdjusterId);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task UploadListAndDownload_ReturnTheDocumentedShapes()
    {
        Guid claimId = await InsertClaimAsync();
        string url = $"/api/v1/claims/{claimId}/documents";

        HttpResponseMessage uploaded = await UploadAsync(claimId, "repair estimate.pdf", "application/pdf", PdfBytes);

        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        using JsonDocument created = await ReadJsonAsync(uploaded);
        JsonElement item = created.RootElement;
        Guid documentId = item.GetProperty("documentId").GetGuid();
        Assert.Equal($"{url}/{documentId}/download", uploaded.Headers.Location!.OriginalString);
        Assert.Equal("repair estimate.pdf", item.GetProperty("fileName").GetString());
        Assert.Equal("application/pdf", item.GetProperty("contentType").GetString());
        Assert.Equal(PdfBytes.Length, item.GetProperty("fileSize").GetInt64());
        Assert.Equal(_parties.AdjusterId, item.GetProperty("uploadedBy").GetGuid());
        Assert.Equal(
            ["documentId", "fileName", "contentType", "fileSize", "uploadedBy", "uploadedOn"],
            item.EnumerateObject().Select(property => property.Name));

        HttpResponseMessage listed = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        using JsonDocument list = await ReadJsonAsync(listed);
        Assert.Equal(documentId, Assert.Single(list.RootElement.EnumerateArray()).GetProperty("documentId").GetGuid());

        HttpResponseMessage downloaded = await _client.GetAsync($"{url}/{documentId}/download");
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal("application/pdf", downloaded.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", downloaded.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("repair estimate.pdf", downloaded.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("nosniff", Assert.Single(downloaded.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(PdfBytes, await downloaded.Content.ReadAsByteArrayAsync());

        string storedFile = Assert.Single(Directory.GetFiles(_factory.DocumentStorageRoot, "*", SearchOption.AllDirectories));
        Assert.DoesNotContain("repair", storedFile);
    }

    [Fact]
    public async Task Upload_WithForgedContent_Returns400WithTheFileError()
    {
        Guid claimId = await InsertClaimAsync();

        HttpResponseMessage response = await UploadAsync(claimId, "photo.png", "image/png", "not a png"u8.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using JsonDocument problem = await ReadJsonAsync(response);
        Assert.Equal(
            "The file's content is not a valid PNG image, although its name says it is.",
            problem.RootElement.GetProperty("errors").GetProperty("file")[0].GetString());
    }

    [Fact]
    public async Task Upload_WithoutAFile_Returns400()
    {
        Guid claimId = await InsertClaimAsync();
        using var form = new MultipartFormDataContent { { new StringContent("x"), "note" } };

        HttpResponseMessage response = await _client.PostAsync($"/api/v1/claims/{claimId}/documents", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = await ReadJsonAsync(response);
        Assert.Equal("A file is required.", problem.RootElement.GetProperty("errors").GetProperty("file")[0].GetString());
    }

    [Fact]
    public async Task UploadAndList_ForAMissingClaim_Return404ClaimNotFound()
    {
        Guid missingClaimId = Guid.NewGuid();

        HttpResponseMessage upload = await UploadAsync(missingClaimId, "estimate.pdf", "application/pdf", PdfBytes);
        HttpResponseMessage list = await _client.GetAsync($"/api/v1/claims/{missingClaimId}/documents");

        foreach (HttpResponseMessage response in new[] { upload, list })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            using JsonDocument problem = await ReadJsonAsync(response);
            Assert.Equal("ClaimNotFound", problem.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Download_ThroughAnotherClaim_Returns404DocumentNotFound()
    {
        Guid claimId = await InsertClaimAsync();
        Guid otherClaimId = await InsertClaimAsync();
        using JsonDocument created = await ReadJsonAsync(await UploadAsync(claimId, "estimate.pdf", "application/pdf", PdfBytes));
        Guid documentId = created.RootElement.GetProperty("documentId").GetGuid();

        HttpResponseMessage response = await _client.GetAsync($"/api/v1/claims/{otherClaimId}/documents/{documentId}/download");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using JsonDocument problem = await ReadJsonAsync(response);
        Assert.Equal("DocumentNotFound", problem.RootElement.GetProperty("code").GetString());
    }

    private async Task<HttpResponseMessage> UploadAsync(Guid claimId, string fileName, string contentType, byte[] content)
    {
        using var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { file, "file", fileName } };
        return await _client.PostAsync($"/api/v1/claims/{claimId}/documents", form);
    }

    private async Task<Guid> InsertClaimAsync()
    {
        Claim claim = _parties.NewClaim();
        claim.Status = ClaimStatus.UnderReview;

        await using ServiceProvider provider = _database.CreateServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim.ClaimId;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
}
