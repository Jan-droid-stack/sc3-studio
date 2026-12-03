using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using HidSharp.Reports;

namespace SC3Studio.Diagnostics;

internal readonly record struct UsbId(int Vid, int Pid)
{
    private static readonly Regex Pattern = new(
        @"(?:^|[\\#])VID_([0-9A-F]{4})&PID_([0-9A-F]{4})(?=[&\\#]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static UsbId? FromDeviceId(string? value)
    {
        var match = Pattern.Match(value ?? "");
        return match.Success
            ? new(Convert.ToInt32(match.Groups[1].Value, 16), Convert.ToInt32(match.Groups[2].Value, 16))
            : null;
    }

    public override string ToString() => $"VID_{Vid:X4}&PID_{Pid:X4}";
}

internal readonly record struct HidUsage(int UsagePage, int Usage)
{
    public override string ToString() => $"0x{UsagePage:X4}:0x{Usage:X4}";
}

internal sealed record HidField(int BitSize, int Count, HidUsage[] Usages);
internal sealed record HidReportLayout(string Type, byte Id, int LengthBytes, int PayloadBits, HidField[] Fields);
internal sealed record HidCollection(string Type, HidUsage[] Usages, HidCollection[] Children);
internal sealed record HidDescriptor(
    string Source, string Hex, HidCollection[] Collections, HidReportLayout[] Reports)
{
    public static HidDescriptor Parse(byte[] bytes)
    {
        var descriptor = new ReportDescriptor(bytes);
        return new("Windows HID preparsed data (reconstructed by HidSharp)", Convert.ToHexString(bytes),
            descriptor.DeviceItems.Select(FormatCollection).ToArray(),
            descriptor.Reports.Select(report => new HidReportLayout(
                report.ReportType.ToString(), report.ReportID, report.Length,
                report.DataItems.Sum(item => item.TotalBits),
                report.DataItems.Select(item => new HidField(
                    item.ElementBits, item.ElementCount, FormatUsages(item.Usages))).ToArray())).ToArray());
    }

    private static HidCollection FormatCollection(DescriptorCollectionItem collection) =>
        new(collection.CollectionType.ToString(), FormatUsages(collection.Usages),
            collection.ChildItems.OfType<DescriptorCollectionItem>().Select(FormatCollection).ToArray());

    private static HidUsage[] FormatUsages(Indexes indexes) => indexes.GetAllValues()
        .Select(value => new HidUsage((int)(value >> 16), (int)(value & 0xFFFF))).ToArray();
}

internal static class DiagnosticData
{
    public static bool MatchesName(string? name) =>
        name?.Contains("SC3", StringComparison.OrdinalIgnoreCase) == true ||
        name?.Contains("fifine", StringComparison.OrdinalIgnoreCase) == true;

    public static bool AudioHasPresentHardware(string state, bool hasPresentUsbNode) =>
        state is "Active" or "Disabled" || hasPresentUsbNode;

    public static int[] ChangedIndexes(ReadOnlySpan<byte> previous, ReadOnlySpan<byte> current)
    {
        List<int> changed = [];
        for (int i = 0; i < Math.Max(previous.Length, current.Length); i++)
        {
            if (i >= previous.Length || i >= current.Length || previous[i] != current[i])
                changed.Add(i);
        }
        return changed.ToArray();
    }

    public static readonly JsonSerializerOptions EventJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

internal readonly record struct EventTime(DateTimeOffset Timestamp, double ElapsedMs);

internal abstract record DiagnosticEvent(DateTimeOffset Timestamp, double ElapsedMs)
{
    public abstract string Type { get; }
}

internal sealed record HidInputEvent(
    [property: JsonIgnore] EventTime Time, string InterfacePath, int[] UsagePages, byte ReportId,
    int Length, string Hex, int[] ChangedIndexes)
    : DiagnosticEvent(Time.Timestamp, Time.ElapsedMs)
{
    public override string Type => "hid";
}

internal sealed record AudioBlockEvent(
    [property: JsonIgnore] EventTime Time, string DeviceId, double RmsDbfs, double[] PeaksHz)
    : DiagnosticEvent(Time.Timestamp, Time.ElapsedMs)
{
    public override string Type => "audio";
}

internal sealed record MarkerEvent([property: JsonIgnore] EventTime Time, string Action, string Label)
    : DiagnosticEvent(Time.Timestamp, Time.ElapsedMs)
{
    public override string Type => "marker";
}
