namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.Document.</summary>
internal sealed class DbDocument
{
    public Guid DocumentId { get; set; }

    public Guid ClaimId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public string StoragePath { get; set; } = string.Empty;

    public Guid UploadedBy { get; set; }

    public DateTime UploadedOn { get; set; }
}
