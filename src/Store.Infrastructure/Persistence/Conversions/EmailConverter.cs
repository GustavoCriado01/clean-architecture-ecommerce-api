using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Conversions;

internal sealed class EmailConverter : ValueConverter<Email, string>
{
    public EmailConverter() : base(
        email => email.Value,
        value => new Email(value))
    {
    }
}
