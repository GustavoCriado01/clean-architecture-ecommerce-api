using Store.Domain.Categories;
using Store.Domain.Exceptions;

namespace Store.UnitTests.Domain.Categories;

public class CategoryTests
{
    [Fact]
    public void Constructor_Valid_BuildsActive()
    {
        var c = new Category("Eletrônicos", "eletronicos");
        c.Name.Should().Be("Eletrônicos");
        c.Slug.Should().Be("eletronicos");
        c.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Constructor_NormalizesSlugToLower()
    {
        new Category("Eletrônicos", "ELETRONICOS").Slug.Should().Be("eletronicos");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a")]
    public void Constructor_InvalidName_Throws(string name)
    {
        var act = () => new Category(name, "slug");
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("with space")]
    [InlineData("special@chars")]
    [InlineData("-leading")]
    [InlineData("trailing-")]
    [InlineData("double--dash")]
    [InlineData("a")]
    public void Constructor_InvalidSlug_Throws(string slug)
    {
        var act = () => new Category("Categoria", slug);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Activate_Deactivate_TogglesFlag()
    {
        var c = new Category("Cat", "cat");
        c.Deactivate();
        c.IsActive.Should().BeFalse();
        c.Activate();
        c.IsActive.Should().BeTrue();
    }
}
