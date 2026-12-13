namespace ProtectYou.Application.DTOs;

/// <summary>A document file ready to send. The caller owns <see cref="Content"/> and disposes it.</summary>
public sealed class DocumentDownload
{
    public required Stream Content { get; init; }

    /// <summary>The original file name, for the download's <c>Content-Disposition</c>.</summary>
    public required string FileName { get; init; }

    public required string ContentType { get; init; }
}
