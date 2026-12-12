using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using PrRadar.Api.Users;

namespace PrRadar.Tests.Users;

public sealed class GitHubTokenProtectorTests
{
    private const string Token = "gho_example_token_value";

    [Fact]
    public void Round_trips_a_token_without_storing_it_in_plain_text()
    {
        var protector = CreateProtector(new EphemeralDataProtectionProvider());

        var stored = protector.Protect(Token);

        Assert.DoesNotContain(Token, stored);
        Assert.Equal(Token, protector.Unprotect(stored));
    }

    [Fact]
    public void Returns_null_when_the_stored_value_was_tampered_with()
    {
        var protector = CreateProtector(new EphemeralDataProtectionProvider());
        var stored = protector.Protect(Token);
        var tampered = (stored[0] == 'A' ? "B" : "A") + stored[1..];

        Assert.Null(protector.Unprotect(tampered));
    }

    [Fact]
    public void Returns_null_when_the_keys_are_different()
    {
        var stored = CreateProtector(new EphemeralDataProtectionProvider()).Protect(Token);

        Assert.Null(CreateProtector(new EphemeralDataProtectionProvider()).Unprotect(stored));
    }

    [Fact]
    public void Returns_null_for_an_empty_stored_value()
    {
        Assert.Null(CreateProtector(new EphemeralDataProtectionProvider()).Unprotect(string.Empty));
    }

    private static GitHubTokenProtector CreateProtector(IDataProtectionProvider provider) =>
        new(provider, NullLogger<GitHubTokenProtector>.Instance);
}
