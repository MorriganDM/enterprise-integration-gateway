using Gateway.Domain.Orders;
using Xunit;

namespace Gateway.UnitTests;

public sealed class ExternalOrderIdTests
{
    [Theory]
    [InlineData(" so-1001 ", "SO-1001")]
    [InlineData("so-1001", "SO-1001")]
    [InlineData("A-9", "A-9")]
    public void Create_trims_and_canonicalizes_ascii_id(string input, string expected)
    {
        var id = ExternalOrderId.Create(input);

        Assert.Equal(expected, id.Value);
    }

    [Fact]
    public void Equality_uses_the_canonical_ordinal_value()
    {
        var lowerCase = ExternalOrderId.Create(" so-1001 ");
        var canonical = ExternalOrderId.Create("SO-1001");

        Assert.Equal(canonical, lowerCase);
        Assert.Equal(0, canonical.CompareTo(lowerCase));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("SO_1001")]
    [InlineData("SO/1001")]
    [InlineData("SÖ-1001")]
    [InlineData("SO-\n1001")]
    public void TryCreate_rejects_missing_or_non_ascii_identifier_values(string? input)
    {
        var created = ExternalOrderId.TryCreate(input, out var id);

        Assert.False(created);
        Assert.Null(id);
    }

    [Fact]
    public void TryCreate_rejects_values_longer_than_50_characters()
    {
        var created = ExternalOrderId.TryCreate(new string('A', 51), out var id);

        Assert.False(created);
        Assert.Null(id);
    }

    [Fact]
    public void Create_accepts_a_50_character_identifier()
    {
        var value = new string('a', ExternalOrderId.MaximumLength);

        var id = ExternalOrderId.Create(value);

        Assert.Equal(new string('A', ExternalOrderId.MaximumLength), id.Value);
    }
}
