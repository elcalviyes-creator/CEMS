using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>Test-only fault endpoint used to exercise the non-Development unexpected-error boundary.</summary>
[Route("__test-only/fault")]
public sealed class TestOnlyFaultController : Controller
{
	public const string SecretDetail = "FAULT-SECRET-Server=tcp:secret-db;Password=NotForBrowsers";

	[HttpGet]
	[HttpPost]
	[IgnoreAntiforgeryToken]
	public IActionResult Index() => throw new InvalidOperationException(SecretDetail);
}

/// <summary>Restricted in-memory sink standing in for the operator's log destination.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
	public ConcurrentQueue<(string Category, string Message)> Entries { get; } = new();

	public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);

	public void Dispose() { }

	public IEnumerable<string> For(string category) =>
		Entries.Where(entry => entry.Category == category).Select(entry => entry.Message);

	public string All => string.Join("\n", Entries.Select(entry => entry.Message));

	private sealed class CapturingLogger(CapturingLoggerProvider owner, string category) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			owner.Entries.Enqueue((category, formatter(state, exception)));
		}
	}
}

public class HardeningHttpTests
{
	private const string HttpLogCategory = "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware";
	private const string OrganizerEmail = "hardening-organizer@example.test";
	private const string ParticipantEmail = "hardening-participant@example.test";
	private const string AdminEmail = "hardening-admin@example.test";
	private const string Password = "CampusTestPassword1!";

	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("CemsFixedUtcMinus4", TimeSpan.FromHours(-4),
			"CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	private static WebApplicationFactory<Program> CreateHost(IsolatedSqlServerDatabase database,
		CapturingLoggerProvider? sink = null, int permitLimit = 1000, int windowSeconds = 3600)
	{
		var clock = FixedClock();
		return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			builder.UseSetting("RateLimiting:AccountPost:PermitLimit", permitLimit.ToString());
			builder.UseSetting("RateLimiting:AccountPost:WindowSeconds", windowSeconds.ToString());
			builder.UseSetting("Logging:LogLevel:" + HttpLogCategory, "Information");
			builder.UseSetting("Logging:LogLevel:CampusEvents", "Information");

			string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
			builder.UseContentRoot(Path.Combine(solutionRoot, "src", "CampusEvents"));
			builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["ConnectionStrings:DefaultConnection"] = database.ConnectionString
			}));
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(database.ConnectionString));
				services.RemoveAll<TimeProvider>();
				services.AddSingleton<TimeProvider>(clock);
				services.AddControllersWithViews().AddApplicationPart(typeof(TestOnlyFaultController).Assembly);
				if (sink is not null)
				{
					services.AddSingleton<ILoggerProvider>(sink);
				}
			});
		});
	}

	private static HttpClient Browser(WebApplicationFactory<Program> host) =>
		host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = true,
			BaseAddress = new Uri("https://localhost")
		});

	private static async Task<string> TokenAsync(HttpClient browser, string path)
	{
		var response = await browser.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
		Assert.True(match.Success, $"Expected an antiforgery token on {path}.");
		return WebUtility.HtmlDecode(match.Groups[1].Value);
	}

	private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, Dictionary<string, string> fields) =>
		browser.PostAsync(path, new FormUrlEncodedContent(fields));

	private static Dictionary<string, string> LoginFields(string token, string email, string password) => new()
	{
		["Email"] = email,
		["Password"] = password,
		["ReturnUrl"] = "/",
		["__RequestVerificationToken"] = token
	};

	private static async Task<ApplicationUser> AddUserAsync(WebApplicationFactory<Program> host, string email, params string[] roleNames)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var user = new ApplicationUser { UserName = email, Email = email, DisplayName = "Display " + email };
		Assert.True((await users.CreateAsync(user, Password)).Succeeded);
		foreach (var roleName in roleNames)
		{
			if (!await roles.RoleExistsAsync(roleName))
			{
				Assert.True((await roles.CreateAsync(new IdentityRole(roleName))).Succeeded);
			}
			Assert.True((await users.AddToRoleAsync(user, roleName)).Succeeded);
		}
		return user;
	}

	private static async Task SignInAsync(HttpClient browser, string email)
	{
		var token = await TokenAsync(browser, "/Account/Login");
		var response = await PostAsync(browser, "/Account/Login", LoginFields(token, email, Password));
		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
	}

	private static async Task<int> EventAsync(IsolatedSqlServerDatabase database, string ownerId, EventStatus status, int capacity = 30)
	{
		await using var db = database.CreateContext();
		var category = await db.Categories.FirstOrDefaultAsync() ?? new Category { Name = "Hardening" };
		var item = new Event
		{
			Title = "Hardening Event " + Guid.NewGuid().ToString("N")[..6], Description = "Concurrency fixture",
			Location = "Lab 1", Category = category,
			StartDateTime = new DateTime(2026, 5, 1, 10, 0, 0),
			EndDateTime = new DateTime(2026, 5, 1, 12, 0, 0),
			Capacity = capacity, CreatedAt = new DateTime(2026, 4, 1, 9, 0, 0),
			OrganizerId = ownerId, Status = status
		};
		db.Events.Add(item);
		await db.SaveChangesAsync();
		return item.Id;
	}

	private static async Task<string> WaitForLogAsync(CapturingLoggerProvider sink, string category, string mustContain)
	{
		for (var attempt = 0; attempt < 40; attempt++)
		{
			var hit = sink.For(category).FirstOrDefault(message => message.Contains(mustContain));
			if (hit is not null) return hit;
			await Task.Delay(50);
		}
		Assert.Fail($"Expected a captured {category} entry containing '{mustContain}'. Captured: {sink.All}");
		return string.Empty;
	}

	// ---------------- Account abuse control (OPS-ACCOUNT) ----------------

	[Fact]
	public void RateLimitPolicy_AppliesOnlyToAccountLoginAndRegisterPosts()
	{
		var source = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=(unused);Database=unused");
		}).Services.GetRequiredService<EndpointDataSource>();

		var limited = source.Endpoints
			.Where(endpoint => endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == AccountPostRateLimitOptions.PolicyName)
			.Select(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>())
			.Select(action => $"{action!.ControllerName}.{action.ActionName}:{string.Join(",", action.ActionConstraints?.OfType<Microsoft.AspNetCore.Mvc.ActionConstraints.HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods) ?? Enumerable.Empty<string>())}")
			.OrderBy(name => name)
			.ToArray();

		Assert.Equal(new[] { "Account.Login:POST", "Account.Register:POST" }, limited);
	}

	[Fact]
	public async Task AccountPosts_ExceedBudget_Return429_RejectedCreateWritesNoUser_AndPathsHaveSeparateBudgets()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, permitLimit: 2);
		await AddUserAsync(host, ParticipantEmail);
		using var browser = Browser(host);

		var loginToken = await TokenAsync(browser, "/Account/Login");
		// Two allowed attempts in this partition: the normal (non-enumerating) failed sign-in page.
		for (var i = 0; i < 2; i++)
		{
			var allowed = await PostAsync(browser, "/Account/Login", LoginFields(loginToken, ParticipantEmail, "WrongPassword1!"));
			Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
		}

		var refused = await PostAsync(browser, "/Account/Login", LoginFields(loginToken, ParticipantEmail, Password));
		Assert.Equal((HttpStatusCode)429, refused.StatusCode);
		Assert.Equal("Too many attempts. Please try again later.", await refused.Content.ReadAsStringAsync());
		Assert.True(refused.Headers.Contains("Retry-After"));
		Assert.False(refused.Headers.Contains("Set-Cookie"), "A refused sign-in must not issue an authentication cookie.");

		// Account creation has its own budget (path-partitioned): it is still allowed until exhausted.
		var registerToken = await TokenAsync(browser, "/Account/Register");
		Dictionary<string, string> Registration(string email) => new()
		{
			["DisplayName"] = "Rate Limit Student",
			["Email"] = email,
			["Password"] = Password,
			["ConfirmPassword"] = "Mismatch" + Password,
			["__RequestVerificationToken"] = registerToken
		};
		for (var i = 0; i < 2; i++)
		{
			var invalid = await PostAsync(browser, "/Account/Register", Registration($"invalid{i}@example.test"));
			Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
		}

		var valid = Registration("blocked-create@example.test");
		valid["ConfirmPassword"] = Password;
		var refusedCreate = await PostAsync(browser, "/Account/Register", valid);
		Assert.Equal((HttpStatusCode)429, refusedCreate.StatusCode);

		await using var db = database.CreateContext();
		Assert.False(await db.Users.AnyAsync(user => user.Email == "blocked-create@example.test"));
		Assert.False(await db.Users.AnyAsync(user => user.Email!.StartsWith("invalid")));
	}

	[Fact]
	public async Task AccountPosts_RecoverAfterWindowReplenishes()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, permitLimit: 1, windowSeconds: 2);
		await AddUserAsync(host, ParticipantEmail);
		using var browser = Browser(host);
		var token = await TokenAsync(browser, "/Account/Login");

		HttpStatusCode last = HttpStatusCode.OK;
		for (var i = 0; i < 3 && last != (HttpStatusCode)429; i++)
		{
			last = (await PostAsync(browser, "/Account/Login", LoginFields(token, ParticipantEmail, "WrongPassword1!"))).StatusCode;
		}
		Assert.Equal((HttpStatusCode)429, last);

		await Task.Delay(TimeSpan.FromSeconds(4.5));
		var recovered = await PostAsync(browser, "/Account/Login", LoginFields(token, ParticipantEmail, Password));
		Assert.Equal(HttpStatusCode.Redirect, recovered.StatusCode);
	}

	// ---------------- Unexpected-error boundary and HTTP logging (NFR-SEC-005, OPS-HTTP-LOG) ----------------

	[Fact]
	public async Task UnexpectedFault_ReturnsGeneric500WithoutTechnicalDetails()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		using var browser = Browser(host);

		var response = await browser.GetAsync("/__test-only/fault");
		var html = await response.Content.ReadAsStringAsync();

		Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
		Assert.Contains("Something went wrong", html);
		Assert.Contains("We could not complete your request. Please try again later.", html);
		Assert.Contains("href=\"/Events\"", html);
		Assert.DoesNotContain("FAULT-SECRET", html);
		Assert.DoesNotContain("InvalidOperationException", html);
		Assert.DoesNotContain("Password=", html);
		Assert.DoesNotContain("   at ", html);
		Assert.True(response.Headers.CacheControl?.NoStore);
	}

	[Fact]
	public async Task HttpLogging_RecordsMetadataFor200_429_500_AndExcludesSensitiveValues()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var sink = new CapturingLoggerProvider();
		using var host = CreateHost(database, sink, permitLimit: 1);
		await AddUserAsync(host, ParticipantEmail);
		using var browser = Browser(host);

		const string queryMarker = "QUERY-SECRET-7731";
		const string passwordMarker = "PASSWORD-SECRET-Zx9!";

		var ok = await browser.GetAsync($"/Events?search={queryMarker}");
		Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

		var token = await TokenAsync(browser, "/Account/Login");
		await PostAsync(browser, "/Account/Login", LoginFields(token, ParticipantEmail, passwordMarker));
		var limited = await PostAsync(browser, "/Account/Login", LoginFields(token, ParticipantEmail, passwordMarker));
		Assert.Equal((HttpStatusCode)429, limited.StatusCode);

		var fault = await browser.GetAsync("/__test-only/fault");
		Assert.Equal(HttpStatusCode.InternalServerError, fault.StatusCode);

		var okEntry = await WaitForLogAsync(sink, HttpLogCategory, "StatusCode: 200");
		Assert.Contains("Method: GET", okEntry);
		Assert.Contains("Path: /Events", okEntry);
		Assert.Contains("Duration:", okEntry);
		var limitedEntry = await WaitForLogAsync(sink, HttpLogCategory, "StatusCode: 429");
		Assert.Contains("Method: POST", limitedEntry);
		Assert.Contains("Path: /Account/Login", limitedEntry);
		var faultEntry = await WaitForLogAsync(sink, HttpLogCategory, "StatusCode: 500");
		Assert.Contains("Path: /__test-only/fault", faultEntry);

		var httpLogs = string.Join("\n", sink.For(HttpLogCategory));
		Assert.DoesNotContain(queryMarker, httpLogs);
		Assert.DoesNotContain(passwordMarker, httpLogs);
		Assert.DoesNotContain(token, httpLogs);
		Assert.DoesNotContain(".AspNetCore", httpLogs);
		Assert.DoesNotContain(ParticipantEmail, httpLogs);
		Assert.DoesNotContain("Cookie", httpLogs);
	}

	// ---------------- Bounded security events (OPS-DATA) ----------------

	[Fact]
	public async Task OrganizerGrant_LogsBoundedSecurityEvent_WithServerResolvedActorAndNoPersonalData()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var sink = new CapturingLoggerProvider();
		using var host = CreateHost(database, sink);
		var admin = await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var target = await AddUserAsync(host, ParticipantEmail);
		using (var scope = host.Services.CreateScope())
		{
			var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
			Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);
		}
		using var browser = Browser(host);
		await SignInAsync(browser, AdminEmail);

		var token = await TokenAsync(browser, "/AdminUsers");
		var granted = await PostAsync(browser, "/AdminUsers/GrantOrganizer", new()
		{
			["id"] = target.Id,
			["actorId"] = "forged-actor-from-body",
			["__RequestVerificationToken"] = token
		});
		Assert.Equal(HttpStatusCode.Redirect, granted.StatusCode);

		var entry = await WaitForLogAsync(sink, typeof(CampusEvents.Controllers.AdminUsersController).FullName!, "OrganizerGrant");
		Assert.Contains($"by {admin.Id}", entry);
		Assert.Contains($"User/{target.Id}", entry);
		Assert.Contains("Succeeded", entry);
		Assert.DoesNotContain("forged-actor-from-body", entry);
		Assert.DoesNotContain(ParticipantEmail, entry);
		Assert.DoesNotContain(target.DisplayName, entry);
		Assert.DoesNotContain(Password, sink.All);

		// A refused duplicate grant is not logged as another completed grant.
		token = await TokenAsync(browser, "/AdminUsers");
		await PostAsync(browser, "/AdminUsers/GrantOrganizer", new() { ["id"] = target.Id, ["__RequestVerificationToken"] = token });
		Assert.Single(sink.For(typeof(CampusEvents.Controllers.AdminUsersController).FullName!),
			message => message.Contains("OrganizerGrant") && message.Contains("Succeeded"));
	}

	// ---------------- Controlled cross-workflow interleavings (Event-row lock) ----------------

	/// <summary>
	/// Context A acquires the documented Event lock (EventWriteLock), optionally changes the Event, and holds the
	/// transaction until SQL Server reports that request B is blocked by A's session. A then commits and B resumes.
	/// </summary>
	private static async Task<HttpResponseMessage> RunWhileLockHeldAsync(
		IsolatedSqlServerDatabase database, int eventId, Action<Event> holderChange, Func<Task<HttpResponseMessage>> competingRequest)
	{
		await using var holder = database.CreateContext();
		await using var transaction = await holder.Database.BeginTransactionAsync();
		Task<HttpResponseMessage>? competing = null;
		try
		{
			var spid = await SessionIdAsync(holder, transaction);
			var locked = await EventWriteLock.LoadAsync(holder, eventId);
			Assert.NotNull(locked);
			holderChange(locked!);
			await holder.SaveChangesAsync();

			competing = Task.Run(competingRequest);
			Assert.True(await WaitUntilBlockedByAsync(database.ConnectionString, spid, competing),
				"INCONCLUSIVE: the competing request was not observed waiting on the holder's Event lock.");

			await transaction.CommitAsync();
			return await competing.WaitAsync(TimeSpan.FromSeconds(30));
		}
		finally
		{
			if (transaction.GetDbTransaction().Connection is not null)
			{
				await transaction.RollbackAsync();
			}
			if (competing is not null && !competing.IsCompleted)
			{
				await Task.WhenAny(competing, Task.Delay(TimeSpan.FromSeconds(30)));
			}
		}
	}

	private static async Task<int> SessionIdAsync(ApplicationDbContext context, IDbContextTransaction transaction)
	{
		var connection = context.Database.GetDbConnection();
		await using DbCommand command = connection.CreateCommand();
		command.Transaction = transaction.GetDbTransaction();
		command.CommandText = "SELECT CAST(@@SPID AS int)";
		return (int)(await command.ExecuteScalarAsync())!;
	}

	private static async Task<bool> WaitUntilBlockedByAsync(string connectionString, int holderSessionId, Task competing)
	{
		await using var observer = new SqlConnection(connectionString);
		await observer.OpenAsync();
		for (var attempt = 0; attempt < 200 && !competing.IsCompleted; attempt++)
		{
			await using var command = observer.CreateCommand();
			command.CommandText = "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @holder";
			command.Parameters.AddWithValue("@holder", holderSessionId);
			if ((int)(await command.ExecuteScalarAsync())! > 0) return true;
			await Task.Delay(50);
		}
		return false;
	}

	private static async Task<Event> ReadEventAsync(IsolatedSqlServerDatabase database, int id)
	{
		await using var db = database.CreateContext();
		return await db.Events.AsNoTracking().SingleAsync(item => item.Id == id);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Publish_WaitsForEventLock_AndDecidesOnCommittedStart(bool holderMovesStartIntoPast)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var organizer = await AddUserAsync(host, OrganizerEmail, RoleNames.Organizer);
		var eventId = await EventAsync(database, organizer.Id, EventStatus.Draft);
		using var browser = Browser(host);
		await SignInAsync(browser, OrganizerEmail);
		var token = await TokenAsync(browser, "/Events/Manage");

		var response = await RunWhileLockHeldAsync(database, eventId,
			item =>
			{
				if (holderMovesStartIntoPast)
				{
					// Competing Edit commits first: start moves before the fixed clock (2026-04-15 12:00 local).
					item.StartDateTime = new DateTime(2026, 4, 15, 8, 0, 0);
					item.EndDateTime = new DateTime(2026, 4, 15, 9, 0, 0);
				}
			},
			() => PostAsync(browser, $"/Events/Publish/{eventId}", new() { ["__RequestVerificationToken"] = token }));

		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		var persisted = await ReadEventAsync(database, eventId);
		Assert.Equal(holderMovesStartIntoPast ? EventStatus.Draft : EventStatus.Published, persisted.Status);
		Assert.Equal(organizer.Id, persisted.OrganizerId);
	}

	[Fact]
	public async Task OrganizerCancel_AfterCompetingEditMovesStart_IsRefusedAndEventUnchanged()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var organizer = await AddUserAsync(host, OrganizerEmail, RoleNames.Organizer);
		var eventId = await EventAsync(database, organizer.Id, EventStatus.Published);
		using var browser = Browser(host);
		await SignInAsync(browser, OrganizerEmail);
		var token = await TokenAsync(browser, "/Events/Manage");

		await RunWhileLockHeldAsync(database, eventId,
			item => item.StartDateTime = new DateTime(2026, 4, 15, 8, 0, 0),
			() => PostAsync(browser, $"/Events/Cancel/{eventId}", new() { ["__RequestVerificationToken"] = token }));

		var persisted = await ReadEventAsync(database, eventId);
		Assert.Equal(EventStatus.Published, persisted.Status);
		Assert.Equal(organizer.Id, persisted.OrganizerId);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task AdministratorCancel_WaitsForEventLock_AndRetainsOwner(bool holderMovesStartIntoPast)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var organizer = await AddUserAsync(host, OrganizerEmail, RoleNames.Organizer);
		await AddUserAsync(host, AdminEmail, RoleNames.Administrator);
		var eventId = await EventAsync(database, organizer.Id, EventStatus.Published);
		using var browser = Browser(host);
		await SignInAsync(browser, AdminEmail);
		var token = await TokenAsync(browser, "/Admin/Events");

		var response = await RunWhileLockHeldAsync(database, eventId,
			item =>
			{
				if (holderMovesStartIntoPast) item.StartDateTime = new DateTime(2026, 4, 15, 8, 0, 0);
			},
			() => PostAsync(browser, $"/Admin/CancelEvent/{eventId}?page=2&pageSize=25", new() { ["__RequestVerificationToken"] = token }));

		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		Assert.Contains("pageSize=25", response.Headers.Location!.OriginalString);
		var persisted = await ReadEventAsync(database, eventId);
		Assert.Equal(holderMovesStartIntoPast ? EventStatus.Published : EventStatus.Cancelled, persisted.Status);
		Assert.Equal(organizer.Id, persisted.OrganizerId);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task RegistrationCancel_WaitsForEventLock_AndRechecksStart(bool holderMovesStartIntoPast)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var organizer = await AddUserAsync(host, OrganizerEmail, RoleNames.Organizer);
		var participant = await AddUserAsync(host, ParticipantEmail);
		var eventId = await EventAsync(database, organizer.Id, EventStatus.Published);
		int registrationId;
		await using (var arrange = database.CreateContext())
		{
			var registration = new Registration { EventId = eventId, UserId = participant.Id, CreatedAt = new DateTime(2026, 4, 10, 9, 0, 0) };
			arrange.Registrations.Add(registration);
			await arrange.SaveChangesAsync();
			registrationId = registration.Id;
		}
		using var browser = Browser(host);
		await SignInAsync(browser, ParticipantEmail);
		var token = await TokenAsync(browser, "/Registrations/Mine");

		var response = await RunWhileLockHeldAsync(database, eventId,
			item =>
			{
				if (holderMovesStartIntoPast) item.StartDateTime = new DateTime(2026, 4, 15, 8, 0, 0);
			},
			() => PostAsync(browser, $"/Registrations/Cancel/{registrationId}", new() { ["__RequestVerificationToken"] = token }));

		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		await using var verify = database.CreateContext();
		Assert.Equal(holderMovesStartIntoPast, await verify.Registrations.AnyAsync(item => item.Id == registrationId));
	}
}
