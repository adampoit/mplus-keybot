using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace MPlusKeybot.Tests;

// Composes the real production AppHost with test doubles injected at the
// Aspire composition layer (not in the app). Adds the TestServices resource
// (stub OpenIddict IdP + stub Blizzard API + announcement collector) and
// rewires the api's environment to point at it, fixes the web port so the
// OIDC redirect_uri is known, and isolates the SQLite database to a temp file.
public sealed class MPlusKeybotTestApp : IAsyncDisposable
{
	public const string WebPort = "5180";

	private readonly DirectoryInfo m_state = Directory.CreateTempSubdirectory("mplus-keybot-e2e-");

	public string DatabasePath => Path.Combine(m_state.FullName, "mplus-data.db");

	public DistributedApplication Application { get; private set; } = null!;

	public async Task StartAsync()
	{
		var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MPlusKeybot_AppHost>(
			[$"--Web:LocalPort={WebPort}", "--AppHost:ApiEnvironment=Development", "--AppHost:PathBase=/mplus-keybot"]).ConfigureAwait(false);

		// Add the TestServices resource (stub IdP + stub Blizzard + collector).
		var testServices = builder.AddProject<Projects.MPlusKeybot_TestServices>("test-services")
			.WithHttpEndpoint(name: "test-services-http", env: "PORT");

		var api = builder.Resources.First(r => r.Name == "api");
		var web = builder.Resources.First(r => r.Name == "web");

		var webPublicBaseUrl = $"https://localhost:{WebPort}/mplus-keybot";
		var testServicesUrl = testServices.GetEndpoint("test-services-http");

		api.Annotations.Add(new EnvironmentCallbackAnnotation(env =>
		{
			env["Blizzard:OAuthAuthority"] = testServicesUrl;
			env["Blizzard:OAuthMetadataAddress"] = ReferenceExpression.Create($"{testServicesUrl}/.well-known/openid-configuration");
			env["Blizzard:ClientId"] = "test";
			env["Blizzard:ClientSecret"] = "secret";
			env["Blizzard:ApiBaseUrl"] = testServicesUrl;
			env["Follow:Announcer"] = "Webhook";
			env["Follow:WebhookUrl"] = ReferenceExpression.Create($"{testServicesUrl}/announcements");
			env["Discord:Token"] = string.Empty;
			env["Database:Path"] = DatabasePath;
			env["Web:PublicBaseUrl"] = webPublicBaseUrl;
		}));

		// Use a fixture-local certificate without changing developer or runner trust stores.
		using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
		var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
		var san = new SubjectAlternativeNameBuilder();
		san.AddDnsName("localhost");
		request.CertificateExtensions.Add(san.Build());
		using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(2));
		var certPath = Path.Combine(m_state.FullName, "web.pem");
		var keyPath = Path.Combine(m_state.FullName, "web.key");
		File.WriteAllText(certPath, certificate.ExportCertificatePem());
		File.WriteAllText(keyPath, key.ExportPkcs8PrivateKeyPem());
		web.Annotations.Add(new EnvironmentCallbackAnnotation(env =>
		{
			env["MPLUS_KEYBOT_DEV_TLS_CERT"] = certPath;
			env["MPLUS_KEYBOT_DEV_TLS_KEY"] = keyPath;
		}));

		// Fix the web HTTPS port so the OIDC redirect_uri is stable and matches
		// what OpenIddict will see (https://localhost:5180/mplus-keybot/...).
		if (web.TryGetLastAnnotation<EndpointAnnotation>(out var webEndpoint))
		{
			webEndpoint.AllocatedEndpoint = new AllocatedEndpoint(webEndpoint, "localhost", int.Parse(WebPort, CultureInfo.InvariantCulture));
		}

		Application = await builder.BuildAsync().ConfigureAwait(false);
		await Application.StartAsync().ConfigureAwait(false);
	}

	public async ValueTask DisposeAsync()
	{
		try
		{
			if (Application is not null)
			{
				await Application.StopAsync().ConfigureAwait(false);
				await Application.DisposeAsync().ConfigureAwait(false);
			}
		}
		finally
		{
			m_state.Delete(recursive: true);
		}
	}
}
