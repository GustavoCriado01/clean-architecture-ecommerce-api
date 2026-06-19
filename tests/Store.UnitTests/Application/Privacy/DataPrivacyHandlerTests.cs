using FluentValidation;
using NSubstitute;
using Store.Application.Common;
using Store.Application.Privacy.Commands;
using Store.Domain.Customers;
using Store.Domain.Privacy;
using Store.Domain.ValueObjects;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Privacy;

public sealed class DataPrivacyHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    private Guid _customerId = Guid.NewGuid();

    public DataPrivacyHandlerTests()
    {
        // Default: o ator autenticado é o cliente _customerId (sobrescrito quando há cliente real).
        _host.CurrentUser.UserId.Returns(_customerId);
    }

    public void Dispose() => _host.Dispose();

    private Customer SeedCustomer()
    {
        var c = new Customer("João da Silva", new Email("joao@example.com"), "11999998888", ApplicationTestHost.FixedUtcNow);
        c.SetPasswordHash("hashed:senha");
        _customerId = c.Id;
        _host.CurrentUser.UserId.Returns(c.Id);
        _host.Customers.GetByIdAsync(c.Id, Arg.Any<CancellationToken>()).Returns(c);
        return c;
    }

    [Fact]
    public async Task RequestDeletion_WrongPhrase_Throws()
    {
        SeedCustomer();
        var handler = _host.CommandHandler<RequestAccountDeletionCommand, Guid>();

        var act = () => handler.HandleAsync(new RequestAccountDeletionCommand("apagar"), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.ConfirmationRequired);
        _host.DataPrivacyRequests.DidNotReceive().Add(Arg.Any<DataPrivacyRequest>());
    }

    [Fact]
    public async Task RequestDeletion_CorrectPhrase_CreatesRequestAndMarksCustomer()
    {
        var customer = SeedCustomer();
        _host.DataPrivacyRequests.GetPendingByCustomerAsync(_customerId, Arg.Any<CancellationToken>())
            .Returns((DataPrivacyRequest?)null);

        var handler = _host.CommandHandler<RequestAccountDeletionCommand, Guid>();
        await handler.HandleAsync(new RequestAccountDeletionCommand("EXCLUIR MINHA CONTA"), default);

        _host.DataPrivacyRequests.Received(1).Add(Arg.Any<DataPrivacyRequest>());
        customer.DeletionRequestedAt.Should().NotBeNull();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestDeletion_WhenPendingExists_ReturnsExistingAndDoesNotDuplicate()
    {
        SeedCustomer();
        var existing = DataPrivacyRequest.Open(
            _customerId, DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", ApplicationTestHost.FixedUtcNow);
        _host.DataPrivacyRequests.GetPendingByCustomerAsync(_customerId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = _host.CommandHandler<RequestAccountDeletionCommand, Guid>();
        var id = await handler.HandleAsync(new RequestAccountDeletionCommand("EXCLUIR MINHA CONTA"), default);

        id.Should().Be(existing.Id);
        _host.DataPrivacyRequests.DidNotReceive().Add(Arg.Any<DataPrivacyRequest>());
    }

    [Fact]
    public async Task CancelDeletion_NoPending_Throws()
    {
        _host.DataPrivacyRequests.GetPendingByCustomerAsync(_customerId, Arg.Any<CancellationToken>())
            .Returns((DataPrivacyRequest?)null);

        var handler = _host.CommandHandler<CancelAccountDeletionRequestCommand>();
        var act = () => handler.HandleAsync(new CancelAccountDeletionRequestCommand(), default);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task UpdateMarketingConsent_TogglesFlag()
    {
        var customer = SeedCustomer();
        var handler = _host.CommandHandler<UpdateMarketingConsentCommand>();

        await handler.HandleAsync(new UpdateMarketingConsentCommand(false), default);

        customer.AcceptsMarketingEmails.Should().BeFalse();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveRequest_AnonymizesCustomerAndCompletes()
    {
        var customer = SeedCustomer();
        var adminId = Guid.NewGuid();
        _host.CurrentUser.UserId.Returns(adminId); // ator agora é admin
        var request = DataPrivacyRequest.Open(
            _customerId, DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", ApplicationTestHost.FixedUtcNow);
        _host.DataPrivacyRequests.GetByIdAsync(request.Id, Arg.Any<CancellationToken>()).Returns(request);

        var handler = _host.CommandHandler<ApproveDataPrivacyRequestCommand>();
        await handler.HandleAsync(new ApproveDataPrivacyRequestCommand(request.Id), default);

        customer.IsAnonymized.Should().BeTrue();
        request.Status.Should().Be(DataPrivacyRequestStatus.Completed);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RejectRequest_WithoutReason_FailsValidation()
    {
        var adminId = Guid.NewGuid();
        _host.CurrentUser.UserId.Returns(adminId);
        var request = DataPrivacyRequest.Open(
            _customerId, DataPrivacyRequestType.AccountDeletion, "João", "joao@example.com", ApplicationTestHost.FixedUtcNow);
        _host.DataPrivacyRequests.GetByIdAsync(request.Id, Arg.Any<CancellationToken>()).Returns(request);

        var handler = _host.CommandHandler<RejectDataPrivacyRequestCommand>();
        var act = () => handler.HandleAsync(new RejectDataPrivacyRequestCommand(request.Id, "  "), default);

        await act.Should().ThrowAsync<ValidationException>();
        request.Status.Should().Be(DataPrivacyRequestStatus.Pending);
    }
}
