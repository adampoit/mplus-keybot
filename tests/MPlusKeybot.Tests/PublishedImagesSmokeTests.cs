using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace MPlusKeybot.Tests;

[Trait("Category", "E2E")]
public sealed class PublishedImagesSmokeTests
{
	[ImageSmokeFact]
	public async Task WebImageServesReactAndProxiesToApiImage()
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
		var tag = Environment.GetEnvironmentVariable("MPLUS_KEYBOT_TEST_IMAGE_TAG")!;
		var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MPlusKeybot_AppHost>(["--AppHost:ImagesOnly=true"], timeout.Token).ConfigureAwait(false);
		var api = builder.AddContainer("api", "mplus-keybot-api", tag)
			.WithImagePullPolicy(ImagePullPolicy.Never)
			.WithHttpEndpoint(targetPort: 8082)
			.WithEnvironment("Web__PathBase", "/mplus-keybot")
			.WithEnvironment("Blizzard__ClientId", "test")
			.WithHttpHealthCheck("/mplus-keybot/api/health");
		builder.AddContainer("web", "mplus-keybot-web", tag)
			.WithImagePullPolicy(ImagePullPolicy.Never)
			.WithHttpEndpoint(targetPort: 8083)
			.WithEnvironment("API_BASE_URL", api.GetEndpoint("http"))
			.WithHttpHealthCheck("/mplus-keybot/health")
			.WaitFor(api);

		await using var app = await builder.BuildAsync(timeout.Token).ConfigureAwait(false);
		await app.StartAsync(timeout.Token).ConfigureAwait(false);
		await app.ResourceNotifications.WaitForResourceHealthyAsync("web", timeout.Token).ConfigureAwait(false);
		using var client = app.CreateHttpClient("web");
		var html = await client.GetStringAsync("/mplus-keybot/", timeout.Token).ConfigureAwait(false);
		Assert.Contains("Track Mythic+ runs", html);
		Assert.Contains("/mplus-keybot/assets/", html);
		var health = await client.GetStringAsync("/mplus-keybot/api/health", timeout.Token).ConfigureAwait(false);
		Assert.Contains("\"service\":\"api\"", health);
	}

	private sealed class ImageSmokeFactAttribute : FactAttribute
	{
		public ImageSmokeFactAttribute()
		{
			if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MPLUS_KEYBOT_TEST_IMAGE_TAG")))
				Skip = "Set MPLUS_KEYBOT_TEST_IMAGE_TAG to the tag of both locally built images.";
		}
	}
}
