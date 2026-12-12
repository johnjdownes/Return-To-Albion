using GdUnit4;
using Refii.Entities;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The attachment table's read buffer: a full read may be cut short and must not drop live records.</summary>
[TestSuite]
public sealed class Engine_EntityAttachmentsReadTests
{
	/// <summary>The native copy returns at most the buffer length, so a full buffer is the only sign of truncation.</summary>
	[TestCase]
	public void AFullBufferIsPossiblyTruncatedAndGrows()
	{
		AssertThat(Engine_EntityAttachments.MayBeTruncated(255, 256)).IsFalse();
		AssertThat(Engine_EntityAttachments.MayBeTruncated(256, 256)).IsTrue();
		AssertThat(Engine_EntityAttachments.NextCapacity(100, 256)).IsEqual(256);
		AssertThat(Engine_EntityAttachments.NextCapacity(256, 256)).IsEqual(512);
		AssertThat(Engine_EntityAttachments.NextCapacity(2048, 2048)).IsEqual(4096);
		// At the cap it stops growing (the read stays possibly truncated, so the gone pass stays skipped).
		AssertThat(Engine_EntityAttachments.NextCapacity(4096, 4096)).IsEqual(4096);
	}
}
