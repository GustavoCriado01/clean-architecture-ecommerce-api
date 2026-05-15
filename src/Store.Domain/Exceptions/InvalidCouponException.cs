namespace Store.Domain.Exceptions;

public sealed class InvalidCouponException : DomainException
{
    public InvalidCouponException(string message) : base(message)
    {
    }
}
