using UptimeX.Application.Auth;

namespace UptimeX.Application.Tests.Auth;

public sealed class OpaqueTokenTests
{
    [Fact]
    public void Generate_ReturnsUrlSafeTokensWith256Bits()
    {
        var token = OpaqueToken.Generate();

        Assert.Equal(43, token.Length);
        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.DoesNotContain('=', token);
    }

    [Fact]
    public void Generate_ReturnsDifferentTokensEachTime()
    {
        var tokens = Enumerable.Range(0, 50).Select(_ => OpaqueToken.Generate()).ToHashSet();

        Assert.Equal(50, tokens.Count);
    }

    [Fact]
    public void Hash_IsDeterministicSha256HexAndDiffersFromToken()
    {
        var token = OpaqueToken.Generate();

        var first = OpaqueToken.Hash(token);
        var second = OpaqueToken.Hash(token);

        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
        Assert.NotEqual(token, first);
        Assert.Matches("^[0-9a-f]{64}$", first);
    }
}
