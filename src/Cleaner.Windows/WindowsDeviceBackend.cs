using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Cleaner.Core;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Cleaner.Windows;

internal sealed class WindowsDeviceBackend : IDeviceBackend
{
    public IReadOnlyList<DeviceInfo> GetSnapshot()
    {
        // Omitting DIGCF_PRESENT includes ghost/non-present records.
        using var set = Native.SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, 0x4);
        if (set.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error(), L.T("BackendOpen"));
        var devices = new List<DeviceInfo>();
        for (uint index = 0; ; index++)
        {
            var data = new Native.DeviceInfoData { Size = (uint)Marshal.SizeOf<Native.DeviceInfoData>() };
            if (!Native.SetupDiEnumDeviceInfo(set, index, ref data))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == 259) break; // ERROR_NO_MORE_ITEMS is the only normal end.
                throw new Win32Exception(error, L.T("BackendEnumeration"));
            }
            var id = new StringBuilder(4096);
            if (!Native.SetupDiGetDeviceInstanceIdW(set, ref data, id, id.Capacity, out _))
                throw new Win32Exception(Marshal.GetLastWin32Error(), L.T("BackendId"));
            bool? present = ReadBool(set, ref data, Native.IsPresent);
            var problem = ReadRawProperty(set, ref data, Native.ProblemCode);
            uint? problemCode = problem.Success ? DevicePropertyDecoder.NonNegativeInt32(problem.Type, problem.Bytes) : null;
            var (configFlags, flagsDiagnostic) = ReadConfigFlags(set, ref data);
            devices.Add(new DeviceInfo(id.ToString(),
                ReadRegistryString(set, ref data, 12) ?? ReadRegistryString(set, ref data, 0) ?? id.ToString(),
                ReadRegistryString(set, ref data, 7) ?? "", data.ClassGuid,
                present, problemCode, configFlags,
                ReadString(set, ref data, Native.Parent))
            {
                ProblemCodeUnavailableForPhantom = present == false && !problem.Success &&
                    problem.Error is 1168 or 433 or unchecked((int)0xe000020b),
                BusTypeGuid = ReadGuid(set, ref data, Native.BusTypeGuid),
                EnumeratorName = ReadString(set, ref data, Native.EnumeratorName) ?? ReadRegistryString(set, ref data, 22),
                LocationPaths = ReadStringList(set, ref data, Native.LocationPaths),
                ReadDiagnostics = $"ProblemCode: success={problem.Success}, type=0x{problem.Type:X}, " +
                    $"bytes={problem.Bytes.Length}, win32={problem.Error}. {flagsDiagnostic}"
            });
        }
        return devices;
    }

    public async Task<NativeRemoval> RemoveAsync(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId) || instanceId.Contains('\0'))
            throw new ArgumentException(L.T("InvalidId"), nameof(instanceId));
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.GetEncoding((int)Native.GetOEMCP()),
            StandardErrorEncoding = Encoding.GetEncoding((int)Native.GetOEMCP())
        };
        // Exactly one instance ID. No /subtree, /force, /reboot or /delete-driver.
        info.ArgumentList.Add("/remove-device");
        info.ArgumentList.Add(instanceId);
        using var process = Process.Start(info) ?? throw new InvalidOperationException(L.T("StartPnpFailed"));
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new(process.ExitCode, (await stdout) + Environment.NewLine + (await stderr));
    }

    private sealed record PropertyRead(bool Success, uint Type, byte[] Bytes, int Error);

    private static PropertyRead ReadRawProperty(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data,
        Native.DevicePropertyKey key)
    {
        var buffer = new byte[16384];
        bool success = Native.SetupDiGetDevicePropertyW(set, ref data, ref key, out uint type,
            buffer, (uint)buffer.Length, out uint size, 0);
        int error = success ? 0 : Marshal.GetLastWin32Error();
        return new(success && size <= buffer.Length, type,
            success && size <= buffer.Length ? buffer.AsSpan(0, (int)size).ToArray() : [], error);
    }

    private static byte[]? ReadProperty(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data,
        Native.DevicePropertyKey key, uint expectedType)
    {
        var result = ReadRawProperty(set, ref data, key);
        return result.Success && result.Type == expectedType ? result.Bytes : null;
    }

    private static bool? ReadBool(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data,
        Native.DevicePropertyKey key)
    {
        var bytes = ReadProperty(set, ref data, key, 0x11); // DEVPROP_TYPE_BOOLEAN
        return bytes is { Length: 1 } ? bytes[0] != 0 : null;
    }

    private static string? ReadString(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data,
        Native.DevicePropertyKey key)
    {
        var bytes = ReadProperty(set, ref data, key, 0x12); // DEVPROP_TYPE_STRING
        return bytes is { Length: >= 2 } ? Encoding.Unicode.GetString(bytes).TrimEnd('\0') : null;
    }

    private static Guid? ReadGuid(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data, Native.DevicePropertyKey key)
    {
        var bytes = ReadProperty(set, ref data, key, 0xD);
        return bytes is { Length: 16 } ? new Guid(bytes) : null;
    }

    private static string[] ReadStringList(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data, Native.DevicePropertyKey key)
    {
        var bytes = ReadProperty(set, ref data, key, 0x2012);
        return bytes is { Length: >= 2 } && bytes.Length % 2 == 0
            ? Encoding.Unicode.GetString(bytes).Split('\0', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    private static (uint? Value, string Diagnostic) ReadConfigFlags(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data)
    {
        var buffer = new byte[4];
        bool success = Native.SetupDiGetDeviceRegistryPropertyW(set, ref data, 10, out uint type,
            buffer, (uint)buffer.Length, out uint size);
        int error = success ? 0 : Marshal.GetLastWin32Error();
        if (success && type == 4 && size == 4)
            return (BitConverter.ToUInt32(buffer), "ConfigFlags: SPDRP_CONFIGFLAGS, REG_DWORD.");

        // SPDRP may return ERROR_INVALID_DATA for a missing optional value.
        // Open the actual device key to distinguish missing from inaccessible or
        // malformed. Do NOT convert a generic API failure into zero flags.
        IntPtr key = Native.SetupDiOpenDevRegKey(set, ref data, 1, 0, 1, 1);
        if (key == new IntPtr(-1))
            return (null, $"ConfigFlags: SPDRP win32={error}, registry win32={Marshal.GetLastWin32Error()}.");
        try
        {
            using var registry = RegistryKey.FromHandle(new SafeRegistryHandle(key, ownsHandle: true));
            object? value = registry.GetValue("ConfigFlags", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value is null)
                return (0, $"ConfigFlags: SPDRP win32={error}; readable device registry key, no ConfigFlags value (no flags).");
            if (registry.GetValueKind("ConfigFlags") == RegistryValueKind.DWord && value is int flags)
                return (unchecked((uint)flags), $"ConfigFlags: device registry REG_DWORD; SPDRP win32={error}.");
            return (null, $"ConfigFlags: invalid registry type; SPDRP win32={error}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return (null, $"ConfigFlags: registry read failed: {ex.Message}; SPDRP win32={error}.");
        }
    }

    private static string? ReadRegistryString(Native.DeviceInfoSetHandle set, ref Native.DeviceInfoData data, uint property)
    {
        var buffer = new byte[16384];
        return Native.SetupDiGetDeviceRegistryPropertyW(set, ref data, property, out uint type,
            buffer, (uint)buffer.Length, out uint size) && type == 1 && size >= 2 && size <= buffer.Length
            ? Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0') : null;
    }

    private static class Native
    {
        internal static readonly DevicePropertyKey IsPresent = new(new("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), 5);
        internal static readonly DevicePropertyKey ProblemCode = new(new("4340a6c5-93fa-4706-972c-7b648008a5a7"), 3);
        internal static readonly DevicePropertyKey Parent = new(new("4340a6c5-93fa-4706-972c-7b648008a5a7"), 8);
        internal static readonly DevicePropertyKey BusTypeGuid = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 21);
        internal static readonly DevicePropertyKey EnumeratorName = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 24);
        internal static readonly DevicePropertyKey LocationPaths = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 37);

        [StructLayout(LayoutKind.Sequential)]
        internal struct DeviceInfoData
        {
            public uint Size;
            public Guid ClassGuid;
            public uint DevInst;
            public UIntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct DevicePropertyKey(Guid formatId, uint propertyId)
        {
            public Guid FormatId = formatId;
            public uint PropertyId = propertyId;
        }

        internal sealed class DeviceInfoSetHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            public DeviceInfoSetHandle() : base(true) { }
            protected override bool ReleaseHandle() => SetupDiDestroyDeviceInfoList(handle);
        }

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern DeviceInfoSetHandle SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiEnumDeviceInfo(DeviceInfoSetHandle set, uint index, ref DeviceInfoData data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiGetDeviceInstanceIdW(DeviceInfoSetHandle set, ref DeviceInfoData data, StringBuilder id, int size, out int required);
        [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiGetDevicePropertyW(DeviceInfoSetHandle set, ref DeviceInfoData data,
            ref DevicePropertyKey key, out uint type, [Out] byte[] buffer, uint size, out uint required, uint flags);
        [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetupDiGetDeviceRegistryPropertyW(DeviceInfoSetHandle set, ref DeviceInfoData data,
            uint property, out uint type, [Out] byte[] buffer, uint size, out uint required);
        [DllImport("setupapi.dll", SetLastError = true)]
        internal static extern IntPtr SetupDiOpenDevRegKey(DeviceInfoSetHandle set, ref DeviceInfoData data,
            uint scope, uint hardwareProfile, uint keyType, uint access);
        [DllImport("setupapi.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll")]
        internal static extern uint GetOEMCP();
    }
}
