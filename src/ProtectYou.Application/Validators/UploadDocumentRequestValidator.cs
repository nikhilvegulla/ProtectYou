using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates an upload's shape: a file is present and not empty, at most 10 MB, with an allowed extension and a
/// matching declared MIME type. The file signature is checked by the service, which reads the content.
/// </summary>
public sealed class UploadDocumentRequestValidator
{
    /// <summary>
    /// Error key for the file: the multipart field name. MVC's model state already holds this key (case-insensitively)
    /// once the field is bound, so using the same spelling keeps the response key the same whether or not a file was sent.
    /// </summary>
    public const string FileKey = "file";

    public IReadOnlyDictionary<string, string[]> Validate(Guid claimId, UploadDocumentRequest request, Guid? actingUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);
        errors.ActingUser(actingUserId);

        if (request.Content is null || string.IsNullOrWhiteSpace(request.FileName))
        {
            errors.Add(FileKey, "A file is required.");
            return errors.Build();
        }

        string name = DocumentFileRules.ToDisplayName(request.FileName);
        DocumentFileType? type = DocumentFileRules.GetType(name);

        if (request.Length <= 0)
        {
            errors.Add(FileKey, "The file is empty.");
        }
        else if (request.Length > DocumentFileRules.MaxFileSizeBytes)
        {
            errors.Add(FileKey, $"The file is larger than the {DocumentFileRules.MaxFileSizeBytes / (1024 * 1024)} MB limit.");
        }

        if (name.Length == 0 || name.Length > DocumentFileRules.FileNameMaxLength)
        {
            errors.Add(FileKey, $"The file name must be 1 to {DocumentFileRules.FileNameMaxLength} characters.");
        }

        if (type is null)
        {
            errors.Add(FileKey, $"Only {DocumentFileRules.AllowedExtensions} files can be uploaded.");
        }
        else if (!type.AcceptsContentType(request.ContentType))
        {
            errors.Add(FileKey, $"The file's type ({request.ContentType ?? "none"}) does not match its extension; expected {type.ContentType}.");
        }

        return errors.Build();
    }
}
