using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Tests.Integration;

namespace ProtectYou.API.Tests;

/// <summary>
/// The financial assessment, approval, payment and history endpoints through the real API and a throwaway
/// SQL Server database: status codes, response shapes and error codes. Business rules are covered in
/// depth by the SQL Server integration tests in ProtectYou.Infrastructure.Tests.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimFinancialEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabaseFixture _database;
    private ClaimParties _parties = null!;
    private ClaimsApiFactory _factory = null!;
    private HttpClient _client = null!;

    public ClaimFinancialEndpointsTests(SqlServerDatabaseFixture database)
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
    public async Task AssessApprovePayAndRead_ReturnTheDocumentedShapes()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);
        string url = $"/api/v1/claims/{claim.ClaimId}";

        HttpResponseMessage assessed = await _client.PutAsJsonAsync($"{url}/financial-assessment", new
        {
            estimatedLiability = 1_800m,
            repairerEstimateAmount = 1_750m,
            rowVersion = claim.RowVersion
        });
        Assert.Equal(HttpStatusCode.OK, assessed.StatusCode);
        using JsonDocument assessment = await ReadJsonAsync(assessed);
        Assert.Equal(1_800m, assessment.RootElement.GetProperty("estimatedLiability").GetDecimal());
        Assert.Equal(1_750m, assessment.RootElement.GetProperty("repairerEstimateAmount").GetDecimal());

        HttpResponseMessage approvedResponse = await _client.PostAsJsonAsync($"{url}/approval", new
        {
            approvedAmount = 1_500m,
            reason = "Approved based on assessment",
            rowVersion = assessment.RootElement.GetProperty("rowVersion").GetString()
        });
        Assert.Equal(HttpStatusCode.OK, approvedResponse.StatusCode);
        using JsonDocument approval = await ReadJsonAsync(approvedResponse);
        Assert.Equal((int)ClaimStatus.PartiallyApproved, approval.RootElement.GetProperty("status").GetInt32());
        Assert.Equal((int)ClaimStatus.UnderReview, approval.RootElement.GetProperty("previousStatus").GetInt32());
        Assert.Equal(1_500m, approval.RootElement.GetProperty("approvedAmount").GetDecimal());

        HttpResponseMessage paidResponse = await _client.PostAsJsonAsync($"{url}/payments", new
        {
            amount = 1_000m,
            paymentReference = "PAY-2026-0004",
            paymentStatus = (int)PaymentStatus.Completed,
            rowVersion = approval.RootElement.GetProperty("rowVersion").GetString()
        });
        Assert.Equal(HttpStatusCode.Created, paidResponse.StatusCode);
        using JsonDocument paid = await ReadJsonAsync(paidResponse);
        Assert.Equal((int)ClaimStatus.PartiallySettled, paid.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(1_000m, paid.RootElement.GetProperty("settledAmount").GetDecimal());
        Assert.Equal(500m, paid.RootElement.GetProperty("remainingAmount").GetDecimal());
        JsonElement payment = paid.RootElement.GetProperty("payment");
        Assert.Equal("PAY-2026-0004", payment.GetProperty("paymentReference").GetString());
        Assert.Equal((int)PaymentStatus.Completed, payment.GetProperty("paymentStatus").GetInt32());
        Assert.NotEqual(Guid.Empty, payment.GetProperty("paymentId").GetGuid());

        using JsonDocument payments = await ReadJsonAsync(await _client.GetAsync($"{url}/payments"));
        Assert.Equal(1_500m, payments.RootElement.GetProperty("approvedAmount").GetDecimal());
        Assert.Equal(1_000m, payments.RootElement.GetProperty("settledAmount").GetDecimal());
        Assert.Equal(500m, payments.RootElement.GetProperty("remainingAmount").GetDecimal());
        Assert.Single(payments.RootElement.GetProperty("payments").EnumerateArray());

        HttpResponseMessage historyResponse = await _client.GetAsync($"{url}/history");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        using JsonDocument history = await ReadJsonAsync(historyResponse);
        JsonElement[] entries = history.RootElement.EnumerateArray().ToArray();
        Assert.Equal(5, entries.Length);
        JsonElement latest = entries[0];
        Assert.Equal((int)ClaimHistoryField.Status, latest.GetProperty("fieldName").GetInt32());
        Assert.Equal("PartiallySettled", latest.GetProperty("newValue").GetString());
        Assert.Equal(_parties.AdjusterId, latest.GetProperty("actionTakenBy").GetGuid());
        Assert.True(latest.TryGetProperty("claimHistoryId", out _));
        Assert.True(latest.TryGetProperty("oldValue", out _));
        Assert.True(latest.TryGetProperty("actionTakenOn", out _));
    }

    [Theory]
    [InlineData("payments")]
    [InlineData("history")]
    public async Task Reads_ForAMissingClaim_Return404(string resource)
    {
        HttpResponseMessage response = await _client.GetAsync($"/api/v1/claims/{Guid.NewGuid()}/{resource}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal("ClaimNotFound", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ZeroPayment_Returns400_WithTheFieldError()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/payments", new
        {
            amount = 0m,
            paymentStatus = (int)PaymentStatus.Completed,
            rowVersion = claim.RowVersion
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("Amount", out _));
    }

    [Fact]
    public async Task ApprovalAboveTheLiability_Returns409_WithTheErrorCode()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/approval", new
        {
            approvedAmount = 2_000.01m,
            rowVersion = claim.RowVersion
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal("ApprovalAmountExceedsLimit", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PaymentAgainstARejectedClaim_Returns409_WithTheErrorCode()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Rejected);

        HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/payments", new
        {
            amount = 100m,
            paymentStatus = (int)PaymentStatus.Completed,
            rowVersion = claim.RowVersion
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal("PaymentNotAllowed", body.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(ClaimStatus.Approved, "/approval")]
    [InlineData(ClaimStatus.PartiallyApproved, "/approval")]
    [InlineData(ClaimStatus.PartiallySettled, "/payments")]
    [InlineData(ClaimStatus.Settled, "/payments")]
    public async Task StatusEndpoint_RejectsFinancialStatuses_With400(ClaimStatus requested, string workflowRoute)
    {
        // Approved amount equal to the liability: the amounts would support an approval status.
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview, approvedAmount: 2_000m);

        HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/status", new
        {
            newStatus = (int)requested,
            rowVersion = claim.RowVersion
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        string message = body.RootElement.GetProperty("errors").GetProperty("NewStatus")[0].GetString()!;
        Assert.Contains(workflowRoute, message);
    }

    [Fact]
    public async Task StatusEndpoint_StillAppliesManualWorkflowTransitions()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/status", new
        {
            newStatus = (int)ClaimStatus.PendingInformation,
            reason = "Awaiting additional repair documentation",
            rowVersion = claim.RowVersion
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal((int)ClaimStatus.PendingInformation, body.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task PaymentRetry_WithTheSameIdempotencyKey_ReturnsTheOriginalPayment()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        object body = new { amount = 500m, paymentStatus = (int)PaymentStatus.Completed, paymentReference = "PAY-EXT-9", rowVersion = claim.RowVersion };

        HttpResponseMessage first = await PostPaymentAsync(claim.ClaimId, body, "retry-key-1");
        HttpResponseMessage retry = await PostPaymentAsync(claim.ClaimId, body, "retry-key-1");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal("true", Assert.Single(retry.Headers.GetValues("Idempotent-Replayed")));

        using JsonDocument original = await ReadJsonAsync(first);
        using JsonDocument replayed = await ReadJsonAsync(retry);
        Assert.False(original.RootElement.GetProperty("replayed").GetBoolean());
        Assert.True(replayed.RootElement.GetProperty("replayed").GetBoolean());
        Assert.Equal(
            original.RootElement.GetProperty("payment").GetProperty("paymentId").GetGuid(),
            replayed.RootElement.GetProperty("payment").GetProperty("paymentId").GetGuid());
        Assert.Equal(
            original.RootElement.GetProperty("rowVersion").GetString(),
            replayed.RootElement.GetProperty("rowVersion").GetString());

        using JsonDocument payments = await ReadJsonAsync(await _client.GetAsync($"/api/v1/claims/{claim.ClaimId}/payments"));
        Assert.Equal(1, payments.RootElement.GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task PaymentWithAReusedIdempotencyKey_AndADifferentPayload_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        HttpResponseMessage first = await PostPaymentAsync(
            claim.ClaimId, new { amount = 500m, paymentStatus = (int)PaymentStatus.Completed, rowVersion = claim.RowVersion }, "reused-key");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        HttpResponseMessage reused = await PostPaymentAsync(
            claim.ClaimId, new { amount = 750m, paymentStatus = (int)PaymentStatus.Completed, rowVersion = claim.RowVersion }, "reused-key");

        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        using JsonDocument problem = await ReadJsonAsync(reused);
        Assert.Equal("IdempotencyKeyReused", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PaymentWithAnInvalidIdempotencyKey_Returns400()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        HttpResponseMessage response = await PostPaymentAsync(
            claim.ClaimId, new { amount = 500m, paymentStatus = (int)PaymentStatus.Completed, rowVersion = claim.RowVersion }, new string('k', 101));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = await ReadJsonAsync(response);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("IdempotencyKey", out _));
    }

    [Fact]
    public async Task PaymentStatusEndpoint_CompletesAPendingPayment_AndRejectsInvalidChanges()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        HttpResponseMessage recorded = await _client.PostAsJsonAsync($"/api/v1/claims/{claim.ClaimId}/payments", new
        {
            amount = 500m,
            paymentStatus = (int)PaymentStatus.Pending,
            rowVersion = claim.RowVersion
        });
        using JsonDocument payment = await ReadJsonAsync(recorded);
        Guid paymentId = payment.RootElement.GetProperty("payment").GetProperty("paymentId").GetGuid();
        string rowVersion = payment.RootElement.GetProperty("rowVersion").GetString()!;
        string url = $"/api/v1/claims/{claim.ClaimId}/payments/{paymentId}/status";

        HttpResponseMessage backToPending = await _client.PostAsJsonAsync(url, new { paymentStatus = (int)PaymentStatus.Pending, rowVersion });
        Assert.Equal(HttpStatusCode.BadRequest, backToPending.StatusCode);

        HttpResponseMessage unknown = await _client.PostAsJsonAsync(
            $"/api/v1/claims/{claim.ClaimId}/payments/{Guid.NewGuid()}/status", new { paymentStatus = (int)PaymentStatus.Completed, rowVersion });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using (JsonDocument notFound = await ReadJsonAsync(unknown))
        {
            Assert.Equal("PaymentNotFound", notFound.RootElement.GetProperty("code").GetString());
        }

        HttpResponseMessage completed = await _client.PostAsJsonAsync(url, new
        {
            paymentStatus = (int)PaymentStatus.Completed,
            paymentReference = "BANK-1",
            reason = "Bank confirmed",
            rowVersion
        });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        using JsonDocument body = await ReadJsonAsync(completed);
        JsonElement root = body.RootElement;
        Assert.Equal((int)PaymentStatus.Pending, root.GetProperty("previousPaymentStatus").GetInt32());
        Assert.Equal((int)PaymentStatus.Completed, root.GetProperty("payment").GetProperty("paymentStatus").GetInt32());
        Assert.Equal("BANK-1", root.GetProperty("payment").GetProperty("paymentReference").GetString());
        Assert.Equal((int)ClaimStatus.Approved, root.GetProperty("previousStatus").GetInt32());
        Assert.Equal((int)ClaimStatus.PartiallySettled, root.GetProperty("status").GetInt32());
        Assert.Equal(500m, root.GetProperty("settledAmount").GetDecimal());
        Assert.Equal(1_500m, root.GetProperty("remainingAmount").GetDecimal());
        string newRowVersion = root.GetProperty("rowVersion").GetString()!;
        Assert.NotEqual(rowVersion, newRowVersion);

        HttpResponseMessage again = await _client.PostAsJsonAsync(url, new { paymentStatus = (int)PaymentStatus.Failed, rowVersion = newRowVersion });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using JsonDocument conflict = await ReadJsonAsync(again);
        Assert.Equal("InvalidPaymentStatusTransition", conflict.RootElement.GetProperty("code").GetString());
    }

    private async Task<HttpResponseMessage> PostPaymentAsync(Guid claimId, object body, string idempotencyKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/claims/{claimId}/payments")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await _client.SendAsync(request);
    }

    private async Task<Claim> InsertClaimAsync(ClaimStatus status, decimal? approvedAmount = null)
    {
        Claim claim = _parties.NewClaim(approvedAmount: approvedAmount);
        claim.Status = status;

        await using ServiceProvider provider = _database.CreateServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
}
