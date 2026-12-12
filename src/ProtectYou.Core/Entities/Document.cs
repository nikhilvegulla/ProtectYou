namespace ProtectYou.Core.Entities;

/// <summary>Metadata for a claim document. The file itself is stored outside the database.</summary>
public sealed class Document
{
    public Guid DocumentId { get; set; }

    public Guid ClaimId { get; set; }

    /// <summary>The original file name supplied by the uploader.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The safe, server-generated file name.</summary>
    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    /// <summary>Size in bytes.</summary>
    public long FileSize { get; set; }

    public string StoragePath { get; set; } = string.Empty;

    public Guid UploadedBy { get; set; }

    /// <summary>UTC. Set by the database when the document is created.</summary>
    public DateTime UploadedOn { get; set; }
}
