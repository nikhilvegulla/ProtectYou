using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Validators;

namespace ProtectYou.Application.Tests;

public sealed class UploadDocumentRequestValidatorTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private readonly UploadDocumentRequestValidator _validator = new();

    [Fact]
    public void ValidRequest_HasNoErrors() =>
        Assert.Empty(_validator.Validate(ClaimId, Request("estimate.pdf", "application/pdf", 1_024), UserId));

    [Fact]
    public void MissingFile_IsRejected()
    {
        var request = new UploadDocumentRequest();

        Assert.Equal(["A file is required."], _validator.Validate(ClaimId, request, UserId)["file"]);
    }

    [Fact]
    public void EmptyFile_IsRejected() =>
        Assert.Contains("The file is empty.", FileErrors(Request("estimate.pdf", "application/pdf", 0)));

    [Fact]
    public void FileAboveTenMegabytes_IsRejected_AndExactlyTenIsAccepted()
    {
        Assert.Contains(
            "The file is larger than the 10 MB limit.",
            FileErrors(Request("photo.png", "image/png", DocumentFileRules.MaxFileSizeBytes + 1)));
        Assert.Empty(_validator.Validate(ClaimId, Request("photo.png", "image/png", DocumentFileRules.MaxFileSizeBytes), UserId));
    }

    [Theory]
    [InlineData("invoice.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("photo.gif", "image/gif")]
    [InlineData("payload.exe", "application/octet-stream")]
    public void UnsupportedExtension_IsRejected(string fileName, string contentType) =>
        Assert.Contains("Only .pdf, .jpg, .jpeg, .png files can be uploaded.", FileErrors(Request(fileName, contentType, 10)));

    [Fact]
    public void ContentTypeThatDoesNotMatchTheExtension_IsRejected() =>
        Assert.Contains(
            "The file's type (text/html) does not match its extension; expected application/pdf.",
            FileErrors(Request("estimate.pdf", "text/html", 10)));

    [Fact]
    public void FileNameLongerThanTheColumn_IsRejected() =>
        Assert.Contains(
            "The file name must be 1 to 255 characters.",
            FileErrors(Request(new string('a', 252) + ".pdf", "application/pdf", 10)));

    [Fact]
    public void EmptyClaimIdAndMissingUser_AreReported()
    {
        IReadOnlyDictionary<string, string[]> errors =
            _validator.Validate(Guid.Empty, Request("estimate.pdf", "application/pdf", 10), actingUserId: null);

        Assert.Contains("ClaimId", errors.Keys);
        Assert.Contains("ActingUserId", errors.Keys);
    }

    private string[] FileErrors(UploadDocumentRequest request) => _validator.Validate(ClaimId, request, UserId)["file"];

    private static UploadDocumentRequest Request(string fileName, string contentType, long length) => new()
    {
        FileName = fileName,
        ContentType = contentType,
        Length = length,
        Content = new MemoryStream()
    };
}
