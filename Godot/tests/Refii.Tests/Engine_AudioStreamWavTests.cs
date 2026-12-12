using System;
using System.IO;
using GdUnit4;
using Refii.Audio;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The editor's WAV preview reads both byte orders.</summary>
[TestSuite]
public sealed class Engine_AudioStreamWavTests
{
	private static byte[] Wav(bool bigEndian, short[] samples)
	{
		using var ms = new MemoryStream();
		using var w = new BinaryWriter(ms);
		void U16(ushort v) { if (bigEndian) { w.Write((byte)(v >> 8)); w.Write((byte)v); } else { w.Write(v); } }
		void U32(uint v) { if (bigEndian) { w.Write((byte)(v >> 24)); w.Write((byte)(v >> 16)); w.Write((byte)(v >> 8)); w.Write((byte)v); } else { w.Write(v); } }
		w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
		w.Write((uint)(4 + 8 + 16 + 8 + samples.Length * 2));
		w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
		w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
		w.Write(16u); // chunk sizes stay little-endian
		U16(1);
		U16(2);
		U32(44100);
		U32(44100 * 4);
		U16(4);
		U16(16);
		w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
		w.Write((uint)(samples.Length * 2));
		foreach (short s in samples)
		{
			U16((ushort)s);
		}

		return ms.ToArray();
	}

	[TestCase]
	public void ABigEndianWavDecodesWithItsRateChannelsAndSamples()
	{
		short[] samples = { 1, -2, 0x1234, -0x1234 };
		AssertThat(Engine_AudioStream.TryReadRiffPcm(Wav(true, samples), out short[] pcm, out int rate, out int channels)).IsTrue();
		AssertThat(rate).IsEqual(44100);
		AssertThat(channels).IsEqual(2);
		AssertThat(pcm).IsEqual(samples);
	}

	[TestCase]
	public void ALittleEndianWavStillDecodes()
	{
		short[] samples = { 1, -2, 0x1234, -0x1234 };
		AssertThat(Engine_AudioStream.TryReadRiffPcm(Wav(false, samples), out short[] pcm, out int rate, out int channels)).IsTrue();
		AssertThat(rate).IsEqual(44100);
		AssertThat(channels).IsEqual(2);
		AssertThat(pcm).IsEqual(samples);
	}
}
