namespace Synology.Api.Client.Exceptions;

/// <summary>
/// One of the additional errors DSM can return alongside the main error code, e.g. one per path
/// that failed in a File Station request.
/// </summary>
public sealed class SynologyApiErrorDetail
{
    public SynologyApiErrorDetail(int code, string description, string? path)
    {
        Code = code;
        Description = description;
        Path = path;
    }

    public int Code { get; }

    public string Description { get; }

    public string? Path { get; }
}
