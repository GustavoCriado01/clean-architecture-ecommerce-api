using Store.Domain.Exceptions;
using Store.Domain.Reviews;

namespace Store.UnitTests.Domain.Reviews;

public sealed class ProductReviewTests
{
    private static readonly DateTime Now = new(2026, 6, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly Guid Customer = Guid.NewGuid();

    private static ProductReview New(int rating = 5, string comment = "Ótimo") =>
        new(Product, Customer, "Maria", rating, comment, Now);

    [Fact]
    public void New_StoresValues()
    {
        var r = New(4, "  Bom produto ");
        r.Rating.Should().Be(4);
        r.Comment.Should().Be("Bom produto");
        r.CustomerName.Should().Be("Maria");
        r.AdminLoved.Should().BeFalse();
        r.AdminResolved.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void New_InvalidRating_Throws(int rating)
    {
        var act = () => New(rating);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void New_EmptyComment_Throws()
    {
        var act = () => New(5, "   ");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EditByCustomer_UpdatesRatingAndComment()
    {
        var r = New();
        r.EditByCustomer(2, "Mudei de ideia", Now.AddDays(1));
        r.Rating.Should().Be(2);
        r.Comment.Should().Be("Mudei de ideia");
    }

    [Fact]
    public void SetAdminReply_SetsAndClears()
    {
        var r = New();
        r.SetAdminReply("Obrigado!", Now);
        r.AdminReply.Should().Be("Obrigado!");
        r.AdminReplyAt.Should().Be(Now);

        r.SetAdminReply(null, Now);
        r.AdminReply.Should().BeNull();
        r.AdminReplyAt.Should().BeNull();
    }

    [Fact]
    public void AdminFlags_Toggle()
    {
        var r = New();
        r.SetAdminLoved(true, Now);
        r.SetAdminResolved(true, Now);
        r.AdminLoved.Should().BeTrue();
        r.AdminResolved.Should().BeTrue();
    }
}
