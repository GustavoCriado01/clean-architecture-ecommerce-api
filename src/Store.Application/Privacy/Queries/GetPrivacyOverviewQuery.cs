using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Privacy.Dtos;
using Store.Domain.Customers;

namespace Store.Application.Privacy.Queries;

/// <summary>Visão de privacidade do cliente autenticado (consentimentos + última solicitação).</summary>
public sealed record GetPrivacyOverviewQuery() : IQuery<PrivacyOverviewDto>;

internal sealed class GetPrivacyOverviewQueryHandler : IQueryHandler<GetPrivacyOverviewQuery, PrivacyOverviewDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly ICustomerRepository _customers;
    private readonly IDataPrivacyRequestRepository _requests;

    public GetPrivacyOverviewQueryHandler(
        ICurrentUserService currentUser,
        ICustomerRepository customers,
        IDataPrivacyRequestRepository requests)
    {
        _currentUser = currentUser;
        _customers = customers;
        _requests = requests;
    }

    public async Task<PrivacyOverviewDto> HandleAsync(GetPrivacyOverviewQuery query, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var customer = await _customers.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), userId);

        var latest = await _requests.GetLatestByCustomerAsync(userId, cancellationToken);
        var latestDto = latest is null
            ? null
            : new PrivacyRequestSummaryDto(
                latest.Id,
                latest.Type.ToString(),
                latest.Status.ToString(),
                latest.RequestedAt,
                latest.ProcessedAt,
                latest.RejectionReason);

        return new PrivacyOverviewDto(
            customer.AcceptsMarketingEmails,
            customer.MarketingConsentAcceptedAt,
            customer.TermsAcceptedAt,
            customer.TermsVersion,
            customer.PrivacyPolicyAcceptedAt,
            customer.PrivacyPolicyVersion,
            customer.IsAnonymized,
            customer.DeletionRequestedAt,
            latestDto);
    }
}
