using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class DocumentRepository : IDocumentRepository
{
    private const string SelectDocument = """
        SELECT DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy, UploadedOn
        FROM dbo.Document
        """;

    private const string InsertDocument = """
        INSERT INTO dbo.Document (DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy)
        OUTPUT INSERTED.UploadedOn
        VALUES (@DocumentId, @ClaimId, @FileName, @StoredFileName, @ContentType, @FileSize, @StoragePath, @UploadedBy);
        """;

    private readonly ProtectYouDbContext _dbContext;

    public DocumentRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Document?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Document>(_dbContext.CreateCommand(
            $"{SelectDocument} WHERE DocumentId = @DocumentId;",
            new { DocumentId = documentId },
            cancellationToken));
    }

    public async Task<IReadOnlyList<Document>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<Document> documents = await connection.QueryAsync<Document>(_dbContext.CreateCommand(
            $"{SelectDocument} WHERE ClaimId = @ClaimId ORDER BY UploadedOn, DocumentId;",
            new { ClaimId = claimId },
            cancellationToken));

        return documents.AsList();
    }

    public async Task CreateAsync(Document document, CancellationToken cancellationToken = default)
    {
        if (document.DocumentId == Guid.Empty)
        {
            document.DocumentId = Guid.NewGuid();
        }

        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        document.UploadedOn = await connection.QuerySingleAsync<DateTime>(
            _dbContext.CreateCommand(InsertDocument, document, cancellationToken));
    }
}
