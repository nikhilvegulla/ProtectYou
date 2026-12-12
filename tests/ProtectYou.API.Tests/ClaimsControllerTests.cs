using System.Net;
using System.Text.Json;
using ProtectYou.Application.DTOs;
using ProtectYou.Core.Enums;

namespace ProtectYou.API.Tests;

public sealed class ClaimsControllerTests : IDisposable
{
    private const string ClaimsUrl = "/api/v1/claims";

    private readonly ClaimsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ClaimsControllerTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Get_WithoutParameters_Returns200WithThePage()
    {
        var item = new ClaimListItem
        {
            ClaimId = Guid.NewGuid(),
            ClaimNumber = "CLM-0001",
            Status = ClaimStatus.UnderReview,
            ClaimedAmount = 2_500.75m,
            PolicyId = Guid.NewGuid(),
            IncidentDate = new DateOnly(2026, 11, 3),
            CreatedOn = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
            AdjusterId = Guid.NewGuid(),
            ClaimedBy = Guid.NewGuid(),
            EstimatedLiability = 2_000m,
            ApprovedAmount = null
        };
        _factory.ClaimRepository.SearchResult = new PagedResult<ClaimListItem>([item], 1, 10, 11);

        HttpResponseMessage response = await _client.GetAsync(ClaimsUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using JsonDocument body = await ReadJsonAsync(response);
        JsonElement root = body.RootElement;
        Assert.Equal(1, root.GetProperty("pageNumber").GetInt32());
        Assert.Equal(10, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(11, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, root.GetProperty("totalPages").GetInt32());

        JsonElement first = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal(item.ClaimId, first.GetProperty("claimId").GetGuid());
        Assert.Equal("CLM-0001", first.GetProperty("claimNumber").GetString());
        Assert.Equal((int)ClaimStatus.UnderReview, first.GetProperty("status").GetInt32());
        Assert.Equal(2_500.75m, first.GetProperty("claimedAmount").GetDecimal());
        Assert.Equal("2026-11-03", first.GetProperty("incidentDate").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("approvedAmount").ValueKind);

        ClaimListCriteria criteria = SingleSearchCriteria();
        Assert.Equal(1, criteria.PageNumber);
        Assert.Equal(10, criteria.PageSize);
        Assert.Null(criteria.AdjusterId);
        Assert.Null(criteria.Status);
        Assert.Null(criteria.ClaimNumberSearch);
    }

    [Fact]
    public async Task Get_BindsEveryQueryParameter()
    {
        Guid adjusterId = Guid.NewGuid();
        string url = $"{ClaimsUrl}?adjusterId={adjusterId}&claimStatus=PendingInformation" +
                     "&incidentDateFrom=2026-01-01&incidentDateTo=2026-01-31" +
                     "&claimNumber=%20CLM-12%25%20&pageNumber=2&pageSize=25";

        HttpResponseMessage response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        ClaimListCriteria criteria = SingleSearchCriteria();
        Assert.Equal(adjusterId, criteria.AdjusterId);
        Assert.Equal(ClaimStatus.PendingInformation, criteria.Status);
        Assert.Equal(new DateOnly(2026, 1, 1), criteria.IncidentDateFrom);
        Assert.Equal(new DateOnly(2026, 1, 31), criteria.IncidentDateTo);
        Assert.Equal("CLM-12%", criteria.ClaimNumberSearch);
        Assert.Equal(2, criteria.PageNumber);
        Assert.Equal(25, criteria.PageSize);
    }

    [Fact]
    public async Task Get_AcceptsNumericClaimStatus()
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?claimStatus=4");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ClaimStatus.Approved, SingleSearchCriteria().Status);
    }

    [Fact]
    public async Task Get_IntMaxValuePageNumber_IsAccepted()
    {
        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?pageNumber={int.MaxValue}&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(214_748_364_600L, SingleSearchCriteria().Offset);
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
        Assert.Empty(_factory.ClaimRepository.SearchCalls);
    }

    [Fact]
    public async Task Get_ClaimNumberLongerThanMax_Returns400ValidationProblem()
    {
        string claimNumber = new('C', ClaimListQuery.ClaimNumberMaxLength + 1);

        HttpResponseMessage response = await _client.GetAsync($"{ClaimsUrl}?claimNumber={claimNumber}");

        await AssertValidationProblemAsync(response, "ClaimNumber");
        Assert.Empty(_factory.ClaimRepository.SearchCalls);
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
        Assert.Empty(_factory.ClaimRepository.SearchCalls);
    }

    [Fact]
    public async Task Get_PassesTheRequestCancellationTokenToTheRepository()
    {
        await _client.GetAsync(ClaimsUrl);

        Assert.True(Assert.Single(_factory.ClaimRepository.SearchCalls).CancellationToken.CanBeCanceled);
    }

    private ClaimListCriteria SingleSearchCriteria() => Assert.Single(_factory.ClaimRepository.SearchCalls).Criteria;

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
