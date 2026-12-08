namespace CampusEvents.Security;

/// <summary>Configurable lab budget for anonymous Login/Register POSTs (Lesson 9, OPS-ACCOUNT).</summary>
public sealed class AccountPostRateLimitOptions
{
	public const string SectionName = "RateLimiting:AccountPost";
	public const string PolicyName = "account-post";

	public int PermitLimit { get; set; } = 5;

	public int WindowSeconds { get; set; } = 60;
}
