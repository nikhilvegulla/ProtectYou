using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Tests;

public sealed class ServiceResultTests
{
    private static readonly ServiceError Error = new("Code", "Title", "Detail");

    [Fact]
    public void Success_CarriesTheValue()
    {
        ServiceResult<int> result = ServiceResult<int>.Success(42);

        Assert.True(result.Succeeded);
        Assert.Equal(ServiceResultStatus.Success, result.Status);
        Assert.Equal(42, result.Value);
        Assert.Empty(result.ValidationErrors);
        Assert.Null(result.Error);
    }

    [Fact]
    public void NotFoundAndConflict_CarryTheError_AndAreNotSuccessful()
    {
        ServiceResult<int> notFound = ServiceResult<int>.NotFound(Error);
        ServiceResult<int> conflict = ServiceResult<int>.Conflict(Error);

        Assert.False(notFound.Succeeded);
        Assert.Equal(ServiceResultStatus.NotFound, notFound.Status);
        Assert.Same(Error, notFound.Error);
        Assert.Empty(notFound.ValidationErrors);

        Assert.False(conflict.Succeeded);
        Assert.Equal(ServiceResultStatus.Conflict, conflict.Status);
        Assert.Same(Error, conflict.Error);
    }

    [Fact]
    public void Invalid_RequiresAtLeastOneError()
    {
        Assert.Throws<ArgumentException>(() => ServiceResult<int>.Invalid(new Dictionary<string, string[]>()));

        ServiceResult<int> result = ServiceResult<int>.Invalid("Field", "Message");

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceResultStatus.Invalid, result.Status);
        Assert.Equal(["Message"], result.ValidationErrors["Field"]);
        Assert.Null(result.Error);
    }
}
