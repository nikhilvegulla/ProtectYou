using AutoMapper;
using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Models;

namespace ProtectYou.Infrastructure.Mapping;

/// <summary>
/// Maps Core entities to database rows and back, and database rows to read-only Application DTOs.
/// Enums are stored as their SMALLINT values.
/// </summary>
public sealed class DatabaseMappingProfile : Profile
{
    public DatabaseMappingProfile()
    {
        CreateMap<User, DbUser>()
            .ForMember(dest => dest.UserType, opt => opt.MapFrom(src => (short)src.UserType));
        CreateMap<DbUser, User>()
            .ForMember(dest => dest.UserType, opt => opt.MapFrom(src => (UserType)src.UserType));

        CreateMap<Policy, DbPolicy>()
            .ForMember(dest => dest.PolicyStatus, opt => opt.MapFrom(src => (short)src.PolicyStatus));
        CreateMap<DbPolicy, Policy>()
            .ForMember(dest => dest.PolicyStatus, opt => opt.MapFrom(src => (PolicyStatus)src.PolicyStatus));

        CreateMap<Claim, DbClaim>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => (short)src.Status));
        CreateMap<DbClaim, Claim>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => (ClaimStatus)src.Status));

        CreateMap<DbClaimListItem, ClaimListItem>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => (ClaimStatus)src.Status));

        CreateMap<ClaimHistory, DbClaimHistory>()
            .ForMember(dest => dest.FieldName, opt => opt.MapFrom(src => (short)src.FieldName));
        CreateMap<DbClaimHistory, ClaimHistory>()
            .ForMember(dest => dest.FieldName, opt => opt.MapFrom(src => (ClaimHistoryField)src.FieldName));

        CreateMap<ClaimPayment, DbClaimPayment>()
            .ForMember(dest => dest.PaymentStatus, opt => opt.MapFrom(src => (short)src.PaymentStatus));
        CreateMap<DbClaimPayment, ClaimPayment>()
            .ForMember(dest => dest.PaymentStatus, opt => opt.MapFrom(src => (PaymentStatus)src.PaymentStatus));

        CreateMap<ClaimPaymentIdempotency, DbClaimPaymentIdempotency>();
        CreateMap<DbClaimPaymentIdempotency, ClaimPaymentIdempotency>();

        CreateMap<Document, DbDocument>();
        CreateMap<DbDocument, Document>();
    }
}
