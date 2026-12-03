using System.Management;
using System.Runtime.Versioning;
using System.Text;
using HidSharp;
using NAudio.CoreAudioApi;

namespace SC3Studio.Diagnostics;

internal sealed record HidInterface(
    int Vid, int Pid, string? Manufacturer, string? Product, string? Serial, string Path,
    int? MaxInputReportLength, int? MaxOutputReportLength, int? MaxFeatureReportLength,
    bool IsCandidate = false, HidDescriptor? Descriptor = null);

internal sealed record PnpEntity(string? Name, string? Manufacturer, string? Class, string DeviceId, string? Status);
internal sealed record AudioFormat(int SampleRate, int Channels, int BitsPerSample);
internal sealed record AudioEndpoint(
    string FriendlyName, string State, string Direction, string DeviceId, AudioFormat? MixFormat, UsbId? UsbId);

internal sealed record Inventory(UsbId[] CandidateUsbIds, HidInterface[] Hid, PnpEntity[] Pnp, AudioEndpoint[] Audio)
{
    public bool Found => CandidateUsbIds.Length > 0 || Audio.Length > 0;

    public string Format()
    {
        var text = new StringBuilder();
        text.AppendLine(Found
            ? $"SC3 candidates: {string.Join(", ", CandidateUsbIds.AsEnumerable().Select(id => id.ToString()).DefaultIfEmpty("matched by audio endpoint name"))}"
            : "No SC3 found.");
        text.AppendLine().AppendLine($"HID devices ({Hid.Length})");
        foreach (var hid in Hid)
        {
            text.AppendLine($"  {hid.Vid:X4}:{hid.Pid:X4}  {hid.Manufacturer ?? "?"} / {hid.Product ?? "?"}  serial {hid.Serial ?? "unavailable"}{(hid.IsCandidate ? "  [SC3 candidate]" : "")}");
            text.AppendLine($"    {hid.Path}");
            text.AppendLine($"    Maximum report bytes (input/output/feature): {hid.MaxInputReportLength?.ToString() ?? "?"}/{hid.MaxOutputReportLength?.ToString() ?? "?"}/{hid.MaxFeatureReportLength?.ToString() ?? "?"}");
            if (hid.IsCandidate && hid.Descriptor is null)
                text.AppendLine("    Descriptor unavailable.");
            if (hid.Descriptor is not { } descriptor)
                continue;

            text.AppendLine($"    Descriptor hex ({descriptor.Source}): {descriptor.Hex}");
            foreach (var collection in descriptor.Collections)
                AppendCollection(text, collection, "    ");
            foreach (var report in descriptor.Reports)
            {
                text.AppendLine($"    {report.Type} report ID 0x{report.Id:X2}: {report.LengthBytes} bytes including ID slot, {report.PayloadBits} payload bits");
                foreach (var field in report.Fields)
                    text.AppendLine($"      {field.Count} x {field.BitSize} bits  page:usage {string.Join(", ", field.Usages.AsEnumerable())}");
            }
        }

        text.AppendLine().AppendLine($"SC3 PnP entities ({Pnp.Length})");
        foreach (var entity in Pnp)
            text.AppendLine($"  {entity.Name ?? "?"}  class {entity.Class ?? "?"}  status {entity.Status ?? "?"}\n    {entity.DeviceId}");

        text.AppendLine().AppendLine($"SC3 audio endpoints ({Audio.Length})");
        foreach (var endpoint in Audio)
        {
            string format = endpoint.MixFormat is { } mix
                ? $"{mix.SampleRate} Hz, {mix.Channels} channels, {mix.BitsPerSample} bits"
                : "unavailable";
            text.AppendLine($"  {endpoint.Direction}  {endpoint.FriendlyName}  {endpoint.State}  mix format {format}");
            text.AppendLine($"    {endpoint.DeviceId}");
        }
        return text.ToString();
    }

    private static void AppendCollection(StringBuilder text, HidCollection collection, string indent)
    {
        text.AppendLine($"{indent}{collection.Type} collection  page:usage {string.Join(", ", collection.Usages.AsEnumerable())}");
        foreach (var child in collection.Children)
            AppendCollection(text, child, indent + "  ");
    }
}

