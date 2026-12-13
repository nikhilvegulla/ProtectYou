using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Tests.Integration;

namespace ProtectYou.API.Tests;

/// <summary>
/// <c>GET /api/v1/claims</c> through the real API and a throwaway SQL Server database. The database is
/// shared by the whole test run, so every test filters by its own new adjuster.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimsControllerTests : IAsyncLifetime
{
    private const string ClaimsUrl = "/api/v1/claims";

    private readonly SqlServerDatabaseFixture _database;
    private readonly ClaimsApiFactory _factory;
    private readonly HttpClient _client;
    private ClaimParties _parties = null!;

    public ClaimsControllerTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _factory = new ClaimsApiFactory(database.ConnectionString);
        _client = _factory.CreateClient();
    }

    public async Task InitializeAsync() => _parties = await ClaimParties.CreateAsync(_database);

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Get_Returns200WithThePage_AndDefaultPaging()
    {
        Claim claim = await InsertClaimAsync(c => c.Status = ClaimStatus.UnderReview);

        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?adjusterId={_parties.AdjusterId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using JsonDocument body = await ReadJsonAsync(response);
        JsonElement root = body.RootElement;
        Assert.Equal(1, root.GetProperty("pageNumber").GetInt32());
        Assert.Equal(10, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, root.GetProperty("totalPages").GetInt32());

        JsonElement item = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal(claim.ClaimId, item.GetProperty("claimId").GetGuid());
        Assert.Equal(claim.ClaimNumber, item.GetProperty("claimNumber").GetString());
        Assert.Equal((int)ClaimStatus.UnderReview, item.GetProperty("status").GetInt32());
        Assert.Equal(claim.ClaimedAmount, item.GetProperty("claimedAmount").GetDecimal());
        Assert.Equal(_parties.PolicyId, item.GetProperty("policyId").GetGuid());
        Assert.Equal("2026-11-03", item.GetProperty("incidentDate").GetString());
        Assert.Equal(_parties.AdjusterId, item.GetProperty("adjusterId").GetGuid());
        Assert.Equal(_parties.ClaimantId, item.GetProperty("claimedBy").GetGuid());
        Assert.Equal(claim.EstimatedLiability, item.GetProperty("estimatedLiability").GetDecimal());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("approvedAmount").ValueKind);
        Assert.Equal($"{UserType.Adjuster} {_parties.AdjusterId:N}", item.GetProperty("adjusterName").GetString());
        Assert.Equal($"{UserType.Claimant} {_parties.ClaimantId:N}", item.GetProperty("claimantName").GetString());
        Assert.Equal($"POL-{_parties.PolicyId:N}", item.GetProperty("policyNumber").GetString());
        Assert.Equal("GBP", item.GetProperty("currencyCode").GetString());
    }

    [Fact]
    public async Task Get_AppliesEveryFilter_AndMatchesTheClaimNumberLiterally()
    {
        string prefix = Guid.NewGuid().ToString("N")[..12];
        Claim match = await InsertClaimAsync(c =>
        {
            c.ClaimNumber = $"{prefix}-12%A";
            c.Status = ClaimStatus.PendingInformation;
            c.IncidentDate = new DateOnly(2026, 1, 15);
        });
        // Would match if '%' were a wildcard.
        await InsertClaimAsync(c =>
        {
            c.ClaimNumber = $"{prefix}-12XA";
            c.Status = ClaimStatus.PendingInformation;
            c.IncidentDate = new DateOnly(2026, 1, 15);
        });
        // Wrong status, and outside the date range.
        await InsertClaimAsync(c => c.ClaimNumber = $"{prefix}-12%B");
        await InsertClaimAsync(c =>
        {
            c.ClaimNumber = $"{prefix}-12%C";
            c.Status = ClaimStatus.PendingInformation;
            c.IncidentDate = new DateOnly(2026, 2, 1);
        });

        string url = $"{ClaimsUrl}?adjusterId={_parties.AdjusterId}&claimStatus=PendingInformation" +
                     "&incidentDateFrom=2026-01-01&incidentDateTo=2026-01-31" +
                     $"&claimNumber=%20{prefix}-12%25%20&pageNumber=1&pageSize=25";

        HttpResponseMessage response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(25, body.RootElement.GetProperty("pageSize").GetInt32());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(match.ClaimId, item.GetProperty("claimId").GetGuid());
    }

    [Fact]
    public async Task Get_ReturnsTheRequestedPage_NewestFirst()
    {
        Claim oldest = await InsertClaimAsync();
        await InsertClaimAsync();
        await InsertClaimAsync();

        HttpResponseMessage response = await _client.GetAsync(
            $"{ClaimsUrl}?adjusterId={_parties.AdjusterId}&pageNumber=2&pageSize=2");

        using JsonDocument body = await ReadJsonAsync(response);
        JsonElement root = body.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
        Assert.Equal(oldest.ClaimId, Assert.Single(root.GetProperty("items").EnumerateArray()).GetProperty("claimId").GetGuid());
    }

    [Fact]
    public async Task Get_AcceptsNumericClaimStatus()
    {
        Claim approved = await InsertClaimAsync(c =>
        {
            c.Status = ClaimStatus.Approved;
            c.ApprovedAmount = c.EstimatedLiability;
        });
        await InsertClaimAsync();

        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?adjusterId={_parties.AdjusterId}&claimStatus=4");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(approved.ClaimId, Assert.Single(body.RootElement.GetProperty("items").EnumerateArray()).GetProperty("claimId").GetGuid());
    }

    [Fact]
    public async Task Get_IntMaxValuePageNumber_ReturnsAnEmptyPageWithTheTotals()
    {
        await InsertClaimAsync();

        HttpResponseMessage response = await _client.GetAsync(
            $"{ClaimsUrl}?adjusterId={_parties.AdjusterId}&pageNumber={int.MaxValue}&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(1, body.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(int.MaxValue, body.RootElement.GetProperty("pageNumber").GetInt32());
    }

    [Theory]
    [InlineData("pageNumber=0", "PageNumber")]
    [InlineData("pageSize=0", "PageSize")]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("claimStatus=9", "ClaimStatus")]
    [InlineData("incidentDateFrom=2026-02-01&incidentDateTo=2026-01-01", "IncidentDateTo")]
    [InlineData("adjusterId=00000000-0000-0000-0000-000000000000", "AdjusterId")]
    public async Task Get_InvalidParameter_Returns400ValidationProblem(string queryString, string expectedField)
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?{queryString}");

        await AssertValidationProblemAsync(response, expectedField);
    }

    [Fact]
    public async Task Get_ClaimNumberLongerThanMax_Returns400ValidationProblem()
    {
        string claimNumber = new('C', ClaimListQuery.ClaimNumberMaxLength + 1);

        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?claimNumber={claimNumber}");

        await AssertValidationProblemAsync(response, "ClaimNumber");
    }

    [Theory]
    [InlineData("claimStatus=NotAStatus", "ClaimStatus")]
    [InlineData("pageNumber=abc", "PageNumber")]
    [InlineData("incidentDateFrom=not-a-date", "IncidentDateFrom")]
    [InlineData("adjusterId=not-a-guid", "AdjusterId")]
    public async Task Get_UnparseableParameter_Returns400ValidationProblem(string queryString, string expectedField)
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?{queryString}");

        await AssertValidationProblemAsync(response, expectedField);
    }

    [Fact]
    public async Task StatusCounts_Returns200WithEveryStatus_AndTheTotal()
    {
        await InsertClaimAsync(c => c.Status = ClaimStatus.UnderReview);
        await InsertClaimAsync(c => c.Status = ClaimStatus.UnderReview);
        await InsertClaimAsync(c => c.Status = ClaimStatus.Settled);

        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}/status-counts?adjusterId={_parties.AdjusterId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(3, body.RootElement.GetProperty("totalCount").GetInt32());

        Dictionary<int, int> counts = body.RootElement.GetProperty("counts").EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("status").GetInt32(), entry => entry.GetProperty("count").GetInt32());
        Assert.Equal(Enum.GetValues<ClaimStatus>().Select(status => (int)status), counts.Keys);
        Assert.Equal(2, counts[(int)ClaimStatus.UnderReview]);
        Assert.Equal(1, counts[(int)ClaimStatus.Settled]);
        Assert.Equal(0, counts[(int)ClaimStatus.Submitted]);
    }

    [Fact]
    public async Task StatusCounts_IgnoresAClaimStatusParameter_AndMatchesTheListTotal()
    {
        await InsertClaimAsync(c => c.Status = ClaimStatus.Rejected);
        await InsertClaimAsync(c => c.Status = ClaimStatus.Submitted);

        HttpResponseMessage counts = await _client.GetAsync(
            $"{ClaimsUrl}/status-counts?adjusterId={_parties.AdjusterId}&claimStatus=Rejected");
        HttpResponseMessage list = await _client.GetAsync($"{ClaimsUrl}?adjusterId={_parties.AdjusterId}");

        using JsonDocument countsBody = await ReadJsonAsync(counts);
        using JsonDocument listBody = await ReadJsonAsync(list);
        Assert.Equal(2, countsBody.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            listBody.RootElement.GetProperty("totalCount").GetInt32(),
            countsBody.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("incidentDateFrom=2026-02-01&incidentDateTo=2026-01-01", "IncidentDateTo")]
    [InlineData("adjusterId=00000000-0000-0000-0000-000000000000", "AdjusterId")]
    [InlineData("incidentDateFrom=not-a-date", "IncidentDateFrom")]
    public async Task StatusCounts_InvalidParameter_Returns400ValidationProblem(string queryString, string expectedField)
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}/status-counts?{queryString}");

        await AssertValidationProblemAsync(response, expectedField);
    }

    [Fact]
    public async Task ExposureSummary_Returns200_WithOneEntryPerCurrency()
    {
        Claim approved = await InsertClaimAsync(c =>
        {
            c.Status = ClaimStatus.Approved;
            c.ApprovedAmount = 1_500m;
        });
        await InsertClaimAsync(c => c.Status = ClaimStatus.Rejected);
        await _database.ExecuteAsync(
            """
            INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate)
            VALUES (NEWID(), @ClaimId, 500, 2, SYSUTCDATETIME()), (NEWID(), @ClaimId, 300, 1, SYSUTCDATETIME());
            """,
            new { approved.ClaimId });

        HttpResponseMessage response = await _client.GetAsync(
            $"{ClaimsUrl}/exposure-summary?adjusterId={_parties.AdjusterId}&claimStatus=Rejected");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        JsonElement currency = Assert.Single(body.RootElement.GetProperty("currencies").EnumerateArray().ToArray());
        Assert.Equal("GBP", currency.GetProperty("currencyCode").GetString());
        Assert.Equal(1, currency.GetProperty("openClaimCount").GetInt32());
        Assert.Equal(2_000m, currency.GetProperty("totalEstimatedLiability").GetDecimal());
        Assert.Equal(1_000m, currency.GetProperty("approvedUnpaidAmount").GetDecimal());
    }

    [Fact]
    public async Task ExposureSummary_NoOpenClaims_Returns200_WithAnEmptyList()
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}/exposure-summary?adjusterId={_parties.AdjusterId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Empty(body.RootElement.GetProperty("currencies").EnumerateArray());
    }

    [Theory]
    [InlineData("incidentDateFrom=2026-02-01&incidentDateTo=2026-01-01", "IncidentDateTo")]
    [InlineData("adjusterId=00000000-0000-0000-0000-000000000000", "AdjusterId")]
    [InlineData("incidentDateFrom=not-a-date", "IncidentDateFrom")]
    public async Task ExposureSummary_InvalidParameter_Returns400ValidationProblem(string queryString, string expectedField)
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}/exposure-summary?{queryString}");

        await AssertValidationProblemAsync(response, expectedField);
    }

    /// <summary>Inserts a committed claim for this test's parties.</summary>
    private async Task<Claim> InsertClaimAsync(Action<Claim>? customise = null)
    {
        Claim claim = _parties.NewClaim();
        customise?.Invoke(claim);

        await using ServiceProvider provider = _database.CreateServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim;
    }

    private static async Task AssertValidationProblemAsync(HttpResponseMessage response, string expectedField)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(400, body.RootElement.GetProperty("status").GetInt32());

        string[] fields = body.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Contains(fields, field => field.Equals(expectedField, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
}
