using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using ProtectYou.Infrastructure.Mapping;

namespace ProtectYou.Infrastructure.Tests;

internal static class TestMappers
{
    public static MapperConfiguration Configuration { get; } =
        new(cfg => cfg.AddProfile<DatabaseMappingProfile>(), NullLoggerFactory.Instance);

    public static IMapper Mapper { get; } = Create();

    private static IMapper Create()
    {
        Configuration.AssertConfigurationIsValid();
        return Configuration.CreateMapper();
    }
}
