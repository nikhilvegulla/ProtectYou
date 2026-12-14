using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Services;
using ProtectYou.Application.Validators;

namespace ProtectYou.Application.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers application services. Repositories and the unit of work are registered by the
    /// Infrastructure layer; <see cref="Interfaces.IUserContext"/> is registered by the API host.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ClaimListQueryValidator>();
        services.AddSingleton<UpdateClaimStatusRequestValidator>();
        services.AddSingleton<UpdateFinancialAssessmentRequestValidator>();
        services.AddSingleton<ApproveClaimRequestValidator>();
        services.AddSingleton<RecordPaymentRequestValidator>();
        services.AddSingleton<UpdatePaymentStatusRequestValidator>();
        services.AddSingleton<UploadDocumentRequestValidator>();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<IClaimDetailsService, ClaimDetailsService>();
        services.AddScoped<IClaimStatusService, ClaimStatusService>();
        services.AddScoped<IClaimFinancialService, ClaimFinancialService>();
        services.AddScoped<IClaimPaymentService, ClaimPaymentService>();
        services.AddScoped<IClaimDocumentService, ClaimDocumentService>();

        return services;
    }
}
