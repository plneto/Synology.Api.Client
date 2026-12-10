using Synology.Api.Client.ApiDescription;

namespace Synology.Api.Client.Tests.Fixtures;

public class SynologyFixture
{
    // A real DSM session id has this shape; some tests depend on it being URL-safe.
    public const string ExampleSid = "Zzr6ruYcbhD5Uz4NHsNpQ2UJvmQ6sAkyFS7UEwzhLKxw6QK8m1V1-7ENBAuGJl2Rx6s9Ia0tSOv1V4qxe7Zlp8";

    public SynologyFixture()
    {
        ApisInfo = new DefaultApisInfo();
    }

    public IApisInfo ApisInfo { get; }

    public string BaseUrl => "http://dsm-url.com/webapi";

    public Uri BaseUri => new Uri(BaseUrl);

    public Uri GetBaseUriWithPath(string apiPath)
    {
        return new Uri(BaseUrl.TrimEnd('/') + "/" + apiPath.TrimStart('/'));
    }
}