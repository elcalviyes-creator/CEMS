using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CampusEvents.Tests;

public class ProductionBootstrapTests
{
	private static ServiceProvider Services(IsolatedSqlServerDatabase database)
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(database.ConnectionString));
		services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
		return services.BuildServiceProvider();
	}

	[Fact]
	public async Task Bootstrap_EnsuresRoles_GrantsOnlyRegisteredAccounts_AndIsIdempotent()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using var provider = Services(database);
		var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
		{
			[ProductionBootstrap.AdministratorEmailsKey] = "boot-admin@example.test, missing@example.test",
			[ProductionBootstrap.OrganizerEmailsKey] = "boot-organizer@example.test"
		}).Build();

		using (var scope = provider.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			foreach (var email in new[] { "boot-admin@example.test", "boot-organizer@example.test" })
			{
				Assert.True((await users.CreateAsync(
					new ApplicationUser { UserName = email, Email = email, DisplayName = email }, "CampusTestPassword1!")).Succeeded);
			}
		}

		for (var run = 0; run < 2; run++)
		{
			using var scope = provider.CreateScope();
			await ProductionBootstrap.ApplyAsync(scope.ServiceProvider, configuration, NullLogger.Instance);
		}

		await using var db = database.CreateContext();
		Assert.Equal(2, await db.Roles.CountAsync());
		Assert.Equal(2, await db.Users.CountAsync());
		Assert.False(await db.Users.AnyAsync(user => user.Email == "missing@example.test"));

		using var verify = provider.CreateScope();
		var userManager = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var admin = await userManager.FindByEmailAsync("boot-admin@example.test");
		var organizer = await userManager.FindByEmailAsync("boot-organizer@example.test");
		Assert.Equal(new[] { RoleNames.Administrator }, await userManager.GetRolesAsync(admin!));
		Assert.Equal(new[] { RoleNames.Organizer }, await userManager.GetRolesAsync(organizer!));
		Assert.Equal(2, await db.UserRoles.CountAsync());
	}

	[Fact]
	public async Task Bootstrap_WithoutConfiguredEmails_OnlyEnsuresRoles()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		await using var provider = Services(database);
		using var scope = provider.CreateScope();
		await ProductionBootstrap.ApplyAsync(scope.ServiceProvider, new ConfigurationBuilder().Build(), NullLogger.Instance);

		await using var db = database.CreateContext();
		Assert.Equal(new[] { RoleNames.Administrator, RoleNames.Organizer },
			(await db.Roles.Select(role => role.Name!).ToListAsync()).OrderBy(name => name).ToArray());
		Assert.Empty(await db.UserRoles.ToListAsync());
	}
}
