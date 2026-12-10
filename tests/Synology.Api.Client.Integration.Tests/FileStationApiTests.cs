using System.Text;
using Synology.Api.Client.Apis.FileStation.List.Models;
using Synology.Api.Client.Apis.FileStation.Search.Models;
using Synology.Api.Client.Integration.Tests.Fixtures;
using Xunit;

namespace Synology.Api.Client.Integration.Tests;

public class FileStationApiTests : IClassFixture<SynologyFixture>
{
    private readonly SynologyFixture _fixture;

    public FileStationApiTests(SynologyFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task FileStationApi_ListShare_Success()
    {
        // arrange && act
        var listShareResponse = await _fixture
            .Client
            .FileStationApi()
            .ListEndpoint()
            .ListSharesAsync();

        // assert
        Assert.NotNull(listShareResponse);
    }

    [Fact]
    public async Task FileStationApi_List_Success()
    {
        // arrange
        var folderPath = "/shared_folder/dir";
        var request = new FileStationListRequest(folderPath);

        // act
        var listResponse = await _fixture
            .Client
            .FileStationApi()
            .ListEndpoint()
            .ListAsync(request);

        // assert
        Assert.NotNull(listResponse);
    }

    [Fact]
    public async Task FileStationApi_List_SingleFile_Success()
    {
        // arrange
        var folderPath = "/shared_folder/dir";
        var request = new FileStationListRequest(folderPath, patterns: new List<string>
        {
            "existingFile.txt"
        });

        // act
        var listResponse = await _fixture
            .Client
            .FileStationApi()
            .ListEndpoint()
            .ListAsync(request);

        // assert
        Assert.NotNull(listResponse);
    }

    [Fact]
    public async Task FileStationApi_List_MultipleFiles_Success()
    {
        // arrange
        var folderPath = "/shared_folder/dir";
        var request = new FileStationListRequest(folderPath, patterns: new List<string>
        {
            "existingFile.txt",
            "another_existing_file.md"
        });

        // act
        var listResponse = await _fixture
            .Client
            .FileStationApi()
            .ListEndpoint()
            .ListAsync(request);

        // assert
        Assert.NotNull(listResponse);
    }

    [Fact]
    public async Task FileStationApi_UploadFileFromPath_Success()
    {
        // arrange
        var filePath = ""; // TODO: set file path value
        var destination = ""; // TODO: set destination value

        // act
        var uploadResponse = await _fixture
            .Client
            .FileStationApi()
            .UploadEndpoint()
            .UploadAsync(filePath, destination, true);

        // assert
        Assert.NotNull(uploadResponse);
    }

    [Fact]
    public async Task FileStation_UploadFromByteArray_Success()
    {
        // arrange
        var destination = ""; // TODO: set destination value
        var helloWorld = Encoding.UTF8.GetBytes("Hello World");

        // act
        var uploadResponse = await _fixture
            .Client
            .FileStationApi()
            .UploadEndpoint()
            .UploadAsync(helloWorld, "hello.txt", destination, true);

        // assert
        Assert.NotNull(uploadResponse);
    }

    [Fact]
    public async Task FileStation_UploadFromByteArrayUsingFileReadAllBytes_Success()
    {
        // arrange
        var source = File.ReadAllBytes(""); // TODO: set file path
        var destination = ""; // TODO: set destination value

        // act
        var uploadResponse = await _fixture
            .Client
            .FileStationApi()
            .UploadEndpoint()
            .UploadAsync(source, "hello.txt", destination, true);

        // assert
        Assert.NotNull(uploadResponse);
    }

    [Fact]
    public async Task FileStation_StartExtraction_Success()
    {
        // arrange
        var filePath = ""; // TODO: set file path value
        var destination = ""; // TODO: set destination value

        // act
        var listResponse = await _fixture
            .Client
            .FileStationApi()
            .ExtractEndpoint()
            .StartAsync(filePath, destination, true);

        // assert
        Assert.NotNull(listResponse);
    }

    [Fact]
    public async Task FileStation_ExtractListFiles_Success()
    {
        // arrange
        var filePath = ""; // TODO: set file path value

        // act
        var listResponse = await _fixture
            .Client
            .FileStationApi()
            .ExtractEndpoint()
            .ListFilesAsync(filePath);

        // assert
        Assert.NotNull(listResponse);
    }

    [Fact]
    public async Task FileStation_StartCopy_Success()
    {
        // arrange
        var filePath = ""; // TODO: set file path value
        var destination = ""; // TODO: set destination value

        // act
        var startCopyResponse = await _fixture
            .Client
            .FileStationApi()
            .CopyMoveEndpoint()
            .StartCopyAsync([filePath], destination, true);

        // assert
        Assert.NotNull(startCopyResponse);
    }

    [Fact]
    public async Task FileStation_StartMove_Success()
    {
        // arrange
        var filePath = ""; // TODO: set file path value
        var destination = ""; // TODO: set destination value

        // act
        var startCopyResponse = await _fixture
            .Client
            .FileStationApi()
            .CopyMoveEndpoint()
            .StartMoveAsync([filePath], destination, true);

        // assert
        Assert.NotNull(startCopyResponse);
    }

    [Fact]
    public async Task FileStation_CopyMoveStatus_Success()
    {
        // arrange
        var taskId = ""; // TODO: set task id

        // act
        var copyStatusResponse = await _fixture
            .Client
            .FileStationApi()
            .CopyMoveEndpoint()
            .GetStatusAsync(taskId);

        // assert
        Assert.NotNull(copyStatusResponse);
    }

    [Fact]
    public async Task FileStation_StopCopyMove_Success()
    {
        // arrange
        var taskId = ""; // TODO: set task id

        // act
        var stopCopyResponse = await _fixture
            .Client
            .FileStationApi()
            .CopyMoveEndpoint()
            .StopAsync(taskId);

        // assert
        Assert.True(stopCopyResponse.Success);
    }

    [Fact]
    public async Task FileStation_CreateFolder_Success()
    {
        // arrange
        var paths = new[]
        {
            "/shared_folder/dir/new-dir",
            "/shared_folder/dir2/new-dir"
        };

        // act
        var createFolderResponse = await _fixture
            .Client
            .FileStationApi()
            .CreateFolderEndpoint()
            .CreateAsync(paths, createParentFolders: true);

        // assert
        Assert.NotNull(createFolderResponse.Folders);
        Assert.NotEmpty(createFolderResponse.Folders);
    }

    [Fact]
    public async Task FileStation_SearchStart_Success()
    {
        // arrange
        var request = new FileStationSearchStartRequest
        {
            FolderPath = "/shared_folder/dir",
            Pattern = "*",
            Recursive = true
        };

        // act
        var startSearchResponse = await _fixture
            .Client
            .FileStationApi()
            .SearchEndpoint()
            .StartAsync(request);

        // assert
        Assert.False(string.IsNullOrWhiteSpace(startSearchResponse.TaskId));
    }

    [Fact]
    public async Task FileStation_SearchList_Success()
    {
        // arrange
        var taskId = ""; // TODO: set task id

        // act
        var listSearchResponse = await _fixture
            .Client
            .FileStationApi()
            .SearchEndpoint()
            .ListAsync(taskId);

        // assert
        Assert.NotNull(listSearchResponse);
    }
}