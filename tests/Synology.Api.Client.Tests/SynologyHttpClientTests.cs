using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Exceptions;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fakes;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests;

public class SynologyHttpClientTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _synologyFixture;
    private readonly IApiInfo _apiInfo;

    public SynologyHttpClientTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;
        _apiInfo = _synologyFixture.ApisInfo.InfoApi;
    }

    private string ExpectedPath => _synologyFixture.BaseUrl.TrimEnd('/') + '/' + _apiInfo.Path;

    [Fact]
    public async Task GetAsync_ShouldCallCorrectUri()
    {
        // Arrange
        var expectedResponse = new BaseApiResponse
        {
            Success = true
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        ISynologyHttpClient synologyHttpclient = new SynologyHttpClient(handler.CreateHttpClient(_synologyFixture.BaseUri));

        // Act
        var result = await synologyHttpclient.GetAsync<BaseApiResponse>(_apiInfo, "apiMethod", new Dictionary<string, string?>());

        // Assert
        var request = handler.SingleRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(ExpectedPath, request.Path);
        Assert.Equivalent(expectedResponse, result);
    }

    [Fact]
    public async Task PostAsync_ShouldCallCorrectUri()
    {
        // Arrange
        var expectedResponse = new BaseApiResponse
        {
            Success = true
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        ISynologyHttpClient synologyHttpclient = new SynologyHttpClient(handler.CreateHttpClient(_synologyFixture.BaseUri));

        // Act
        var result = await synologyHttpclient.PostAsync<BaseApiResponse>(_apiInfo, "apiMethod", null);

        // Assert
        var request = handler.SingleRequest;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(ExpectedPath, request.Path);
        Assert.Equivalent(expectedResponse, result);
    }

    [Fact]
    public async Task GetAsync_HasAdditionalErrors_ShouldReturnAdditionalErrors()
    {
        // Arrange
        var errorPath = "/home/missing-folder";
        var additionalErrorCode = 408;

        var expectedResponse = new BaseApiResponse
        {
            Success = false,
            Error = new Error
            {
                Code = 1002,
                Errors = new List<Shared.Models.Errors>
                {
                    new Shared.Models.Errors
                    {
                        Code = additionalErrorCode,
                        Path = errorPath
                    }
                }
            }
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        ISynologyHttpClient synologyHttpclient = new SynologyHttpClient(handler.CreateHttpClient(_synologyFixture.BaseUri));

        // Act
        var synologyApiException = await Assert.ThrowsAsync<SynologyApiException>(() => synologyHttpclient.GetAsync<BaseApiResponse>(_apiInfo, "apiMethod", new Dictionary<string, string?>()));

        // Assert
        Assert.Equal(ExpectedPath, handler.SingleRequest.Path);
        Assert.NotEmpty(synologyApiException.Data);
    }
}
