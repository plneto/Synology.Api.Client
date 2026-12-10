using System.Text;
using Synology.Api.Client.ApiDescription;
using Synology.Api.Client.Apis.FileStation.Upload;
using Synology.Api.Client.Apis.FileStation.Upload.Models;
using Synology.Api.Client.Errors;
using Synology.Api.Client.Exceptions;
using Synology.Api.Client.Session;
using Synology.Api.Client.Shared.Models;
using Synology.Api.Client.Tests.Fakes;
using Synology.Api.Client.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Tests;

public class FileStationApiUploadEndpointTests : IClassFixture<SynologyFixture>, IDisposable
{
    private const string FileName = "myfile.txt";
    private const string NonAsciiFileName = "文件.txt";

    private readonly SynologyFixture _synologyFixture;
    private readonly IApiInfo _apiInfo;
    private readonly Uri _baseUriWithApiPath;
    private readonly ISynologySession _session;
    private readonly string _destination;
    private readonly string _tempDirectory;
    private readonly string _filePathToUpload;
    private readonly string _nonAsciiFilePathToUpload;

    public FileStationApiUploadEndpointTests(SynologyFixture synologyFixture)
    {
        _synologyFixture = synologyFixture;
        _apiInfo = _synologyFixture.ApisInfo.FileStationUploadApi;
        _baseUriWithApiPath = _synologyFixture.GetBaseUriWithPath(_apiInfo.Path);
        _session = new SynologySession(SynologyFixture.ExampleSid);
        _destination = "/home/uploads";

        // Real files in a per-test temp folder: UploadAsync(filePath, ...) reads from disk.
        _tempDirectory = Path.Combine(Path.GetTempPath(), "Synology.Api.Client.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        _filePathToUpload = Path.Combine(_tempDirectory, FileName);
        _nonAsciiFilePathToUpload = Path.Combine(_tempDirectory, NonAsciiFileName);
        File.WriteAllText(_filePathToUpload, "Test file");
        File.WriteAllText(_nonAsciiFilePathToUpload, "Test file");
    }

    public void Dispose()
    {
        Directory.Delete(_tempDirectory, recursive: true);
    }

    #region helper methods

    private static ApiResponse<FileStationUploadResponse> SuccessResponse()
    {
        return new ApiResponse<FileStationUploadResponse>
        {
            Success = true,
            Data = new FileStationUploadResponse { BlSkip = false, File = FileName, Pid = 12345, Progress = 100 }
        };
    }

    private IFileStationUploadEndpoint GetFileStationUploadEndpoint(FakeHttpMessageHandler handler, IApiInfo? apiInfoToUse = null)
    {
        var synologyHttpClient = new SynologyHttpClient(handler.CreateHttpClient(_synologyFixture.BaseUri));

        return new FileStationUploadEndpoint(synologyHttpClient, apiInfoToUse ?? _apiInfo, _session);
    }

    private IFileStationUploadEndpoint GetFileStationUploadEndpoint()
    {
        return GetFileStationUploadEndpoint(FakeHttpMessageHandler.RespondingWith(SuccessResponse()));
    }

    private void AssertPostedToUploadUrlWithSid(RecordedRequest request)
    {
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(_baseUriWithApiPath.ToString(), request.Path);
        Assert.Equal(_session.Sid, request.Query["_sid"]);
    }

    #endregion

    #region FilePath

    [Fact]
    public async Task Upload_FilePath_ShouldCallCorrectUrl()
    {
        // Arrange
        var expectedResponse = SuccessResponse();
        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler);

        // Act
        var result = await fileStationUploadEndpoint.UploadAsync(_filePathToUpload, _destination, overwrite: true);

        // Assert
        var request = handler.SingleRequest;
        AssertPostedToUploadUrlWithSid(request);
        Assert.Contains("Test file", request.Body);
        Assert.Contains($"filename=\"{FileName}\"", Assert.Single(request.Parts, p => p.IsFile).Disposition);
        Assert.Equivalent(expectedResponse.Data, result);
    }

    [Fact]
    public async Task Upload_WhenTheFilenameHasNonAsciiCharacters_ThenTheRequestIsFormattedCorrectly()
    {
        // Arrange
        var expectedResponse = SuccessResponse();

        var expectedFilename = Encoding.UTF8.GetBytes(NonAsciiFileName)
            .Aggregate("", (current, b) => current + (char)b);

        var urlEncodedFilename = $"UTF-8''{Uri.EscapeDataString(NonAsciiFileName)}";

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler);

        // Act
        var result = await fileStationUploadEndpoint.UploadAsync(_nonAsciiFilePathToUpload, _destination, overwrite: true);

        // Assert
        var request = handler.SingleRequest;
        AssertPostedToUploadUrlWithSid(request);

