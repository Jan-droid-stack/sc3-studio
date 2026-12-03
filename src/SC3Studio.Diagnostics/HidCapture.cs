using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SC3Studio.Diagnostics;

internal static class HidCapture
{
    private const uint GenericRead = 0x80000000;
    private const uint ShareReadWrite = 0x00000003;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;

    public static async Task ReadAsync(HidInterface device, DiagnosticLog log, CancellationToken token)
    {
        bool opened = false;
        try
        {
            token.ThrowIfCancellationRequested();
            using var handle = CreateFile(device.Path, GenericRead, ShareReadWrite, IntPtr.Zero,
                OpenExisting, Overlapped, IntPtr.Zero);
            if (handle.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            opened = true;
            log.OpenedHid();
            int[] usagePages = device.Descriptor?.Collections.SelectMany(collection => collection.Usages)
                .Select(usage => usage.UsagePage).Distinct().ToArray() ?? [];
            int? length = device.MaxInputReportLength;
            if ((usagePages.Length == 0 || length is null) && ReadCaps(handle) is { } caps)
            {
                if (usagePages.Length == 0)
                    usagePages = [caps.UsagePage];
                length ??= caps.InputReportByteLength;
            }
            if (length == 0)
                return;
            if (length is null)
                throw new IOException("No input report length available.");

            using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 1, isAsync: true);
            var bytes = new byte[length.Value];
            var previous = new byte[bytes.Length];
            int previousLength = 0;
            while (!token.IsCancellationRequested)
            {
                int count = await stream.ReadAsync(bytes.AsMemory(), token);
                if (count == 0)
                    throw new IOException("End of input stream. The device may have been unplugged.");

                int[] changed = previousLength == 0 ? [] :
                    DiagnosticData.ChangedIndexes(previous.AsSpan(0, previousLength), bytes.AsSpan(0, count));
                string hex = Convert.ToHexString(bytes.AsSpan(0, count));
                log.Write(time => new HidInputEvent(time, device.Path, usagePages, bytes[0], count, hex, changed));
                bytes.AsSpan(0, count).CopyTo(previous);
                previousLength = count;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            string action = opened ? "input stopped (possibly unplugged)" : "could not open for shared reading";
            log.Error($"HID {action} ({device.Path}): {ex.Message}");
        }
    }

    private static HidCaps? ReadCaps(SafeFileHandle handle)
    {
        if (!HidD_GetPreparsedData(handle, out IntPtr data))
            return null;
        try { return HidP_GetCaps(data, out var caps) == 0x00110000 ? caps : null; }
        finally { HidD_FreePreparsedData(data); }
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct HidCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("hid.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);

    [DllImport("hid.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll", ExactSpelling = true)]
    private static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);
}
