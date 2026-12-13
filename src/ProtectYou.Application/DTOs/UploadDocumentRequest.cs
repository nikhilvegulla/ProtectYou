namespace ProtectYou.Application.DTOs;

/// <summary>
/// A document upload, independent of HTTP: the API maps the multipart file (<c>IFormFile</c>) onto it.
/// <see cref="Content"/> must be seekable, because the service reads the file signature before storing it.
/// </summary>
public sealed class UploadDocumentRequest
{
    /// <summary>The name the uploader gave the file. Kept as metadata only; never used as a storage path.</summary>
    public string? FileName { get; init; }

    /// <summary>The MIME type the client declared.</summary>
    public string? ContentType { get; init; }

    /// <summary>Size in bytes, as received.</summary>
    public long Length { get; init; }

    public Stream? Content { get; init; }
}
