namespace AzerothTrainer.Core;

public sealed class Perk
{
	public string Id = "";

	public string En = "";

	public string Zh = "";

	public string Desc = "";

	public int OfficialMax = 3;

	public bool IsCounter;

	public string Unlock = "";

	public int MaxEdit => OfficialMax;

	public override string ToString()
	{
		return Zh;
	}
}