        var disposition = Assert.Single(request.Parts, p => p.IsFile).Disposition;
        Assert.Contains(expectedFilename, disposition);
        Assert.Contains(urlEncodedFilename, disposition);

        Assert.Equivalent(expectedResponse.Data, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Upload_FilePath_PathIsNullOrWhitespace_ShouldThrow(string? filePath)
    {
        // Arrange
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(filePath!, _destination, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Upload_FilePath_DestinationIsNullOrWhitespace_ShouldThrow(string? destination)
    {
        // Arrange
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(_filePathToUpload, destination!, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Fact]
    public async Task Upload_FilePath_FileDoesNotExist_ShouldThrow()
    {
        // Arrange
        var handler = FakeHttpMessageHandler.RespondingWith(SuccessResponse());
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler);
        var missingFile = Path.Combine(_tempDirectory, "missing.txt");

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(missingFile, _destination, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<FileNotFoundException>(actDelegate);
        Assert.Empty(handler.Requests);
    }

    #endregion

    #region Bytes

    [Fact]
    public async Task Upload_Bytes_ShouldCallCorrectUrl()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("Test file");

        var expectedResponse = SuccessResponse();
        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler);

        // Act
        var result = await fileStationUploadEndpoint.UploadAsync(bytes, FileName, _destination, overwrite: true);

        // Assert
        var request = handler.SingleRequest;
        AssertPostedToUploadUrlWithSid(request);
        Assert.Contains("Test file", request.Body);
        Assert.Equivalent(expectedResponse.Data, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Upload_Bytes_FileNameIsNullOrWhitespace_ShouldThrow(string? fileName)
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("Test file");
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(bytes, fileName!, _destination, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Upload_Bytes_DestinationIsNullOrWhitespace_ShouldThrow(string? destination)
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("Test file");
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(bytes, FileName, destination!, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    [Fact]
    public async Task Upload_Bytes_BytesAreNull_ShouldThrow()
    {
        // Arrange
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(null!, FileName, _destination, overwrite: true);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
    }

    #endregion

    #region Stream

    [Fact]
    public async Task Upload_Stream_StreamIsNull_ShouldThrow()
    {
        // Arrange
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint();

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadStreamAsync(null!, FileName, _destination, overwrite: true);

        // Assert
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(actDelegate);
        Assert.Equal("stream", exception.ParamName);
    }

    #endregion

    [Fact]
    public async Task Upload_DestinationNotFound_ShouldDisplayCorrectError()
    {
        // Arrange
        var notFoundErrorCode = 408;
        var expectedErrorMessage = ErrorMessages.FileStationApiErrors[notFoundErrorCode];

        var expectedResponse = new ApiResponse<FileStationUploadResponse>
        {
            Success = false,
            Error = new Error
            {
                Code = notFoundErrorCode
            }
        };

        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler);

        // Act
        var actDelegate = () => fileStationUploadEndpoint.UploadAsync(_filePathToUpload, _destination, overwrite: true);

        // Assert
        var apiException = await Assert.ThrowsAsync<SynologyApiException>(actDelegate);
        Assert.Equal(expectedErrorMessage, apiException.ErrorDescription);
        AssertPostedToUploadUrlWithSid(handler.SingleRequest);
    }

    [Theory]
    [InlineData(2, true, "true")]
    [InlineData(2, false, "false")]
    [InlineData(3, true, "overwrite")]
    [InlineData(3, false, "skip")]
    public async Task Upload_DifferentApiVersion_ShouldSendCorrectValuesForOverwriteAndVersion(int apiVersion, bool overwrite, string overwriteValue)
    {
        // Arrange
        var apiInfo = new ApiInfo(_apiInfo.Name, _apiInfo.Path, apiVersion, _apiInfo.SessionName);

        // Multipart uses CRLF; don't use Environment.NewLine or a raw string literal (LF on Linux/macOS).
        var expectedRequestContentApiVersion = $"Content-Disposition: form-data; name=\"version\"\r\n\r\n{apiVersion}";
        var expectedRequestContentOverwrite = $"Content-Disposition: form-data; name=\"overwrite\"\r\n\r\n{overwriteValue}";

        var expectedResponse = SuccessResponse();
        var handler = FakeHttpMessageHandler.RespondingWith(expectedResponse);
        var fileStationUploadEndpoint = GetFileStationUploadEndpoint(handler, apiInfo);

        // Act
        var result = await fileStationUploadEndpoint.UploadAsync(_filePathToUpload, _destination, overwrite);

        // Assert
        var body = handler.SingleRequest.Body;
        Assert.NotNull(body);
        Assert.Contains(expectedRequestContentApiVersion, body);
        Assert.Contains(expectedRequestContentOverwrite, body);
        Assert.Equivalent(expectedResponse.Data, result);
    }
}
