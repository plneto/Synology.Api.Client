using Synology.Api.Client.Integration.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Integration.Tests;

public class InfoApiTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _fixture;

    public InfoApiTests(SynologyFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task InfoApi_Query_Success()
    {
        // arrange && act
        var response = await _fixture.Client.InfoApi().QueryAsync();

        // assert
        Assert.NotNull(response);
    }

    [Fact]
    public void InfoApi_EnsureAllApisHaveAPathDefined_Success()
    {
        // arrange && act
        var apisInfo = _fixture.Client.ApisInfo;

        // assert
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.InfoApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.AuthApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.DownloadStationTaskApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationCopyMoveApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationCreateFolderApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationExtractApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationListApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationUploadApi.Path));
        Assert.False(string.IsNullOrWhiteSpace(apisInfo.FileStationSearchApi.Path));
    }
}