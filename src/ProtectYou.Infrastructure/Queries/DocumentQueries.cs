namespace ProtectYou.Infrastructure.Queries;

internal static class DocumentQueries
{
    private const string SelectDocument = """
        SELECT DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy, UploadedOn
        FROM dbo.Document
        """;

    public const string GetById = $"""
        {SelectDocument}
        WHERE DocumentId = @DocumentId;
        """;

    public const string GetByClaimId = $"""
        {SelectDocument}
        WHERE ClaimId = @ClaimId
        ORDER BY UploadedOn, DocumentId;
        """;

    public const string Insert = """
        INSERT INTO dbo.Document (DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy)
        OUTPUT INSERTED.UploadedOn
        VALUES (@DocumentId, @ClaimId, @FileName, @StoredFileName, @ContentType, @FileSize, @StoragePath, @UploadedBy);
        """;
}
