using SddWiki.Domain.Accounts;

namespace SddWiki.Domain.Tests.Accounts;

public sealed class PasswordPolicyTests
{
    [Theory]
    [InlineData("correct horse battery")]
    [InlineData("Zażółć gęślą jaźń 2026")]
    [InlineData("kawa42")]
    public void Good_passwords_pass(string password) => Assert.Empty(new PasswordPolicy().Check(password, "priya", "/p"));

    [Fact]
    public void The_minimum_length_comes_from_the_installation()
    {
        var strict = new PasswordPolicy(12);

        Assert.Equal(PasswordPolicy.DefaultMinLength, new PasswordPolicy().MinLength);
        Assert.Equal("password.too_short", strict.Check("kawa42", "priya", "/p").Single().Code);
        Assert.Equal("Use at least 12 characters.", strict.Check("kawa42", "priya", "/p").Single().Detail);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(73)]
    public void A_minimum_length_outside_4_to_72_is_refused(int minLength) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordPolicy(minLength));

    [Theory]
    [InlineData("Password1234")]
    [InlineData("qwerty")]
    [InlineData("123456")]
    public void Common_password_is_refused(string password) =>
        Assert.Equal("password.too_common", new PasswordPolicy().Check(password, "priya", "/p").Single().Code);

    [Fact]
    public void Password_longer_than_bcrypt_reads_is_refused() =>
        // 40 Polish letters are 80 bytes in UTF-8: bcrypt would ignore the end
        Assert.Equal("password.too_long", new PasswordPolicy().Check(new string('ż', 40), "priya", "/p").Single().Code);

    [Fact]
    public void Temporary_password_has_four_readable_groups()
    {
        var password = TemporaryPassword.Generate();

        Assert.Matches("^[a-km-np-zA-HJ-NP-Z2-9]{4}(-[a-km-np-zA-HJ-NP-Z2-9]{4}){3}$", password);
        Assert.NotEqual(password, TemporaryPassword.Generate());
    }
}
