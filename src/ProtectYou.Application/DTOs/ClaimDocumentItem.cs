namespace ProtectYou.Application.DTOs;

/// <summary>Document metadata. Storage location and server file name are deliberately not exposed.</summary>
public sealed class ClaimDocumentItem
{
    public Guid DocumentId { get; init; }

    /// <summary>The name the uploader gave the file.</summary>
    public string FileName { get; init; } = string.Empty;

    public string ContentType { get; init; } = string.Empty;

    /// <summary>Size in bytes.</summary>
    public long FileSize { get; init; }

    public Guid UploadedBy { get; init; }

    /// <summary>UTC.</summary>
    public DateTime UploadedOn { get; init; }
}
