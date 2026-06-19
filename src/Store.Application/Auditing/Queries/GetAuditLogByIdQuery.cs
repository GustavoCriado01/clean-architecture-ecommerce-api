using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Auditing.Dtos;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Auditing.Queries;

public sealed record GetAuditLogByIdQuery(Guid Id) : IQuery<AdminAuditLogDto>;

internal sealed class GetAuditLogByIdQueryHandler : IQueryHandler<GetAuditLogByIdQuery, AdminAuditLogDto>
{
    private readonly IAdminAuditLogRepository _repository;

    public GetAuditLogByIdQueryHandler(IAdminAuditLogRepository repository)
    {
        _repository = repository;
    }

    public async Task<AdminAuditLogDto> HandleAsync(GetAuditLogByIdQuery query, CancellationToken cancellationToken)
    {
        var log = await _repository.GetByIdAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminAuditLog), query.Id);
        return AdminAuditLogMapping.ToDetail(log);
    }
}
