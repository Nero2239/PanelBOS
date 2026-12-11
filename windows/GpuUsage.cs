using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace PhoneBox;

sealed partial class GpuUsage : IDisposable
{
    const uint MoreData = 0x800007D2;
    readonly IntPtr query;
    readonly IntPtr counter;

    public GpuUsage()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out query) == 0 &&
            PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out counter) == 0)
            PdhCollectQueryData(query);
    }

    public int? Read()
    {
        if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return null;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out _, IntPtr.Zero) != MoreData ||
            size is 0 or > 4_000_000) return null;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out var count, buffer) != 0) return null;
            var engines = new Dictionary<string, double>(StringComparer.Ordinal);
            for (var index = 0; index < count; index++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + index * Marshal.SizeOf<CounterItem>());
                if (item.Status > 1 || !double.IsFinite(item.Value)) continue;
                var name = Marshal.PtrToStringUni(item.Name) ?? "";
                var engine = EngineId().Match(name);
                if (engine.Success)
                    engines[engine.Value] = engines.GetValueOrDefault(engine.Value) + Math.Max(0, item.Value);
            }
            // Cada motor puede tener varias entradas (una por proceso), igual que en el Administrador de tareas.
            return engines.Count == 0 ? null : WindowsSystem.Percent(engines.Values.Max());
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (query != IntPtr.Zero) PdhCloseQuery(query);
    }

    [GeneratedRegex(@"luid_[^_]+_[^_]+_phys_\d+_eng_\d+")]
    private static partial Regex EngineId();

    [StructLayout(LayoutKind.Sequential)]
    struct CounterItem
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string? source, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr items);
}
