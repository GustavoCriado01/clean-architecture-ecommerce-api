using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using EmailValueObject = Store.Domain.ValueObjects.Email;

namespace Store.Infrastructure.Persistence.Conversions;

internal sealed class EmailConverter : ValueConverter<EmailValueObject, string>
{
    public EmailConverter() : base(
        email => email.Value,
        value => new EmailValueObject(value))
    {
    }
}
