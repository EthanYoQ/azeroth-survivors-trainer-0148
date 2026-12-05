namespace AzerothTrainer.Core;

public sealed class Feature
{
	public string Key = "";

	public string Name = "";

	public string Hotkey = "";

	public FeatureKind Kind;

	public float OnValue;

	public float OffValue;

	public float Min;

	public float Max = 10f;

	public int Decimals = 2;

	public float Step = 0.05f;

	public string Unit = "%";

	public string Hint = "";

	public bool DefaultOn;

	public bool Enabled;

	public float Value;

	public string LiveText = "";

	public string ApplyStatus = "待连接";

	public string UnavailableReason = "";

	public bool PlayerDataBlocked;

	public string PlayerDataHint = "";

	public float CurrentWrite
	{
		get
		{
			if (!Enabled)
			{
				return OffValue;
			}
			return Value;
		}
	}
}
