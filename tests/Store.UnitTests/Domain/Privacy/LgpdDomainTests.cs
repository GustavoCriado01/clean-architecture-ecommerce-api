using Store.Domain.Customers;
using Store.Domain.Exceptions;
using Store.Domain.Privacy;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Privacy;

public class LgpdDomainTests
{
    private static readonly DateTime Now = new(2026, 6, 18, 12, 0, 0, DateTimeKind.Utc);

    private static Customer NewCustomerWithData()
    {
        var c = new Customer("João da Silva", new Email("joao@example.com"), "11999998888", Now);
        c.SetPasswordHash("hashed:senha");
        c.SetFiscalProfile("12345678901", CustomerType.Individual);
        c.AddAddress(new Address("Rua A", "100", null, "Centro", "São Paulo", "SP", "01000000", "Brasil"), true);
        return c;
    }

    [Fact]
    public void Anonymize_MasksPersonalData_RevokesMarketing_RemovesAddresses_BlocksLogin()
    {
        var c = NewCustomerWithData();

        c.Anonymize("Solicitação LGPD aprovada", Now);

        c.IsAnonymized.Should().BeTrue();
        c.AnonymizedAt.Should().Be(Now);
        c.CanLogin.Should().BeFalse();
        c.Name.Should().Be("Cliente Anonimizado");
        c.Email.Value.Should().Contain("@anonymous.local");
        c.Document.Should().BeNull();
        c.Type.Should().BeNull();
        c.HasPassword.Should().BeFalse();
        c.PasswordResetCode.Should().BeNull();
        c.AcceptsMarketingEmails.Should().BeFalse();
        c.Addresses.Should().BeEmpty();
    }

    [Fact]
    public void Anonymize_IsIdempotent()
    {
        var c = NewCustomerWithData();
        c.Anonymize("primeira", Now);
        var emailAfterFirst = c.Email.Value;

        c.Anonymize("segunda", Now.AddMinutes(5)); // não deve reescrever nada

        c.Email.Value.Should().Be(emailAfterFirst);
        c.AnonymizedAt.Should().Be(Now); // mantém o primeiro timestamp
    }

    [Fact]
    public void RecordSignupConsents_SetsTermsPrivacyAndMarketing()
    {
        var c = new Customer("Ana", new Email("ana@example.com"), "11999998888", Now);

        c.RecordSignupConsents("1.0", "1.0", acceptsMarketing: true, Now);

        c.TermsAcceptedAt.Should().Be(Now);
        c.TermsVersion.Should().Be("1.0");
        c.PrivacyPolicyAcceptedAt.Should().Be(Now);
        c.PrivacyPolicyVersion.Should().Be("1.0");
        c.AcceptsMarketingEmails.Should().BeTrue();
        c.MarketingConsentAcceptedAt.Should().Be(Now);
    }

    [Fact]
    public void SetMarketingConsent_False_ClearsConsentTimestamp()
    {
        var c = new Customer("Ana", new Email("ana@example.com"), "11999998888", Now);
        c.SetMarketingEmailConsent(true, Now);
        c.SetMarketingEmailConsent(false, Now);

        c.AcceptsMarketingEmails.Should().BeFalse();
        c.MarketingConsentAcceptedAt.Should().BeNull();
    }

    [Fact]
    public void DataPrivacyRequest_OpenApproveComplete_Flow()
    {
        var r = DataPrivacyRequest.Open(
            Guid.NewGuid(), DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", Now);
        r.Status.Should().Be(DataPrivacyRequestStatus.Pending);

        var admin = Guid.NewGuid();
        r.Approve(admin, Now);
        r.Status.Should().Be(DataPrivacyRequestStatus.Approved);
        r.ProcessedByAdminUserId.Should().Be(admin);

        r.Complete(Now);
        r.Status.Should().Be(DataPrivacyRequestStatus.Completed);
    }

    [Fact]
    public void DataPrivacyRequest_Reject_RequiresReason()
    {
        var r = DataPrivacyRequest.Open(
            Guid.NewGuid(), DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", Now);

        var act = () => r.Reject(Guid.NewGuid(), "  ", Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void DataPrivacyRequest_CannotApproveTwice()
    {
        var r = DataPrivacyRequest.Open(
            Guid.NewGuid(), DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", Now);
        r.Approve(Guid.NewGuid(), Now);

        var act = () => r.Approve(Guid.NewGuid(), Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void DataPrivacyRequest_CancelOnlyWhenPending()
    {
        var r = DataPrivacyRequest.Open(
            Guid.NewGuid(), DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", Now);
        r.Reject(Guid.NewGuid(), "fora de política", Now);

        var act = () => r.Cancel(Now);
        act.Should().Throw<DomainException>();
    }
}
