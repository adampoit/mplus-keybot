using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Playwright;

namespace MPlusKeybot.Tests;

[Trait("Category", "E2E")]
public sealed class PublishedImageSmokeTests
{
	[ImageSmokeFact]
	public async Task SingleImageServerRendersReactAndProxiesApiAtThePublicSubpath()
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
		var tag = Environment.GetEnvironmentVariable("MPLUS_KEYBOT_TEST_IMAGE_TAG")!;
		var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MPlusKeybot_AppHost>(["--AppHost:ImagesOnly=true"], timeout.Token).ConfigureAwait(false);
		builder.AddContainer("keybot", "mplus-keybot", tag)
			.WithImagePullPolicy(ImagePullPolicy.Never)
			.WithHttpEndpoint(targetPort: 8083)
			.WithEnvironment("Blizzard__ClientId", "test")
			.WithEnvironment("Web__PublicBaseUrl", "https://example.test/mplus-keybot")
			.WithHttpHealthCheck("/mplus-keybot/api/health");

		await using var app = await builder.BuildAsync(timeout.Token).ConfigureAwait(false);
		await app.StartAsync(timeout.Token).ConfigureAwait(false);
		await app.ResourceNotifications.WaitForResourceHealthyAsync("keybot", timeout.Token).ConfigureAwait(false);
		using var client = app.CreateHttpClient("keybot");
		var health = await client.GetStringAsync("/mplus-keybot/api/health", timeout.Token).ConfigureAwait(false);
		Assert.Contains("\"service\":\"api\"", health);
		using var unknownApi = await client.GetAsync("/mplus-keybot/api/missing", timeout.Token).ConfigureAwait(false);
		Assert.Equal(HttpStatusCode.NotFound, unknownApi.StatusCode);
		var html = await client.GetStringAsync("/mplus-keybot/", timeout.Token).ConfigureAwait(false);
		Assert.Contains("Track Mythic+ runs", html);
		Assert.Contains("/mplus-keybot/assets/", html);

		using var playwright = await Playwright.CreateAsync().ConfigureAwait(false);
		await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true }).ConfigureAwait(false);
		var page = await browser.NewPageAsync(new() { BaseURL = client.BaseAddress!.AbsoluteUri }).ConfigureAwait(false);
		await page.GotoAsync("/mplus-keybot/").ConfigureAwait(false);
		await Assertions.Expect(page.GetByText("Track Mythic+ runs", new() { Exact = false })).ToBeVisibleAsync().ConfigureAwait(false);
		await page.GotoAsync("/mplus-keybot/follow/characters").ConfigureAwait(false);
		await Assertions.Expect(page.GetByText("Run /follow in Discord", new() { Exact = false })).ToBeVisibleAsync().ConfigureAwait(false);
	}

	private sealed class ImageSmokeFactAttribute : FactAttribute
	{
		public ImageSmokeFactAttribute()
		{
			if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MPLUS_KEYBOT_TEST_IMAGE_TAG")))
				Skip = "Set MPLUS_KEYBOT_TEST_IMAGE_TAG to the tag of the locally built image.";
		}
	}
}
