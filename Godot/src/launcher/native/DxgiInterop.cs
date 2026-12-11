using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Refii.Launcher.Native;

/// <summary>One graphics adapter as DXGI describes it (<c>DXGI_ADAPTER_DESC1</c>).</summary>
/// <param name="Description">The adapter's name.</param>
/// <param name="VendorId">PCI vendor id (0x10DE NVIDIA, 0x1002 AMD, 0x8086 Intel).</param>
/// <param name="DedicatedVideoBytes">Memory on the card itself; small (a carve-out) on an integrated GPU.</param>
/// <param name="SharedSystemBytes">System memory the adapter may borrow.</param>
/// <param name="Software">The Basic Render Driver or WARP: never the game's GPU.</param>
public readonly record struct DxgiAdapterDesc(
    string Description,
    uint VendorId,
    long DedicatedVideoBytes,
    long SharedSystemBytes,
    bool Software);

/// <summary>A DXGI output's colour description (<c>DXGI_OUTPUT_DESC1</c>), as the HDR detector reads it.</summary>
public readonly record struct DxgiOutputDesc(int ColorSpace, float MinLuminance, float MaxLuminance);

/// <summary>One adapter's local memory as the OS budgets it (<c>DXGI_QUERY_VIDEO_MEMORY_INFO</c>).</summary>
/// <param name="BudgetBytes">What the OS lets this process use before it starts paging.</param>
/// <param name="UsageBytes">What this process uses now.</param>
public readonly record struct DxgiMemoryInfo(long BudgetBytes, long UsageBytes);

/// <summary>
/// The DXGI calls the launcher and the game make on Windows: the adapters with their memory sizes and
/// OS memory budget (<c>IDXGIAdapter3::QueryVideoMemoryInfo</c>), and each output's HDR description
/// (<c>IDXGIOutput6::GetDesc1</c>) for <see cref="HdrDisplayDetector"/>.
/// </summary>
/// <remarks>
/// Calls go straight through each interface's vtable (as <see cref="NativeFilePicker"/> does) rather
/// than through runtime COM interop, which needs <c>[ComImport]</c> declarations and is not available
/// in every .NET build. Slot numbers count IUnknown's three methods and IDXGIObject's four.
/// Every pointer obtained is released before the call returns. The parsers are pure, so tests
/// read them from byte fixtures on any OS.
/// </remarks>
public static unsafe class DxgiInterop
{
    private static readonly Guid FactoryIid = new("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
    private static readonly Guid Adapter3Iid = new("645967a4-1392-4310-a798-8053ce3e93fd"); // IDXGIAdapter3
    private static readonly Guid Output6Iid = new("068346e8-aaec-4b84-add7-137f513f77a1"); // IDXGIOutput6

    private const int SlotRelease = 2;
    private const int SlotFactoryEnumAdapters1 = 12;
    private const int SlotAdapterEnumOutputs = 7;
    private const int SlotAdapterGetDesc1 = 10;
    private const int SlotAdapter3QueryVideoMemoryInfo = 14;
    private const int SlotOutput6GetDesc1 = 27;

    /// <summary>Size of <c>DXGI_ADAPTER_DESC1</c> on 64-bit Windows.</summary>
    public const int AdapterDesc1Size = 312;

    /// <summary>Size of <c>DXGI_OUTPUT_DESC1</c> on 64-bit Windows.</summary>
    public const int OutputDesc1Size = 152;

    /// <summary><c>DXGI_ADAPTER_FLAG_SOFTWARE</c>.</summary>
    private const uint AdapterFlagSoftware = 2;

    /// <summary><c>DXGI_COLOR_SPACE_RGB_FULL_G2084_NONE_P2020</c>: the desktop is in HDR10.</summary>
    public const int ColorSpaceHdr10 = 12;

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(Guid* riid, void** factory);

    /// <summary>Reads a <c>DXGI_ADAPTER_DESC1</c> laid out as 64-bit Windows lays it out.</summary>
    public static DxgiAdapterDesc ParseAdapterDesc1(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < AdapterDesc1Size)
        {
            throw new ArgumentException($"DXGI_ADAPTER_DESC1 is {AdapterDesc1Size} bytes, not {raw.Length}.", nameof(raw));
        }

        string name = Encoding.Unicode.GetString(raw[..256]);
        int end = name.IndexOf('\0');
        return new DxgiAdapterDesc(
            end < 0 ? name : name[..end],
            BinaryPrimitives.ReadUInt32LittleEndian(raw[256..]),
            (long)BinaryPrimitives.ReadUInt64LittleEndian(raw[272..]),
            (long)BinaryPrimitives.ReadUInt64LittleEndian(raw[288..]),
            (BinaryPrimitives.ReadUInt32LittleEndian(raw[304..]) & AdapterFlagSoftware) != 0);
    }

    /// <summary>Reads the colour fields of a <c>DXGI_OUTPUT_DESC1</c> laid out as 64-bit Windows lays it out.</summary>
    public static DxgiOutputDesc ParseOutputDesc1(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < OutputDesc1Size)
        {
            throw new ArgumentException($"DXGI_OUTPUT_DESC1 is {OutputDesc1Size} bytes, not {raw.Length}.", nameof(raw));
        }

