using System.Linq;

namespace AzerothTrainer.Core;

public static class ProgressionCatalog
{
	public sealed record Zone(string Id, string Name, string Gear);

	public sealed record Stat(string Id, string Name);

	public static readonly Zone[] Zones = new Zone[13]
	{
		new Zone("elwynn", "艾尔文森林", "普通"),
		new Zone("duskwood", "暮色森林", "普通"),
		new Zone("wsg", "战歌峡谷", "优秀"),
		new Zone("ungoro", "安戈洛环形山", "优秀"),
		new Zone("ab", "阿拉希盆地", "精良"),
		new Zone("feralas", "菲拉斯", "精良"),
		new Zone("arena", "古拉巴什竞技场", "史诗"),
		new Zone("sm", "血色修道院", "史诗"),
		new Zone("av", "奥特兰克山谷", "PvP"),
		new Zone("brm", "黑石山", "PvP"),
		new Zone("scholomance", "通灵学院", "T0.5"),
		new Zone("aq", "安其拉之门", "传说"),
		new Zone("naxx", "纳克萨玛斯", "传说")
	};

	public static readonly Zone[] LegacyZones = Zones.Where((Zone z) => z.Id != "scholomance").ToArray();

	public static readonly Stat[] Stats = new Stat[8]
	{
		new Stat("kills", "累计击杀"),
		new Stat("gold", "累计金币"),
		new Stat("bosses", "击杀首领"),
		new Stat("guardians", "击杀守护者"),
		new Stat("caches", "购买宝箱"),
		new Stat("runs", "冒险次数"),
		new Stat("wins", "胜利次数"),
		new Stat("marks", "累计获得印记")
	};
}
