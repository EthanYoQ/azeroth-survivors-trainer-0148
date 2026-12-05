using System;

namespace AzerothTrainer.Core;

public sealed record AchievementDirectory(AchievementEntry[] Entries, int ReadCount, string Detail)
{
	public string GameHash { get; init; } = "";

	public static AchievementDirectory Empty(string reason)
	{
		return new AchievementDirectory(Array.Empty<AchievementEntry>(), 0, reason);
	}
}
