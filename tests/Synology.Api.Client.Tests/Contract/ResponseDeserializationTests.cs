using System.Net;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.Auth.Models;
using Synology.Api.Client.Apis.DownloadStation.Task.Models;
using Synology.Api.Client.Apis.FileStation.List.Models;
using Synology.Api.Client.Apis.FileStation.Upload.Models;
using Synology.Api.Client.Apis.Info.Models;
using Synology.Api.Client.Exceptions;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fakes;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests.Contract;

/// <summary>
/// Regression tests for how DSM responses are read. Each test feeds raw JSON, shaped like what
/// DSM returns, through the real HTTP and JSON stack (System.Net.Http.Json / System.Text.Json).
/// Unlike tests that serialize the library's own models, these catch a dependency upgrade that
/// changes property-name matching, number handling or error parsing.
/// </summary>
public class ResponseDeserializationTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _synologyFixture;

    public ResponseDeserializationTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;
    }

    private Task<T> GetWithRawResponse<T>(string json, IApiInfo? apiInfo = null, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var httpClient = FakeHttpMessageHandler.RespondingWithJson(json, statusCode).CreateHttpClient(_synologyFixture.BaseUri);

        return new SynologyHttpClient(httpClient)
            .GetAsync<T>(apiInfo ?? _synologyFixture.ApisInfo.InfoApi, "method", new Dictionary<string, string?>());
    }

    [Fact]
    public async Task Login_ReadsSnakeCaseAndLowercaseProperties()
    {
        const string json = """{"data":{"did":"device-id","is_portal_port":true,"sid":"session-id-123"},"success":true}""";

        var result = await GetWithRawResponse<LoginResponse>(json, _synologyFixture.ApisInfo.AuthApi);

        Assert.Equal("session-id-123", result.Sid);
        Assert.True(result.IsPortalPort);
    }

    [Fact]
    public async Task PropertyNamesAreMatchedCaseInsensitively()
    {
        // DSM sends camelCase ("blSkip"); the model property is BlSkip with no attribute.
        const string json = """{"data":{"blSkip":true,"file":"report.pdf","pid":4242,"progress":100},"success":true}""";

        var result = await GetWithRawResponse<FileStationUploadResponse>(json);

        Assert.True(result.BlSkip);
        Assert.Equal("report.pdf", result.File);
        Assert.Equal(4242, result.Pid);
        Assert.Equal(100, result.Progress);
    }

    [Fact]
    public async Task UnknownPropertiesAreIgnored()
    {
        const string json = """{"data":{"sid":"abc","new_field_added_by_dsm":{"nested":[1,2,3]}},"success":true,"extra":1}""";

        var result = await GetWithRawResponse<LoginResponse>(json);

        Assert.Equal("abc", result.Sid);
    }

    [Fact]
    public async Task InfoQuery_ReadsDottedApiNames()
    {
        const string json = """
        {
          "data": {
            "SYNO.API.Auth": { "maxVersion": 7, "minVersion": 1, "path": "entry.cgi" },
            "SYNO.FileStation.List": { "maxVersion": 2, "minVersion": 1, "path": "entry.cgi" },
            "SYNO.DownloadStation2.Task": { "maxVersion": 2, "minVersion": 1, "path": "entry.cgi", "requestFormat": "JSON" }
          },
          "success": true
        }
        """;

        var result = await GetWithRawResponse<InfoQueryResponse>(json);

        Assert.NotNull(result.AuthApi);
        Assert.Equal("entry.cgi", result.AuthApi.Path);
        Assert.Equal(1, result.AuthApi.MinVersion);
        Assert.Equal(7, result.AuthApi.MaxVersion);
        Assert.Equal(2, result.FileStationListApi!.MaxVersion);
        Assert.Equal("entry.cgi", result.DownloadStationTaskApi!.Path);
        Assert.Null(result.FileStationUploadApi);
    }

    [Fact]
    public async Task FileList_ReadsNestedObjectsUnicodeAndDecimals()
    {
        const string json = """
        {
          "data": {
            "files": [
              {
                "isdir": false,
                "name": "Fotos été 文件.jpg",
                "path": "/home/Fotos été 文件.jpg",
                "additional": {
                  "real_path": "/volume1/homes/user/Fotos été 文件.jpg",
                  "size": 5368709120,
                  "owner": { "gid": 100, "group": "users", "uid": 1026, "user": "user" },
                  "time": { "atime": 1733700000, "crtime": 1733600000, "ctime": 1733650000, "mtime": 1733650000 }
                }
              }
            ],
            "offset": 0,
            "total": 1
          },
          "success": true
        }
        """;

        var result = await GetWithRawResponse<FileStationListResponse>(json);

        Assert.Equal(1, result.Total);
        var file = Assert.Single(result.Files);
        Assert.False(file.IsDir);
        Assert.Equal("Fotos été 文件.jpg", file.Name);
        Assert.NotNull(file.Additional);
        Assert.Equal("/volume1/homes/user/Fotos été 文件.jpg", file.Additional.RealPath);
        Assert.Equal(5368709120m, file.Additional.Size);
        Assert.Equal("user", file.Additional.Owner!.User);
        Assert.Equal(1026, file.Additional.Owner.Uid);
        Assert.Equal(1733650000m, file.Additional.Time!.Mtime);
    }

    [Fact]
    public async Task DownloadTransfer_ReadsSnakeCaseAndValuesLargerThanInt32()
    {
        const string json = """{"data":{"downloaded_pieces":1200,"size_downloaded":10737418240,"size_uploaded":5,"speed_download":2097152,"speed_upload":0},"success":true}""";

        var result = await GetWithRawResponse<DownloadStationTaskTransfer>(json);

        Assert.Equal(1200, result.DownloadedPieces);
        Assert.Equal(10737418240, result.SizeDownloaded);
        Assert.Equal(5, result.SizeUploaded);
        Assert.Equal(2097152, result.SpeedDownload);
        Assert.Equal(0, result.SpeedUpload);
    }

    [Fact]
    public async Task TaskCreate_ReadsStringArrays()
    {
        const string json = """{"data":{"list_id":[],"task_id":["dbid_1","dbid_2"]},"success":true}""";

        var result = await GetWithRawResponse<DownloadStationTaskCreateResponse>(json);

        Assert.Equal(["dbid_1", "dbid_2"], result.TaskId!);
    }

    [Fact]
    public async Task SuccessWithoutData_ReturnsBaseApiResponse()
    {
        const string json = """{"success":true}""";

        var result = await GetWithRawResponse<BaseApiResponse>(json);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task CommonError_ThrowsWithCodeAndDescription()
    {
        const string json = """{"error":{"code":119},"success":false}""";

        var exception = await Assert.ThrowsAsync<SynologyApiException>(() => GetWithRawResponse<LoginResponse>(json));

        Assert.Equal(119, exception.ErrorCode);
        Assert.Equal("SID not found", exception.ErrorDescription);
    }

    [Fact]
    public async Task AuthError_UsesAuthSpecificDescription()
    {
        const string json = """{"error":{"code":400},"success":false}""";

        var exception = await Assert.ThrowsAsync<SynologyApiException>(
            () => GetWithRawResponse<LoginResponse>(json, _synologyFixture.ApisInfo.AuthApi));

        Assert.Equal(400, exception.ErrorCode);
        Assert.Equal("No such account or incorrect password", exception.ErrorDescription);
    }

    [Fact]
    public async Task FileStationError_IncludesEachNestedErrorWithItsPath()
    {
        const string json = """
        {
          "error": {
            "code": 1002,
            "errors": [
              { "code": 408, "path": "/home/missing.txt" },
              { "code": 414, "path": "/home/exists é.txt" }
            ]
          },
          "success": false
        }
        """;

        var exception = await Assert.ThrowsAsync<SynologyApiException>(
            () => GetWithRawResponse<BaseApiResponse>(json, _synologyFixture.ApisInfo.FileStationListApi));

        Assert.Equal(1002, exception.ErrorCode);
        Assert.Equal(2, exception.Data.Count);
        Assert.Equal("/home/missing.txt", exception.Data["[408] No such file or directory"]);
        Assert.Equal("/home/exists é.txt", exception.Data["[414] File already exists"]);

        Assert.Collection(exception.Details,
            detail =>
            {
                Assert.Equal(408, detail.Code);
                Assert.Equal("No such file or directory", detail.Description);
                Assert.Equal("/home/missing.txt", detail.Path);
            },
            detail =>
            {
                Assert.Equal(414, detail.Code);
                Assert.Equal("File already exists", detail.Description);
                Assert.Equal("/home/exists é.txt", detail.Path);
            });
    }

    [Fact]
    public async Task FileStationError_SameNestedCodeMoreThanOnce_KeepsEveryError()
    {
        // e.g. deleting several paths that don't exist: one 408 per path.
        const string json = """
        {
          "error": {
            "code": 1002,
            "errors": [
              { "code": 408, "path": "/home/a.txt" },
              { "code": 408, "path": "/home/b.txt" },
              { "code": 408, "path": "/home/c.txt" }
            ]
          },
          "success": false
        }
        """;

        var exception = await Assert.ThrowsAsync<SynologyApiException>(
            () => GetWithRawResponse<BaseApiResponse>(json, _synologyFixture.ApisInfo.FileStationListApi));

        Assert.Equal(1002, exception.ErrorCode);
        Assert.Equal(["/home/a.txt", "/home/b.txt", "/home/c.txt"], exception.Details.Select(d => d.Path));
        Assert.All(exception.Details, d => Assert.Equal(408, d.Code));

        Assert.Equal(3, exception.Data.Count);
        Assert.Equal("/home/a.txt", exception.Data["[408] No such file or directory"]);
        Assert.Equal("/home/b.txt", exception.Data["[408] No such file or directory (2)"]);
        Assert.Equal("/home/c.txt", exception.Data["[408] No such file or directory (3)"]);
    }

    [Fact]
    public async Task ErrorWithoutNestedErrors_HasNoDetails()
    {
        const string json = """{"error":{"code":119},"success":false}""";

        var exception = await Assert.ThrowsAsync<SynologyApiException>(() => GetWithRawResponse<LoginResponse>(json));

        Assert.Empty(exception.Details);
        Assert.Empty(exception.Data);
    }

    [Fact]
    public async Task FailureWithoutErrorObject_ThrowsWithCodeZero()
    {
        const string json = """{"success":false}""";

        var exception = await Assert.ThrowsAsync<SynologyApiException>(() => GetWithRawResponse<LoginResponse>(json));

        Assert.Equal(0, exception.ErrorCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task NonOkStatus_ThrowsUnexpectedResponseStatus(HttpStatusCode statusCode)
    {
        var exception = await Assert.ThrowsAsync<UnexpectedResponseStatusException>(
            () => GetWithRawResponse<LoginResponse>("<html>error</html>", statusCode: statusCode));

        Assert.Equal(statusCode, exception.StatusCode);
    }
}
