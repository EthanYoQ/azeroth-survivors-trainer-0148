using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AzerothTrainer.Core;

public static class SaveCrypto
{
	public sealed class SaveBlob
	{
		public byte[] Seed;

		public byte[] Ct;

		public byte[] Tag;

		public string Plaintext = "";
	}

	public static readonly byte[] Key = Convert.FromHexString(ItemCatalog.KeyHex);

	private static byte[] Hmac(params byte[][] parts)
	{
		using HMACSHA1 hMACSHA = new HMACSHA1(Key);
		foreach (byte[] array in parts)
		{
			hMACSHA.TransformBlock(array, 0, array.Length, null, 0);
		}
		hMACSHA.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
		return hMACSHA.Hash;
	}

	public static SaveBlob Load(string path)
	{
		string text = File.ReadAllText(path).Trim();
		if (!text.StartsWith("RSE1:"))
		{
			throw new InvalidDataException("不是 RSE1 存档格式");
		}
		byte[] array = Convert.FromBase64String(text.Substring(5));
		if (array.Length < 36)
		{
			throw new InvalidDataException("存档过短");
		}
		SaveBlob saveBlob = new SaveBlob
		{
			Seed = array[..16],
			Ct = array[16..^20],
			Tag = array[^20..]
		};
		if (!((ReadOnlySpan<byte>)Hmac(Encoding.ASCII.GetBytes("tag"), saveBlob.Seed, saveBlob.Ct)).SequenceEqual((ReadOnlySpan<byte>)saveBlob.Tag))
		{
			throw new InvalidDataException("tag 校验失败 (存档损坏或版本变化)");
		}
		saveBlob.Plaintext = Decrypt(saveBlob.Seed, saveBlob.Ct);
		return saveBlob;
	}

	public static string Decrypt(byte[] seed, byte[] ct)
	{
		byte[] array = new byte[ct.Length];
		int num = 0;
		int num2 = 0;
		while (num < ct.Length)
		{
			byte[] array2 = Hmac(Encoding.ASCII.GetBytes("ks"), seed, BitConverter.GetBytes((long)num2));
			for (int i = 0; i < 20 && num + i < ct.Length; i++)
			{
				array[num + i] = (byte)(ct[num + i] ^ array2[i]);
			}
			num += 20;
			num2++;
		}
		return Encoding.UTF8.GetString(array);
	}

	public static string Save(string path, string plaintext, bool backup = true, bool verify = true)
	{
		string text = null;
		if (backup && File.Exists(path))
		{
			text = path + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
			File.Copy(path, text, overwrite: true);
		}
		byte[] bytes = RandomNumberGenerator.GetBytes(16);
		byte[] bytes2 = Encoding.UTF8.GetBytes(plaintext);
		byte[] array = new byte[bytes2.Length];
		int num = 0;
		int num2 = 0;
		while (num < bytes2.Length)
		{
			byte[] array2 = Hmac(Encoding.ASCII.GetBytes("ks"), bytes, BitConverter.GetBytes((long)num2));
			for (int i = 0; i < 20 && num + i < bytes2.Length; i++)
			{
				array[num + i] = (byte)(bytes2[num + i] ^ array2[i]);
			}
			num += 20;
			num2++;
		}
		byte[] sourceArray = Hmac(Encoding.ASCII.GetBytes("tag"), bytes, array);
		byte[] array3 = new byte[16 + array.Length + 20];
		Array.Copy(bytes, 0, array3, 0, 16);
		Array.Copy(array, 0, array3, 16, array.Length);
		Array.Copy(sourceArray, 0, array3, 16 + array.Length, 20);
		File.WriteAllText(path, "RSE1:" + Convert.ToBase64String(array3));
		if (verify && Load(path).Plaintext != plaintext)
		{
			if (text != null)
			{
				try
				{
					File.Copy(text, path, overwrite: true);
				}
				catch
				{
				}
				throw new InvalidOperationException("写回校验失败: 回读内容不一致, 已自动回滚到备份。");
			}
			throw new InvalidOperationException("写回校验失败: 回读内容不一致 (无可回滚备份!)。");
		}
		return text ?? "";
	}
}
