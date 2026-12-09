using System.Net;
using System.Text;
using RichardSzalay.MockHttp;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.FileStation.Upload;
using Synology.Api.Client.Session;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests.Contract;

/// <summary>
/// Regression tests for the requests sent to DSM: query string encoding (HttpUtility) and the
/// multipart upload format DSM is picky about. These guard against HTTP stack or dependency
/// upgrades that change encoding or header formatting.
/// </summary>
public class RequestFormattingTests : IClassFixture<SynologyFixture>, IDisposable
{
    private const string SuccessJson = """{"data":{"blSkip":false,"file":"f","pid":1,"progress":100},"success":true}""";

    private readonly SynologyFixture _synologyFixture;
    private readonly MockHttpMessageHandler _mockHttp = new();

    private HttpRequestMessage? _request;
    private string? _requestBody;
    private List<(string Disposition, string? ContentType, bool IsFile)> _multipartParts = [];

    public RequestFormattingTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;

        // Capture the request (and its body, while the content is still alive) and answer with success.
        _mockHttp.When("*").Respond(async request =>
        {
            _request = request;
            _requestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync();

            // The library disposes the content once the request completes, so record the parts now.
            if (request.Content is MultipartFormDataContent multipart)
            {
                _multipartParts = multipart
                    .Select(part => (
                        string.Join(";", part.Headers.GetValues("Content-Disposition")),
                        part.Headers.ContentType?.ToString(),
                        part is StreamContent))
                    .ToList();
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(SuccessJson, Encoding.UTF8, "application/json")
            };
        });
    }

    public void Dispose()
    {
        _mockHttp.Dispose();
    }

    private SynologyHttpClient CreateClient()
    {
        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = _synologyFixture.BaseUri;
        httpClient.Timeout = TimeSpan.FromSeconds(10); // fail fast instead of hanging for the 100 s default
        return new SynologyHttpClient(httpClient);
    }

    /// <summary>Parses a query string the way a server does (form encoding: '+' is a space).</summary>
    private static Dictionary<string, string> ParseQuery(Uri uri)
    {
        return uri.Query.TrimStart('?')
            .Split(['&'], StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split(['='], 2))
            .ToDictionary(
                parts => Uri.UnescapeDataString(parts[0].Replace('+', ' ')),
                parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "");
    }

    [Fact]
    public async Task Get_SendsApiVersionMethodSessionAndSid()
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.List", "entry.cgi", 2, "FileStation");

        await CreateClient().GetAsync<BaseApiResponse>(apiInfo, "list", new Dictionary<string, string?>
        {
            ["folder_path"] = "/home"
        }, new SynologySession("my-sid"));

        Assert.Equal(HttpMethod.Get, _request!.Method);
        Assert.Equal("http://dsm-url.com/webapi/entry.cgi", _request.RequestUri!.GetLeftPart(UriPartial.Path));
        Assert.Equivalent(new Dictionary<string, string>
        {
            ["api"] = "SYNO.FileStation.List",
            ["version"] = "2",
            ["method"] = "list",
            ["folder_path"] = "/home",
            ["session"] = "FileStation",
            ["_sid"] = "my-sid"
        }, ParseQuery(_request.RequestUri), strict: true);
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

        var query = _request!.RequestUri!.Query;
        Assert.DoesNotContain(" ", query);
        Assert.DoesNotContain("#", query);
        Assert.Equal(value, ParseQuery(_request.RequestUri)["value"]);
    }

    [Fact]
    public async Task Post_SendsSidInQueryString()
    {
        await CreateClient().PostAsync<BaseApiResponse>(_synologyFixture.ApisInfo.InfoApi, "m",
            new StringContent("x"), new SynologySession("Bxk1sF3sKpJ8g1520PDN634100_-x"));

        Assert.Equal(HttpMethod.Post, _request!.Method);
        Assert.Equal("Bxk1sF3sKpJ8g1520PDN634100_-x", ParseQuery(_request.RequestUri!)["_sid"]);
    }

    [Fact]
    public async Task Upload_SendsMultipartFormInTheFormatDsmAccepts()
    {
        var apiInfo = new ApiInfo("SYNO.FileStation.Upload", "entry.cgi", 2, "FileStation");
        var endpoint = new FileStationUploadEndpoint(CreateClient(), apiInfo, new SynologySession("sid"));

        await endpoint.UploadAsync(Encoding.UTF8.GetBytes("file body"), "文件 été.txt", "/home/dest", overwrite: true);

        var contentType = _request!.Content!.Headers.ContentType!;
        Assert.Equal("multipart/form-data", contentType.MediaType);

        // DSM rejects the request if the boundary is quoted.
        var boundary = Assert.Single(contentType.Parameters, p => p.Name == "boundary").Value!;
        Assert.False(boundary.StartsWith("\""), $"boundary must not be quoted: {boundary}");
        Assert.NotNull(_requestBody);
        Assert.Contains("--" + boundary, _requestBody);

        var fields = _multipartParts.Where(p => !p.IsFile).ToList();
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

        Assert.Contains("SYNO.FileStation.Upload", _requestBody);
        Assert.Contains("upload", _requestBody);
        Assert.Contains("/home/dest", _requestBody);
        Assert.Contains("file body", _requestBody);

        // Overwrite is "true"/"false" for API version < 3.
        Assert.Matches("name=\"overwrite\"\\s+true", _requestBody);

        var filePart = Assert.Single(_multipartParts, p => p.IsFile);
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

        Assert.NotNull(_requestBody);
        Assert.Matches("name=\"overwrite\"\\s+" + expected, _requestBody);
    }
}
