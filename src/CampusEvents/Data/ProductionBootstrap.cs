using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Data;

/// <summary>
/// Production-safe, idempotent role bootstrap. It ensures the application roles exist and grants
/// them only to accounts that were already registered through /Account/Register and are named in
/// protected host configuration (Bootstrap:AdministratorEmails / Bootstrap:OrganizerEmails).
/// It never creates accounts, never reads or stores passwords and exposes no endpoint.
/// </summary>
public static class ProductionBootstrap
{
	public const string AdministratorEmailsKey = "Bootstrap:AdministratorEmails";
	public const string OrganizerEmailsKey = "Bootstrap:OrganizerEmails";

	public static async Task ApplyAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
	{
		var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
		var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

		foreach (var roleName in new[] { RoleNames.Organizer, RoleNames.Administrator })
		{
			if (!await roleManager.RoleExistsAsync(roleName))
			{
				var created = await roleManager.CreateAsync(new IdentityRole(roleName));
				if (!created.Succeeded)
				{
					throw new InvalidOperationException($"The {roleName} role could not be created.");
				}
			}
		}

		await GrantAsync(userManager, logger, configuration[AdministratorEmailsKey], RoleNames.Administrator);
		await GrantAsync(userManager, logger, configuration[OrganizerEmailsKey], RoleNames.Organizer);
	}

	private static async Task GrantAsync(UserManager<ApplicationUser> userManager, ILogger logger, string? emails, string roleName)
	{
		if (string.IsNullOrWhiteSpace(emails)) return;

		foreach (var email in emails.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			var user = await userManager.FindByEmailAsync(email);
			if (user is null)
			{
				// The address itself is not logged: it may identify a person.
				logger.LogWarning("Bootstrap role {Role}: a configured account is not registered yet; nothing was created.", roleName);
				continue;
			}

			if (await userManager.IsInRoleAsync(user, roleName)) continue;

			var result = await userManager.AddToRoleAsync(user, roleName);
			logger.LogInformation(
				"Security action {Action} by {ActorId} on User/{TargetId}: {Outcome}; trace {TraceId}",
				"Bootstrap" + roleName + "Grant", "host-configuration", user.Id,
				result.Succeeded ? "Succeeded" : "Failed", "startup");
		}
	}
}
