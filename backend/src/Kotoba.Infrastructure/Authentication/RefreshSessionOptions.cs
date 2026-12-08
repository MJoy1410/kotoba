namespace Kotoba.Infrastructure.Authentication;

public sealed class RefreshSessionOptions
{
    public const string SectionName = "RefreshSession";
    public int LifetimeDays { get; set; } = 7;
}
