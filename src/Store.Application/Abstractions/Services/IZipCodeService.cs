namespace Store.Application.Abstractions.Services;

public interface IZipCodeService
{
    Task<ZipCodeLookupResult?> LookupAsync(string zipCode, CancellationToken cancellationToken);
}

public sealed record ZipCodeLookupResult(
    string ZipCode,
    string Street,
    string Neighborhood,
    string City,
    string State,
    string Country);