[SupportedOSPlatform("windows")]
internal static class DeviceInventory
{
    public static Inventory Read(UsbId? usbOverride, Action<string> error)
    {
        var devices = ReadOrDefault(() => DeviceList.Local.GetHidDevices().ToArray(),
            "HID enumeration", error) ?? [];
        var hid = devices.Select(device =>
        {
            var path = device.DevicePath;
            return new HidInterface(device.VendorID, device.ProductID,
                ReadHidString(device.GetManufacturer, $"HID manufacturer ({path})", error),
                ReadHidString(device.GetProductName, $"HID product ({path})", error),
                ReadHidString(device.GetSerialNumber, $"HID serial ({path})", error), path,
                ReadLength(device.GetMaxInputReportLength, $"HID input length ({path})", error),
                ReadLength(device.GetMaxOutputReportLength, $"HID output length ({path})", error),
                ReadLength(device.GetMaxFeatureReportLength, $"HID feature length ({path})", error));
        }).ToArray();
        var pnp = ReadOrDefault(ReadPnp, "Win32_PnPEntity inventory", error) ??
            ReadOrDefault(WindowsPnp.ReadUsbEntities, "Configuration Manager PnP inventory", error) ?? [];
        var ids = new HashSet<UsbId>();
        if (usbOverride is { } selected)
        {
            if (hid.Any(item => new UsbId(item.Vid, item.Pid) == selected)
                || pnp.Any(item => UsbId.FromDeviceId(item.DeviceId) == selected))
                ids.Add(selected);
        }
        else
        {
            foreach (var item in hid)
            {
                if (DiagnosticData.MatchesName(item.Product) || DiagnosticData.MatchesName(item.Manufacturer))
                    ids.Add(new(item.Vid, item.Pid));
            }
            foreach (var entity in pnp)
            {
                if (UsbId.FromDeviceId(entity.DeviceId) is { } id &&
                    (DiagnosticData.MatchesName(entity.Name) || DiagnosticData.MatchesName(entity.Manufacturer)))
                    ids.Add(id);
            }
        }

        var presentUsbIds = pnp.Select(item => UsbId.FromDeviceId(item.DeviceId)).OfType<UsbId>()
            .Concat(hid.Select(item => new UsbId(item.Vid, item.Pid))).ToHashSet();
        var audio = ReadOrDefault(() => ReadAudio(usbOverride, ids, presentUsbIds, error),
            "Core Audio enumeration", error) ?? [];
        for (int i = 0; i < hid.Length; i++)
        {
            if (!ids.Contains(new(hid[i].Vid, hid[i].Pid)))
                continue;

            string path = hid[i].Path;
            var descriptorBytes = ReadOrDefault(devices[i].GetRawReportDescriptor, $"HID descriptor ({path})", error);
            var descriptor = descriptorBytes is null ? null :
                ReadOrDefault(() => HidDescriptor.Parse(descriptorBytes), $"Parse HID descriptor ({path})", error)
                ?? new HidDescriptor("Windows HID preparsed data (reconstructed by HidSharp)",
                    Convert.ToHexString(descriptorBytes), [], []);
            hid[i] = hid[i] with { IsCandidate = true, Descriptor = descriptor };
        }

        return new(ids.OrderBy(id => id.Vid).ThenBy(id => id.Pid).ToArray(), hid,
            pnp.Where(item => UsbId.FromDeviceId(item.DeviceId) is { } id && ids.Contains(id)).ToArray(), audio);
    }

    private static PnpEntity[] ReadPnp()
    {
        using var searcher = new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"),
            new ObjectQuery("SELECT Name, Manufacturer, PNPClass, DeviceID, Status FROM Win32_PnPEntity WHERE Present = TRUE"),
            new System.Management.EnumerationOptions { Rewindable = false, Timeout = TimeSpan.FromSeconds(5) });
        using var results = searcher.Get();
        var entities = new List<PnpEntity>();
        foreach (ManagementBaseObject item in results)
        {
            using (item)
            {
                if (item["DeviceID"] is string id)
                    entities.Add(new(item["Name"] as string, item["Manufacturer"] as string,
                        item["PNPClass"] as string, id, item["Status"] as string));
            }
        }
        return entities.ToArray();
    }

    private static AudioEndpoint[] ReadAudio(
        UsbId? usbOverride, HashSet<UsbId> ids, HashSet<UsbId> presentUsbIds, Action<string> error)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var devices = enumerator.EnumerateAudioEndPoints(DataFlow.All, DeviceState.All);
        List<AudioEndpoint> endpoints = [];
        HashSet<string> byName = [];
        for (int i = 0; i < devices.Count; i++)
        {
            try
            {
                using var device = devices[i];
                string deviceId = device.ID;
                string name = device.FriendlyName;
                string state = device.State.ToString();
                UsbId? id = WindowsPnp.FindUsbAncestor(device.InstanceId) ??
                    WindowsPnp.FindUsbAncestor($@"SWD\MMDEVAPI\{deviceId}");
                bool present = DiagnosticData.AudioHasPresentHardware(state,
                    id is { } linked && presentUsbIds.Contains(linked));
                if (present && usbOverride is null &&
                    (DiagnosticData.MatchesName(name) || DiagnosticData.MatchesName(device.DeviceFriendlyName)))
                    byName.Add(deviceId);
                if (present && id is { } usb && (byName.Contains(deviceId) || usb == usbOverride))
                    ids.Add(usb);
                endpoints.Add(new(name, state, device.DataFlow.ToString(), deviceId, null, id));
            }
            catch (Exception ex)
            {
                error($"Audio endpoint #{i}: {ex.Message}");
            }
        }

        return endpoints.Where(endpoint => byName.Contains(endpoint.DeviceId) ||
                endpoint.UsbId is { } id && ids.Contains(id))
            .Select(endpoint => endpoint with
            {
                MixFormat = ReadOrDefault(() =>
                {
                    using var device = enumerator.GetDevice(endpoint.DeviceId);
                    using var client = device.CreateAudioClient();
                    var format = client.MixFormat;
                    return new AudioFormat(format.SampleRate, format.Channels, format.BitsPerSample);
                }, $"Mix format ({endpoint.FriendlyName}, {endpoint.State}, {endpoint.DeviceId})", error)
            }).ToArray();
    }

    private static T? ReadOrDefault<T>(Func<T> read, string context, Action<string> error)
    {
        try { return read(); }
        catch (Exception ex)
        {
            error($"{context}: {ex.Message}");
            return default;
        }
    }

    private static int? ReadLength(Func<int> read, string context, Action<string> error) =>
        ReadOrDefault<int?>(() => read(), context, error);

    private static string? ReadHidString(Func<string> read, string context, Action<string> error) =>
        ReadOrDefault(() =>
        {
            var value = read();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }, context, error);
}
