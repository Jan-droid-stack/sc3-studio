using System.Runtime.InteropServices;
using System.Text;

namespace SC3Studio.Diagnostics;

internal static class WindowsPnp
{
    private const uint Present = 0x100;
    private const int BufferSmall = 0x1A;
    private static readonly Guid DevicePropertySet = new("A45C254E-DF1C-4EFD-8020-67D146A850E0");

    public static PnpEntity[] ReadUsbEntities()
    {
        char[] buffer;
        int result;
        do
        {
            result = CM_Get_Device_ID_List_Size(out uint size, IntPtr.Zero, Present);
            if (result != 0)
                throw new IOException($"CM_Get_Device_ID_List_Size failed (0x{result:X}).");
            buffer = new char[size];
            result = CM_Get_Device_ID_List(IntPtr.Zero, buffer, size, Present);
        } while (result == BufferSmall);
        if (result != 0)
            throw new IOException($"CM_Get_Device_ID_List failed (0x{result:X}).");

        List<PnpEntity> entities = [];
        foreach (string id in new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if (UsbId.FromDeviceId(id) is null || CM_Locate_DevNode(out uint node, id, 0) != 0)
                continue;
            string? status = CM_Get_DevNode_Status(out uint flags, out uint problem, node, 0) == 0
                ? (flags & 0x400) != 0 ? $"Problem {problem}" : (flags & 0x8) != 0 ? "OK" : "Not started"
                : null;
            entities.Add(new(ReadString(node, 14) ?? ReadString(node, 2), ReadString(node, 13),
                ReadString(node, 9), id, status));
        }
        return entities.ToArray();
    }

    // Audio endpoints can be software devnodes, so also look at their PnP parents.
    public static UsbId? FindUsbAncestor(string instanceId)
    {
        if (UsbId.FromDeviceId(instanceId) is { } direct)
            return direct;
        if (string.IsNullOrEmpty(instanceId) || CM_Locate_DevNode(out uint node, instanceId, 0) != 0)
            return null;

        var parentId = new StringBuilder(256);
        while (CM_Get_Parent(out uint parent, node, 0) == 0)
        {
            node = parent;
            if (CM_Get_Device_ID(node, parentId, parentId.Capacity, 0) == 0 &&
                UsbId.FromDeviceId(parentId.ToString()) is { } id)
                return id;
        }
        return null;
    }

    private static string? ReadString(uint node, uint propertyId)
    {
        var key = new PropertyKey(DevicePropertySet, propertyId);
        const uint stringType = 0x12;
        uint bytes = 0;
        if (CM_Get_DevNode_Property(node, ref key, out uint type, null, ref bytes, 0) != BufferSmall ||
            type != stringType)
            return null;
        var buffer = new byte[bytes];
        return CM_Get_DevNode_Property(node, ref key, out type, buffer, ref bytes, 0) == 0 && type == stringType
            ? Encoding.Unicode.GetString(buffer, 0, (int)bytes).TrimEnd('\0')
            : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PropertyKey(Guid Format, uint Id);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", ExactSpelling = true)]
    private static extern int CM_Get_Device_ID_List_Size(out uint length, IntPtr filter, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CM_Get_Device_ID_List(IntPtr filter, [Out] char[] buffer, uint length, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CM_Locate_DevNode(out uint node, string instanceId, uint flags);

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW", ExactSpelling = true)]
    private static extern int CM_Get_DevNode_Property(uint node, ref PropertyKey key, out uint type,
        [Out] byte[]? buffer, ref uint length, uint flags);

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern int CM_Get_Parent(out uint parent, uint node, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_IDW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CM_Get_Device_ID(uint node, StringBuilder instanceId, int length, uint flags);
}
