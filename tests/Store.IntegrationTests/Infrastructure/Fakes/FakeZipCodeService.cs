using Store.Application.Abstractions.Services;

namespace Store.IntegrationTests.Infrastructure.Fakes;

public sealed class FakeZipCodeService : IZipCodeService
{
    public Task<ZipCodeLookupResult?> LookupAsync(string zipCode, CancellationToken cancellationToken)
    {
        var normalized = zipCode?.Trim();
        if (normalized == "01000-000")
            return Task.FromResult<ZipCodeLookupResult?>(new ZipCodeLookupResult(
                ZipCode: "01000-000",
                Street: "Praça da Sé",
                Neighborhood: "Sé",
                City: "São Paulo",
                State: "SP",
                Country: "Brasil"));

        return Task.FromResult<ZipCodeLookupResult?>(null);
    }
}
