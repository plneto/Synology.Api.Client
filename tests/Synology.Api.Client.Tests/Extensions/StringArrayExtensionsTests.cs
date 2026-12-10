using System.Text.Json;
using Synology.Api.Client.Extensions;
using Xunit;

namespace Synology.Api.Client.Tests.Extensions;

public class StringArrayExtensionsTests
{
    [Fact]
    public void StringArrayExtensions_ValidArray_Success()
    {
        // arrange
        var words = new[] { "Hello", "World" };

        // act
        var result = words.ToJsonArray();

        // assert
        Assert.Equal(@"[""Hello"",""World""]", result);
    }

    [Fact]
    public void StringArrayExtensions_EmptyArray_ReturnEmptyBrackets()
    {
        // arrange
        var words = Array.Empty<string>();

        // act
        var result = words.ToJsonArray();

        // assert
        Assert.Equal("[]", result);
    }
    [Theory]
    [InlineData("/home/plain")]
    [InlineData("/home/with space")]
    [InlineData("/home/\"quoted\" and \\backslash")]
    [InlineData("/home/été/文件 <b>&'")]
    [InlineData("/home/tab\tnewline\n")]
    public void ToJsonArray_ProducesValidJsonThatRoundTrips(string path)
    {
        // DSM parses this as JSON, so whatever escaping the serializer chooses, the value must survive.
        var json = path.ToJsonArray();

        Assert.StartsWith("[", json);
        Assert.Equal(new[] { path }, JsonSerializer.Deserialize<string[]>(json)!);
    }

    [Fact]
    public void ToJsonArray_MultiplePaths_KeepsOrder()
    {
        string[] paths = ["/home/b", "/home/a é", "/home/c"];

        var json = paths.ToJsonArray();

        Assert.Equal(paths, JsonSerializer.Deserialize<string[]>(json)!);
    }
}