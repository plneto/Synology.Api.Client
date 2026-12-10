using System.Text;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.FileStation.Upload;
using Synology.Api.Client.Session;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fakes;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests.Contract;

/// <summary>
/// Regression tests for the requests sent to DSM: query string encoding (HttpUtility) and the
/// multipart upload format DSM is picky about. These guard against HTTP stack or dependency
/// upgrades that change encoding or header formatting.
/// </summary>
public class RequestFormattingTests : IClassFixture<SynologyFixture>
{
    private const string SuccessJson = """{"data":{"blSkip":false,"file":"f","pid":1,"progress":100},"success":true}""";

    private readonly SynologyFixture _synologyFixture;
    private readonly FakeHttpMessageHandler _handler = FakeHttpMessageHandler.RespondingWithJson(SuccessJson);

    public RequestFormattingTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;
    }

    private SynologyHttpClient CreateClient()
    {
        return new SynologyHttpClient(_handler.CreateHttpClient(_synologyFixture.BaseUri));
    }

    [Fact]
    public async Task Get_SendsApiVersionMethodSessionAndSid()
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.List", "entry.cgi", 2, "FileStation");

        await CreateClient().GetAsync<BaseApiResponse>(apiInfo, "list", new Dictionary<string, string?>
        {
            ["folder_path"] = "/home"
        }, new SynologySession("my-sid"));

        var request = _handler.SingleRequest;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("http://dsm-url.com/webapi/entry.cgi", request.Path);
        Assert.Equivalent(new Dictionary<string, string>
        {
            ["api"] = "SYNO.FileStation.List",
            ["version"] = "2",
            ["method"] = "list",
            ["folder_path"] = "/home",
            ["session"] = "FileStation",
            ["_sid"] = "my-sid"
        }, request.Query, strict: true);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("with space")]
    [InlineData("a&b=c+d")]
    [InlineData("/home/Fotos été/文件 #1?.txt")]
    [InlineData("100% \"quoted\" 'single' <tag>")]
    [InlineData("""["/home/a b","/home/c&d"]""")]
    public async Task Get_EncodesSpecialCharactersSoTheServerReadsTheSameValue(string value)
    {
        await CreateClient().GetAsync<BaseApiResponse>(_synologyFixture.ApisInfo.InfoApi, "query",
            new Dictionary<string, string?> { ["value"] = value });

        var request = _handler.SingleRequest;
        Assert.DoesNotContain(" ", request.Uri.Query);
        Assert.DoesNotContain("#", request.Uri.Query);
        Assert.Equal(value, request.Query["value"]);
    }

    [Fact]
    public async Task Post_SendsSidInQueryString()
    {
        await CreateClient().PostAsync<BaseApiResponse>(_synologyFixture.ApisInfo.InfoApi, "m",
            new StringContent("x"), new SynologySession("Bxk1sF3sKpJ8g1520PDN634100_-x"));

        var request = _handler.SingleRequest;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("Bxk1sF3sKpJ8g1520PDN634100_-x", request.Query["_sid"]);
    }

    [Theory]
    [InlineData("a+b/c=d")]
    [InlineData("a&b#c d")]
    public async Task Post_EncodesSidSoTheServerReadsTheSameValue(string sid)
    {
        await CreateClient().PostAsync<BaseApiResponse>(_synologyFixture.ApisInfo.InfoApi, "m",
            new StringContent("x"), new SynologySession(sid));

        var request = _handler.SingleRequest;
        Assert.Equal(sid, request.Query["_sid"]);
        Assert.Single(request.Query);
    }

    [Fact]
    public async Task UploadStream_LeavesTheCallersStreamOpen()
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.Upload", "entry.cgi", 2, "FileStation");
        var endpoint = new FileStationUploadEndpoint(CreateClient(), apiInfo, new SynologySession("sid"));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("stream body"));

        await endpoint.UploadStreamAsync(stream, "f.txt", "/home", overwrite: true);

        Assert.Contains("stream body", _handler.SingleRequest.Body);
        Assert.True(stream.CanRead, "UploadStreamAsync must not dispose the caller's stream");

        // The caller can rewind and reuse it.
        stream.Position = 0;
        Assert.Equal("stream body", new StreamReader(stream).ReadToEnd());
    }

    [Fact]
    public async Task Upload_SendsMultipartFormInTheFormatDsmAccepts()
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.Upload", "entry.cgi", 2, "FileStation");
        var endpoint = new FileStationUploadEndpoint(CreateClient(), apiInfo, new SynologySession("sid"));

        await endpoint.UploadAsync(Encoding.UTF8.GetBytes("file body"), "文件 été.txt", "/home/dest", overwrite: true);

        var request = _handler.SingleRequest;
        var contentType = request.ContentType!;
        Assert.Equal("multipart/form-data", contentType.MediaType);

        // DSM rejects the request if the boundary is quoted.
        var boundary = Assert.Single(contentType.Parameters, p => p.Name == "boundary").Value!;
        Assert.False(boundary.StartsWith("\""), $"boundary must not be quoted: {boundary}");
        Assert.NotNull(request.Body);
        Assert.Contains("--" + boundary, request.Body);

        var fields = request.Parts.Where(p => !p.IsFile).ToList();
        Assert.Equal(
        [
            "form-data; name=\"api\"",
            "form-data; name=\"version\"",
            "form-data; name=\"method\"",
            "form-data; name=\"path\"",
            "form-data; name=\"overwrite\""
        ], fields.Select(p => p.Disposition));

        // DSM rejects form fields that have a Content-Type header.
        Assert.All(fields, p => Assert.Null(p.ContentType));

        Assert.Contains("SYNO.FileStation.Upload", request.Body);
        Assert.Contains("upload", request.Body);
        Assert.Contains("/home/dest", request.Body);
        Assert.Contains("file body", request.Body);

        // Overwrite is "true"/"false" for API version < 3.
        Assert.Matches("name=\"overwrite\"\\s+true", request.Body);

        var filePart = Assert.Single(request.Parts, p => p.IsFile);
        Assert.Contains("filename*=UTF-8''" + Uri.EscapeDataString("文件 été.txt"), filePart.Disposition);
    }

    [Theory]
    [InlineData(true, "overwrite")]
    [InlineData(false, "skip")]
    public async Task Upload_ApiVersion3_SendsOverwriteOrSkip(bool overwrite, string expected)
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.Upload", "entry.cgi", 3, "FileStation");
        var endpoint = new FileStationUploadEndpoint(CreateClient(), apiInfo, new SynologySession("sid"));

        await endpoint.UploadAsync([1, 2, 3], "f.bin", "/home", overwrite);

        var body = _handler.SingleRequest.Body;
        Assert.NotNull(body);
        Assert.Matches("name=\"overwrite\"\\s+" + expected, body);
    }
}
