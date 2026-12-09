using Synology.Api.Client.Integration.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Integration.Tests;

public class AuthApiTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _fixture;

    public AuthApiTests(SynologyFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task AuthApi_Login_Success()
    {
        // arrange && act
        var loginResult = await _fixture.Client.AuthApi().LoginAsync(
            _fixture.Username,
            _fixture.Password,
            _fixture.OtpCode
        );

        // assert
        Assert.False(string.IsNullOrWhiteSpace(loginResult.Sid));
    }

    [Fact]
    public async Task AuthApi_LoginAndLogout_Success()
    {
        // arrange && act
        var loginResult = await _fixture.Client.AuthApi().LoginAsync(
            _fixture.Username,
            _fixture.Password,
            _fixture.OtpCode
        );

        var logoutResult = await _fixture.Client.AuthApi().LogoutAsync(loginResult.Sid);

        // assert
        Assert.False(string.IsNullOrWhiteSpace(loginResult.Sid));

        Assert.True(logoutResult.Success);
    }
}