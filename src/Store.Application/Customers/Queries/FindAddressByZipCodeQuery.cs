using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Customers.Dtos;

namespace Store.Application.Customers.Queries;

public sealed record FindAddressByZipCodeQuery(string ZipCode) : IQuery<AddressDto>;

internal sealed class FindAddressByZipCodeQueryValidator : AbstractValidator<FindAddressByZipCodeQuery>
{
    public FindAddressByZipCodeQueryValidator()
    {
        RuleFor(x => x.ZipCode).NotEmpty().MaximumLength(20);
    }
}

internal sealed class FindAddressByZipCodeQueryHandler : IQueryHandler<FindAddressByZipCodeQuery, AddressDto>
{
    private readonly IZipCodeService _zipCodes;
    private readonly IValidator<FindAddressByZipCodeQuery> _validator;

    public FindAddressByZipCodeQueryHandler(
        IZipCodeService zipCodes,
        IValidator<FindAddressByZipCodeQuery> validator)
    {
        _zipCodes = zipCodes;
        _validator = validator;
    }

    public async Task<AddressDto> HandleAsync(FindAddressByZipCodeQuery query, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var lookup = await _zipCodes.LookupAsync(query.ZipCode, cancellationToken)
            ?? throw new NotFoundException("ZipCode", query.ZipCode);

        return new AddressDto(
            Street: lookup.Street,
            Number: string.Empty,
            Complement: null,
            Neighborhood: lookup.Neighborhood,
            City: lookup.City,
            State: lookup.State,
            ZipCode: lookup.ZipCode,
            Country: lookup.Country);
    }
}
