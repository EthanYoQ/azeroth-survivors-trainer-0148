namespace AzerothTrainer.Core;

public sealed record PlayerSnapshot(string Sha, int Pid, long Started, ulong Address, int MaxHp, byte[] Data);
