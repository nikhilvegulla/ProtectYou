using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class DocumentRepository : IDocumentRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public DocumentRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<Document?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        DbDocument? row = await _dbContext.QuerySingleOrDefaultAsync<DbDocument>(
            DocumentQueries.GetById, new { DocumentId = documentId }, cancellationToken);

        return row is null ? null : _mapper.Map<Document>(row);
    }

    public async Task<IReadOnlyList<Document>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbDocument> rows = await _dbContext.QueryAsync<DbDocument>(
            DocumentQueries.GetByClaimId, new { ClaimId = claimId }, cancellationToken);

        return _mapper.Map<List<Document>>(rows);
    }

    public async Task CreateAsync(Document document, CancellationToken cancellationToken = default)
    {
        if (document.DocumentId == Guid.Empty)
        {
            document.DocumentId = Guid.NewGuid();
        }

        DbDocument parameters = _mapper.Map<DbDocument>(document);
        document.UploadedOn = await _dbContext.QuerySingleAsync<DateTime>(
            DocumentQueries.Insert, parameters, cancellationToken);
    }
}
