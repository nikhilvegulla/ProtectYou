using System.Data;
using AutoMapper;
using Dapper;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimRepository : IClaimRepository
{
    // Same size for every call so SQL Server reuses one parameter definition; comfortably above
    // the longest escaped pattern (50 characters, each possibly doubled, plus two wildcards).
    private const int ClaimNumberPatternSize = 4000;

    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public ClaimRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbClaim? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaim>(
            ClaimQueries.GetById, new { ClaimId = claimId }, cancellationToken);

        return row is null ? null : _mapper.Map<Claim>(row);
    }

    public async Task<Claim?> GetByIdForUpdateAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        if (!_dbContext.HasActiveTransaction)
        {
            // Outside a transaction the lock would be released as soon as the statement completes.
            throw new InvalidOperationException("GetByIdForUpdateAsync must be called inside a transaction.");
        }

        DbClaim? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaim>(
            ClaimQueries.GetByIdForUpdate, new { ClaimId = claimId }, cancellationToken);

        return row is null ? null : _mapper.Map<Claim>(row);
    }

    public async Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default)
    {
        DbClaim? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaim>(
            ClaimQueries.GetByClaimNumber, new { ClaimNumber = claimNumber }, cancellationToken);

        return row is null ? null : _mapper.Map<Claim>(row);
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaim> rows = await _dbContext.QueryAsync<DbClaim>(
            ClaimQueries.GetByAdjuster, new { AdjusterId = adjusterId }, cancellationToken);

        return _mapper.Map<List<Claim>>(rows);
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaim> rows = await _dbContext.QueryAsync<DbClaim>(
            ClaimQueries.GetByStatus, new { Status = (short)status }, cancellationToken);

        return _mapper.Map<List<Claim>>(rows);
    }

    public async Task<PagedResult<ClaimListItem>> SearchAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        DynamicParameters parameters = CreateSearchParameters(criteria);

        int totalCount = await _dbContext.ExecuteScalarAsync<int>(
            ClaimQueries.CountClaims, parameters, cancellationToken);

        IReadOnlyList<DbClaimListItem> rows = totalCount == 0
            ? []
            : await _dbContext.QueryAsync<DbClaimListItem>(ClaimQueries.SearchClaims, parameters, cancellationToken);

        return new PagedResult<ClaimListItem>(
            _mapper.Map<List<ClaimListItem>>(rows), criteria.PageNumber, criteria.PageSize, totalCount);
    }

    public async Task<IReadOnlyDictionary<ClaimStatus, int>> CountByStatusAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        DynamicParameters parameters = CreateFilterParameters(criteria, status: null);

        IReadOnlyList<DbClaimStatusCount> rows = await _dbContext.QueryAsync<DbClaimStatusCount>(
            ClaimQueries.CountClaimsByStatus, parameters, cancellationToken);

        return rows.ToDictionary(row => (ClaimStatus)row.Status, row => row.ClaimCount);
    }

    public async Task<IReadOnlyList<CurrencyExposure>> GetExposureByCurrencyAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        DynamicParameters parameters = CreateFilterParameters(criteria, status: null);
        parameters.Add("Settled", (short)ClaimStatus.Settled, DbType.Int16);
        parameters.Add("Rejected", (short)ClaimStatus.Rejected, DbType.Int16);
        parameters.Add("Approved", (short)ClaimStatus.Approved, DbType.Int16);
        parameters.Add("PartiallyApproved", (short)ClaimStatus.PartiallyApproved, DbType.Int16);
        parameters.Add("PartiallySettled", (short)ClaimStatus.PartiallySettled, DbType.Int16);
        parameters.Add("Completed", (short)PaymentStatus.Completed, DbType.Int16);

        IReadOnlyList<DbCurrencyExposure> rows = await _dbContext.QueryAsync<DbCurrencyExposure>(
            ClaimQueries.ExposureByCurrency, parameters, cancellationToken);

        return rows.Select(row => new CurrencyExposure
        {
            CurrencyCode = row.CurrencyCode,
            OpenClaimCount = row.OpenClaimCount,
            TotalEstimatedLiability = row.TotalEstimatedLiability,
            ApprovedUnpaidAmount = row.ApprovedUnpaidAmount
        }).ToList();
    }

    /// <summary>
    /// Builds a LIKE "contains" pattern that matches <paramref name="value"/> literally, for use with
    /// <c>ESCAPE '\'</c>. The escape character itself is escaped first.
    /// </summary>
    internal static string ToContainsPattern(string value)
    {
        string escaped = value
            .Replace(@"\", @"\\")
            .Replace("%", @"\%")
            .Replace("_", @"\_")
            .Replace("[", @"\[");

        return $"%{escaped}%";
    }

    private static DynamicParameters CreateSearchParameters(ClaimListCriteria criteria)
    {
        DynamicParameters parameters = CreateFilterParameters(criteria, criteria.Status);
        parameters.Add("Offset", criteria.Offset, DbType.Int64);
        parameters.Add("PageSize", criteria.PageSize, DbType.Int32);
        return parameters;
    }

    private static DynamicParameters CreateFilterParameters(ClaimListCriteria criteria, ClaimStatus? status)
    {
        // Explicit types so NULL filters are typed and Status is sent as SMALLINT, not INT.
        var parameters = new DynamicParameters();
        parameters.Add("AdjusterId", criteria.AdjusterId, DbType.Guid);
        parameters.Add("Status", status is { } value ? (short)value : null, DbType.Int16);
        parameters.Add("IncidentDateFrom", criteria.IncidentDateFrom, DbType.Date);
        parameters.Add("IncidentDateTo", criteria.IncidentDateTo, DbType.Date);
        parameters.Add(
            "ClaimNumberPattern",
            criteria.ClaimNumberSearch is null ? null : ToContainsPattern(criteria.ClaimNumberSearch),
            DbType.String,
            size: ClaimNumberPatternSize);
        return parameters;
    }

    public async Task CreateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        if (claim.ClaimId == Guid.Empty)
        {
            claim.ClaimId = Guid.NewGuid();
        }

        DbClaim parameters = _mapper.Map<DbClaim>(claim);
        InsertedClaim inserted = await _dbContext.QuerySingleAsync<InsertedClaim>(
            ClaimQueries.Insert, parameters, cancellationToken);

        claim.CreatedOn = inserted.CreatedOn;
        claim.RowVersion = inserted.RowVersion;
    }

    public async Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        DbClaim parameters = _mapper.Map<DbClaim>(claim);
        UpdatedClaim? updated = await _dbContext.QuerySingleOrDefaultAsync<UpdatedClaim>(
            ClaimQueries.Update, parameters, cancellationToken);

        if (updated is null)
        {
            return false;
        }

        claim.UpdatedOn = updated.UpdatedOn;
        claim.RowVersion = updated.RowVersion;
        return true;
    }

    private sealed class InsertedClaim
    {
        public DateTime CreatedOn { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }

    private sealed class UpdatedClaim
    {
        public DateTime UpdatedOn { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }
}
