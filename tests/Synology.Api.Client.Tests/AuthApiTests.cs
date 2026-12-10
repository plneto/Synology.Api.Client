using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.Auth;
using Synology.Api.Client.Apis.Auth.Models;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fakes;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests;

public class AuthApiTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _synologyFixture;
    private readonly IApiInfo _apiInfo;
    private readonly Uri _baseUriWithApiPath;

    public AuthApiTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;
        _apiInfo = _synologyFixture.ApisInfo.AuthApi;

        _baseUriWithApiPath = _synologyFixture.GetBaseUriWithPath(_apiInfo.Path);
    }

    #region helper methods

    private IAuthApi GetAuthApi(FakeHttpMessageHandler handler)
    {
        var synologyHttpClient = new SynologyHttpClient(handler.CreateHttpClient(_synologyFixture.BaseUri));
        return new AuthApi(synologyHttpClient, _apiInfo);
    }

    private IAuthApi GetAuthApi()
    {
        return GetAuthApi(FakeHttpMessageHandler.RespondingWith(new BaseApiResponse { Success = true }));
    }

    private Dictionary<string, string> ExpectedQuery(string method, Dictionary<string, string> parameters)
    {
        var query = new Dictionary<string, string>
        {
            { "api", _apiInfo.Name },
            { "version", _apiInfo.Version.ToString() },
            { "method", method }
        };

        foreach (var parameter in parameters)
        {
            query.Add(parameter.Key, parameter.Value);
        }

        if (!string.IsNullOrWhiteSpace(_apiInfo.SessionName))
        {
            query.Add("session", _apiInfo.SessionName);
        }

        return query;
    }

    #endregion

    [Fact]
    public async Task Login_ShouldCallCorrectUrl()
    {
        // Arrange
        var username = "admin";
        var password = "correct horse battery staple";
        var otpCode = "123456";

        var expectedResponse = new ApiResponse<LoginResponse>
        {
            Success = true,
            Data = new LoginResponse { IsPortalPort = false, Sid = SynologyFixture.ExampleSid }
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var authApi = GetAuthApi(handler);

        // Act
        var result = await authApi.LoginAsync(username, password, otpCode);

        // Assert
        var request = handler.SingleRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(_baseUriWithApiPath.ToString(), request.Path);
        Assert.Equivalent(ExpectedQuery("login", new Dictionary<string, string>
        {
            { "account", username },
            { "passwd", password },
            { "format", "sid" },
            { "otp_code", otpCode }
        }), request.Query, strict: true);
        Assert.Equivalent(expectedResponse.Data, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Login_UsernameIsNullOrWhitespace_ShouldThrow(string? username)
    {
        // Arrange
        var password = "correct horse battery staple";
        var otpCode = "123456";

        var authApi = GetAuthApi();

        // Act
        var actDelegate = () => authApi.LoginAsync(username!, password, otpCode);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Login_PasswordIsNullOrWhitespace_ShouldThrow(string? password)
    {
        // Arrange
        var username = "admin";
        var otpCode = "123456";

        var authApi = GetAuthApi();

        // Act
        var actDelegate = () => authApi.LoginAsync(username, password!, otpCode);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Fact]
    public async Task Logout_CallsCorrectUrl()
    {
        // Arrange
        var sid = SynologyFixture.ExampleSid;

        var expectedResponse = new BaseApiResponse
        {
            Success = true,
            Error = null
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var authApi = GetAuthApi(handler);

        // Act
        var result = await authApi.LogoutAsync(sid);

        // Assert
        var request = handler.SingleRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(_baseUriWithApiPath.ToString(), request.Path);
        Assert.Equivalent(ExpectedQuery("logout", new Dictionary<string, string>
        {
            { "_sid", sid }
        }), request.Query, strict: true);
        Assert.Equivalent(expectedResponse, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Logout_SidIsNullOrWhitespace_ShouldThrow(string? sid)
    {
        // Arrange
        var authApi = GetAuthApi();

        // Act
        var actDelegate = () => authApi.LogoutAsync(sid!);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }
}
