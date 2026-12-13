namespace ProtectYou.Application.Rules;

/// <summary>
/// Which files can be attached to a claim: PDF, JPEG or PNG, at most 10 MB, and not empty. A file must pass three
/// checks that agree with each other: its extension, the MIME type the client declared, and its first bytes (the
/// file signature), so a renamed executable or script is rejected even with a <c>.pdf</c> name.
/// </summary>
public static class DocumentFileRules
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    /// <summary>Backend <c>dbo.Document.FileName</c> is <c>NVARCHAR(255)</c>.</summary>
    public const int FileNameMaxLength = 255;

    /// <summary>The longest signature checked; read this many bytes from the start of the file.</summary>
    public const int SignatureLength = 8;

    private static readonly DocumentFileType Pdf = new("application/pdf", "PDF", [0x25, 0x50, 0x44, 0x46, 0x2D]); // %PDF-
    private static readonly DocumentFileType Jpeg = new("image/jpeg", "JPEG image", [0xFF, 0xD8, 0xFF]);
    private static readonly DocumentFileType Png = new("image/png", "PNG image", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

    private static readonly IReadOnlyDictionary<string, DocumentFileType> TypesByExtension =
        new Dictionary<string, DocumentFileType>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = Pdf,
            [".jpg"] = Jpeg,
            [".jpeg"] = Jpeg,
            [".png"] = Png
        };

    /// <summary>For messages: <c>.pdf, .jpg, .jpeg, .png</c>.</summary>
    public static string AllowedExtensions { get; } = string.Join(", ", TypesByExtension.Keys);

    /// <returns>The type for the file name's extension, or <c>null</c> when the extension is not allowed.</returns>
    public static DocumentFileType? GetType(string fileName) =>
        TypesByExtension.TryGetValue(Path.GetExtension(fileName), out DocumentFileType? type) ? type : null;

    /// <summary>The last path segment of a client-supplied name, so a name like <c>C:\x\a.pdf</c> becomes <c>a.pdf</c>.</summary>
    public static string ToDisplayName(string fileName)
    {
        string name = fileName.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        return new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
    }
}

/// <summary>An allowed document type: its canonical MIME type, a readable name and its file signature.</summary>
public sealed class DocumentFileType(string contentType, string displayName, byte[] signature)
{
    /// <summary>Stored with the document and sent on download, whatever the client declared.</summary>
    public string ContentType { get; } = contentType;

    public string DisplayName { get; } = displayName;

    /// <summary>The declared MIME type must be this one (case-insensitive, parameters ignored).</summary>
    public bool AcceptsContentType(string? declared) =>
        declared is not null &&
        string.Equals(declared.Split(';')[0].Trim(), ContentType, StringComparison.OrdinalIgnoreCase);

    /// <summary><c>true</c> when the file starts with this type's signature.</summary>
    public bool MatchesSignature(ReadOnlySpan<byte> header) => header.StartsWith(signature);
}

/// <summary>Request-size limits the API host applies to document uploads.</summary>
public static class DocumentUploadLimits
{
    /// <summary>The file limit plus 1 MB for multipart boundaries and headers.</summary>
    public const long MaxRequestBytes = DocumentFileRules.MaxFileSizeBytes + (1024 * 1024);
}
