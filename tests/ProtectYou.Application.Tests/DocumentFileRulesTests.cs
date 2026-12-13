using ProtectYou.Application.Rules;

namespace ProtectYou.Application.Tests;

public sealed class DocumentFileRulesTests
{
    [Theory]
    [InlineData("estimate.pdf", "application/pdf")]
    [InlineData("photo.JPG", "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpeg")]
    [InlineData("scan.png", "image/png")]
    public void GetType_AllowedExtensions_ReturnTheCanonicalContentType(string fileName, string contentType) =>
        Assert.Equal(contentType, DocumentFileRules.GetType(fileName)!.ContentType);

    [Theory]
    [InlineData("invoice.docx")]
    [InlineData("photo.gif")]
    [InlineData("script.pdf.exe")]
    [InlineData("no-extension")]
    public void GetType_OtherExtensions_AreNotAllowed(string fileName) =>
        Assert.Null(DocumentFileRules.GetType(fileName));

    [Theory]
    [InlineData(@"C:\Users\someone\Desktop\estimate.pdf", "estimate.pdf")]
    [InlineData("../../etc/passwd.png", "passwd.png")]
    [InlineData("  photo\u0007.jpg  ", "photo.jpg")]
    public void ToDisplayName_KeepsOnlyTheLastSegmentWithoutControlCharacters(string supplied, string expected) =>
        Assert.Equal(expected, DocumentFileRules.ToDisplayName(supplied));

    [Theory]
    [InlineData("image/jpeg", true)]
    [InlineData("IMAGE/JPEG", true)]
    [InlineData("image/jpeg; charset=binary", true)]
    [InlineData("image/png", false)]
    [InlineData("application/octet-stream", false)]
    [InlineData(null, false)]
    public void AcceptsContentType_RequiresTheTypesOwnMimeType(string? declared, bool accepted) =>
        Assert.Equal(accepted, DocumentFileRules.GetType("a.jpg")!.AcceptsContentType(declared));

    [Fact]
    public void MatchesSignature_ChecksTheLeadingBytes()
    {
        Assert.True(DocumentFileRules.GetType("a.pdf")!.MatchesSignature("%PDF-1.7"u8));
        Assert.True(DocumentFileRules.GetType("a.jpg")!.MatchesSignature([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.True(DocumentFileRules.GetType("a.png")!.MatchesSignature([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));

        Assert.False(DocumentFileRules.GetType("a.pdf")!.MatchesSignature("<html>"u8));
        Assert.False(DocumentFileRules.GetType("a.png")!.MatchesSignature([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.False(DocumentFileRules.GetType("a.jpg")!.MatchesSignature([0xFF, 0xD8]));
    }
}