        // DeviceName[32] wchar (64), RECT (16), BOOL (4), Rotation (4), HMONITOR (8), BitsPerColor (4),
        // ColorSpace (4) at 100, eight primaries (32), MinLuminance at 136, MaxLuminance at 140.
        return new DxgiOutputDesc(
            BinaryPrimitives.ReadInt32LittleEndian(raw[100..]),
            BinaryPrimitives.ReadSingleLittleEndian(raw[136..]),
            BinaryPrimitives.ReadSingleLittleEndian(raw[140..]));
    }

    /// <summary>Reads a <c>DXGI_QUERY_VIDEO_MEMORY_INFO</c> (Budget, CurrentUsage, …).</summary>
    public static DxgiMemoryInfo ParseMemoryInfo(ReadOnlySpan<byte> raw) =>
        new((long)BinaryPrimitives.ReadUInt64LittleEndian(raw), (long)BinaryPrimitives.ReadUInt64LittleEndian(raw[8..]));

    /// <summary>Every hardware adapter, in DXGI's order (the first is the one the desktop runs on), with its local memory budget when IDXGIAdapter3 answers.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static List<(DxgiAdapterDesc Desc, DxgiMemoryInfo? Memory)> Adapters()
    {
        var found = new List<(DxgiAdapterDesc, DxgiMemoryInfo?)>();
        ForEachAdapter(adapter =>
        {
            byte* desc = stackalloc byte[AdapterDesc1Size];
            void** vtbl = *(void***)adapter;
            var getDesc1 = (delegate* unmanaged[Stdcall]<void*, byte*, int>)vtbl[SlotAdapterGetDesc1];
            if (getDesc1(adapter, desc) < 0)
            {
                return true;
            }

            DxgiAdapterDesc parsed = ParseAdapterDesc1(new ReadOnlySpan<byte>(desc, AdapterDesc1Size));
            if (!parsed.Software)
            {
                found.Add((parsed, QueryLocalMemory(adapter)));
            }

            return true;
        });
        return found;
    }

    /// <summary>Every output's colour description, adapter by adapter; empty when DXGI 1.6 is not there.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static List<DxgiOutputDesc> Outputs()
    {
        var found = new List<DxgiOutputDesc>();
        ForEachAdapter(adapter =>
        {
            void** vtbl = *(void***)adapter;
            var enumOutputs = (delegate* unmanaged[Stdcall]<void*, uint, void**, int>)vtbl[SlotAdapterEnumOutputs];
            void* output = null;
            byte* desc = stackalloc byte[OutputDesc1Size];
            for (uint index = 0; enumOutputs(adapter, index, &output) >= 0 && output != null; ++index)
            {
                void* output6 = null;
                Guid iid = Output6Iid;
                if (Marshal.QueryInterface((IntPtr)output, in iid, out IntPtr queried) >= 0)
                {
                    output6 = (void*)queried;
                    var getDesc1 = (delegate* unmanaged[Stdcall]<void*, byte*, int>)(*(void***)output6)[SlotOutput6GetDesc1];
                    if (getDesc1(output6, desc) >= 0)
                    {
                        found.Add(ParseOutputDesc1(new ReadOnlySpan<byte>(desc, OutputDesc1Size)));
                    }

                    Release(output6);
                }

                Release(output);
                output = null;
            }

            return true;
        });
        return found;
    }

    /// <summary>Calls <paramref name="visit"/> with each adapter (released afterwards) until it answers false.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void ForEachAdapter(AdapterVisitor visit)
    {
        void* factory = null;
        Guid iid = FactoryIid;
        if (CreateDXGIFactory1(&iid, &factory) < 0 || factory == null)
        {
            return;
        }

        try
        {
            var enumAdapters1 = (delegate* unmanaged[Stdcall]<void*, uint, void**, int>)(*(void***)factory)[SlotFactoryEnumAdapters1];
            void* adapter = null;
            for (uint index = 0; enumAdapters1(factory, index, &adapter) >= 0 && adapter != null; ++index)
            {
                bool more;
                try
                {
                    more = visit(adapter);
                }
                finally
                {
                    Release(adapter);
                    adapter = null;
                }

                if (!more)
                {
                    break;
                }
            }
        }
        finally
        {
            Release(factory);
        }
    }

    private delegate bool AdapterVisitor(void* adapter);

    /// <summary>The adapter's local (on-card) segment, or null below Windows 10 where IDXGIAdapter3 is missing.</summary>
    private static DxgiMemoryInfo? QueryLocalMemory(void* adapter)
    {
        Guid iid = Adapter3Iid;
        if (Marshal.QueryInterface((IntPtr)adapter, in iid, out IntPtr queried) < 0)
        {
            return null;
        }

        void* adapter3 = (void*)queried;
        try
        {
            byte* info = stackalloc byte[32];
            var query = (delegate* unmanaged[Stdcall]<void*, uint, int, byte*, int>)(*(void***)adapter3)[SlotAdapter3QueryVideoMemoryInfo];
            // Node 0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL.
            return query(adapter3, 0, 0, info) >= 0 ? ParseMemoryInfo(new ReadOnlySpan<byte>(info, 32)) : null;
        }
        finally
        {
            Release(adapter3);
        }
    }

    private static void Release(void* unknown)
    {
        if (unknown != null)
        {
            ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)unknown)[SlotRelease])(unknown);
        }
    }
}
