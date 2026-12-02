using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SystemInfoPlugin;

/// <summary>
/// 平台相关的系统数据读取：CPU 累计时间、CPU 名称、内存、负载、磁盘、网卡
/// </summary>
public static class SysInfoMetrics
{
    private static readonly string[] PseudoMounts = ["/proc", "/sys", "/dev", "/run"];

    /// <summary>
    /// 读一次 CPU 累计时间，读不到返回 null
    /// </summary>
    /// <returns>idle 和 total 累计值</returns>
    public static CpuTimes? ReadCpuTimes()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (!GetSystemTimes(out var idle, out var kernel, out var user))
                {
                    return null;
                }

                return new CpuTimes((long)ToUInt64(idle), (long)(ToUInt64(kernel) + ToUInt64(user)));
            }

            if (OperatingSystem.IsLinux())
            {
                return ReadLinuxCpuTimes();
            }
        }
        catch
        {
            // 读不到就当未知，由上层显示「未知」
        }

        return null;
    }

    /// <summary>
    /// CPU 名称
    /// </summary>
    /// <returns>CPU 型号，读不到返回「未知」</returns>
    public static string ReadCpuName()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    var registry = Registry.GetValue(
                        @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                        "ProcessorNameString", null) as string;

                    if (!string.IsNullOrWhiteSpace(registry))
                    {
                        return registry.Trim();
                    }
                }
                catch
                {
                    // 注册表读不到就退回环境变量
                }
            }

            if (OperatingSystem.IsLinux())
            {
                foreach (var line in File.ReadLines("/proc/cpuinfo"))
                {
                    var index = line.IndexOf(':');

                    if (index <= 0)
                    {
                        continue;
                    }

                    var key = line[..index].Trim();

                    if (key is "model name" or "Hardware" or "Processor")
                    {
                        var value = line[(index + 1)..].Trim();

                        if (value.Length > 0)
                        {
                            return value;
                        }
                    }
                }
            }

            if (OperatingSystem.IsMacOS() && TrySysctlString("machdep.cpu.brand_string", out var mac))
            {
                return mac;
            }

            var identifier = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");

            return string.IsNullOrWhiteSpace(identifier) ? "未知" : identifier.Trim();
        }
        catch
        {
            return "未知";
        }
    }

    /// <summary>
    /// 内存和交换分区，单位字节
    /// </summary>
    /// <returns>总量、可用量、交换总量、交换可用量</returns>
    public static MemoryInfo ReadMemory()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return ReadWindowsMemory();
            }

            if (OperatingSystem.IsLinux())
            {
                return ReadLinuxMemory();
            }

            if (OperatingSystem.IsMacOS())
            {
                return ReadMacMemory();
            }
        }
        catch
        {
            // 读不到就返回 0，上层显示「未知」
        }

        return default;
    }

    /// <summary>
    /// 开机时间：Linux 读 /proc/stat 的 btime，macOS 读 kern.boottime，
    /// Windows 用系统启动后经过的毫秒数反推
    /// </summary>
    /// <returns>开机时间，读不到返回 null</returns>
    public static DateTimeOffset? ReadBootTime()
    {
        try
        {
            if (OperatingSystem.IsLinux())
            {
                foreach (var line in File.ReadLines("/proc/stat"))
                {
                    if (!line.StartsWith("btime ", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                    if (parts.Length >= 2
                        && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
                        && seconds > 0)
                    {
                        return DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();
                    }
                }
            }

            if (OperatingSystem.IsMacOS() && TrySysctlBootTime(out var macBoot))
            {
                return macBoot;
            }

            var elapsed = Math.Max(0, Environment.TickCount64);

            return DateTimeOffset.Now - TimeSpan.FromMilliseconds(elapsed);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 系统负载，Windows 没有这个指标
    /// </summary>
    /// <returns>1 / 5 / 15 分钟负载，读不到返回 null</returns>
    public static (double One, double Five, double Fifteen)? ReadLoad()
    {
        if (OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var values = new double[3];

            if (getloadavg(values, values.Length) == 3)
            {
                return (values[0], values[1], values[2]);
            }
        }
        catch
        {
            // 忽略，按未知处理
        }

        return null;
    }

    /// <summary>
    /// 本地固定磁盘
    /// </summary>
    /// <returns>按名字排好序的磁盘列表</returns>
    public static List<DiskUsage> ReadDrives()
    {
        var drives = new List<DiskUsage>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady || drive.DriveType is not (DriveType.Fixed or DriveType.Unknown))
                    {
                        continue;
                    }

                    if (drive.TotalSize <= 0 || !seen.Add(drive.Name))
                    {
                        continue;
                    }

                    if (!OperatingSystem.IsWindows() && IsPseudoMount(drive.Name))
                    {
                        continue;
                    }

                    var name = drive.Name.Length > 1 ? drive.Name.TrimEnd('\\', '/') : drive.Name;

                    drives.Add(new DiskUsage(name, drive.TotalSize, drive.AvailableFreeSpace));
                }
                catch
                {
                    // 某个盘读不到就跳过
                }
            }
        }
        catch
        {
            // 枚举磁盘失败就当作没有
        }

        drives.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));

        return drives;
    }

    /// <summary>
    /// 已启用的网卡和地址
    /// </summary>
    /// <returns>按名字排好序的网卡列表</returns>
    public static List<NetworkInterfaceInfo> ReadInterfaces()
    {
        var interfaces = new List<NetworkInterfaceInfo>();

        try
        {
            foreach (var item in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (item.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    if (item.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    var addresses = ReadAddresses(item);

                    // 只有驱动 / 过滤器、没有地址的虚拟网卡不算，列表会干净很多
                    if (addresses.Count == 0)
                    {
                        continue;
                    }

                    interfaces.Add(new NetworkInterfaceInfo(item.Name, item.Description, addresses, item.Speed));
                }
                catch
                {
                    // 单个网卡读不到就跳过
                }
            }
        }
        catch
        {
            // 枚举网卡失败就当作没有
        }

        interfaces.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));

        return interfaces;
    }

    /// <summary>
    /// 所有已启用网卡的累计收发字节
    /// </summary>
    /// <returns>累计值和采样时间</returns>
    public static NetworkTotals? ReadNetworkTotals()
    {
        try
        {
            long received = 0;
            long sent = 0;

            foreach (var item in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (item.OperationalStatus != OperationalStatus.Up
                    || item.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                try
                {
                    var stats = item.GetIPStatistics();

                    received += stats.BytesReceived;
                    sent += stats.BytesSent;
                }
                catch
                {
                    // 单个网卡读不到就跳过
                }
            }

            return new NetworkTotals(received, sent, DateTime.UtcNow);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 读 Linux 的 /proc/stat 第一行
    /// </summary>
    private static CpuTimes? ReadLinuxCpuTimes()
    {
        foreach (var line in File.ReadLines("/proc/stat"))
        {
            if (!line.StartsWith("cpu ", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 5)
            {
                return null;
            }

            var values = new long[Math.Min(parts.Length - 1, 8)];

            for (var i = 0; i < values.Length; i++)
            {
                if (!long.TryParse(parts[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                {
                    return null;
                }
            }

            var idle = values[3] + (values.Length > 4 ? values[4] : 0);
            var total = 0L;

            foreach (var value in values)
            {
                total += value;
            }

            return new CpuTimes(idle, total);
        }

        return null;
    }

    /// <summary>
    /// Windows 内存状态
    /// </summary>
    private static MemoryInfo ReadWindowsMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };

        if (!GlobalMemoryStatusEx(ref status))
        {
            return default;
        }

        var total = ToLong(status.TotalPhys);
        var available = Math.Min(ToLong(status.AvailPhys), total);
        var swapTotal = Math.Max(0, ToLong(status.TotalPageFile) - total);
        var swapFree = Math.Max(0, ToLong(status.AvailPageFile) - available);

        return new MemoryInfo(total, available, swapTotal, Math.Min(swapFree, swapTotal));
    }

    /// <summary>
    /// Linux 的 /proc/meminfo
    /// </summary>
    private static MemoryInfo ReadLinuxMemory()
    {
        var info = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var line in File.ReadLines("/proc/meminfo"))
        {
            var colon = line.IndexOf(':');

            if (colon <= 0)
            {
                continue;
            }

            var key = line[..colon].Trim();
            var parts = line[(colon + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length > 0 && long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var kb))
            {
                info[key] = kb * 1024;
            }
        }

        var total = Get(info, "MemTotal");
        var available = Get(info, "MemAvailable");

        if (available <= 0)
        {
            available = Get(info, "MemFree") + Get(info, "Buffers") + Get(info, "Cached");
        }

        var swapTotal = Get(info, "SwapTotal");
        var swapFree = Get(info, "SwapFree");

        return new MemoryInfo(total, Math.Min(available, total), swapTotal, Math.Min(swapFree, swapTotal));
    }

    /// <summary>
    /// macOS 内存：总量走 sysctl，可用量从 vm_stat 里算
    /// </summary>
    private static MemoryInfo ReadMacMemory()
    {
        var total = ToLong(TrySysctlUInt64("hw.memsize"));
        var (freePages, pageSize) = ReadMacVmStat();
        var available = pageSize > 0 ? Math.Min(freePages * pageSize, total) : 0;
        var swapTotal = 0L;
        var swapFree = 0L;

        if (TrySysctlSwap(out var swapSize, out var swapAvailable))
        {
            swapTotal = ToLong(swapSize);
            swapFree = Math.Min(ToLong(swapAvailable), swapTotal);
        }

        return new MemoryInfo(total, available, swapTotal, swapFree);
    }

    /// <summary>
    /// macOS 的 vm_stat，返回可回收页数和页大小
    /// </summary>
    private static (long Pages, long PageSize) ReadMacVmStat()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("/usr/bin/vm_stat")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (process is null)
            {
                return (0, 0);
            }

            var text = process.StandardOutput.ReadToEnd();

            process.WaitForExit(1000);

            var pageSize = 4096L;
            var sizeMatch = Regex.Match(text, @"page size of (\d+) bytes");

            if (sizeMatch.Success && long.TryParse(sizeMatch.Groups[1].Value, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var parsed))
            {
                pageSize = parsed;
            }

            var pages = 0L;

            foreach (var key in new[] { "Pages free", "Pages inactive", "Pages speculative" })
            {
                var match = Regex.Match(text, key + @":\s+(\d+)\.");

                if (match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out var count))
                {
                    pages += count;
                }
            }

            return (pages, pageSize);
        }
        catch
        {
            return (0, 0);
        }
    }

    /// <summary>
    /// 网卡上的单播地址，IPv4 排在前面
    /// </summary>
    private static IReadOnlyList<string> ReadAddresses(NetworkInterface item)
    {
        var ipv4 = new List<string>();
        var ipv6 = new List<string>();

        foreach (var unicast in item.GetIPProperties().UnicastAddresses)
        {
            var address = unicast.Address;

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                if (!IPAddress.IsLoopback(address))
                {
                    ipv4.Add(address.ToString());
                }
            }
            else if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (!IPAddress.IsLoopback(address) && !address.IsIPv6LinkLocal)
                {
                    ipv6.Add(address.ToString());
                }
            }
        }

        ipv4.AddRange(ipv6);

        return ipv4;
    }

    /// <summary>
    /// 伪文件系统不当作磁盘
    /// </summary>
    private static bool IsPseudoMount(string name)
    {
        foreach (var prefix in PseudoMounts)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal)
                && (name.Length == prefix.Length || name[prefix.Length] == '/'))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 从 meminfo 里取一项
    /// </summary>
    private static long Get(Dictionary<string, long> info, string key)
    {
        return info.TryGetValue(key, out var value) ? value : 0;
    }

    /// <summary>
    /// ulong 转 long，超出范围就截断
    /// </summary>
    private static long ToLong(ulong value)
    {
        return value > long.MaxValue ? long.MaxValue : (long)value;
    }

    /// <summary>
    /// FILETIME 转 ulong
    /// </summary>
    private static ulong ToUInt64(FileTime time)
    {
        return ((ulong)time.High << 32) | time.Low;
    }

    /// <summary>
    /// macOS 的开机时间，kern.boottime 是个 timeval，前 8 字节是秒
    /// </summary>
    private static bool TrySysctlBootTime(out DateTimeOffset bootTime)
    {
        bootTime = default;

        if (!OperatingSystem.IsMacOS())
        {
            return false;
        }

        var buffer = new byte[16];
        var size = (nuint)buffer.Length;

        if (sysctlbyname("kern.boottime", buffer, ref size, IntPtr.Zero, 0) != 0 || size < 8)
        {
            return false;
        }

        var seconds = BitConverter.ToInt64(buffer, 0);

        if (seconds <= 0)
        {
            return false;
        }

        bootTime = DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime();

        return true;
    }

    /// <summary>
    /// macOS 的 sysctl 字符串
    /// </summary>
    private static bool TrySysctlString(string name, out string value)
    {
        value = "";

        if (!OperatingSystem.IsMacOS())
        {
            return false;
        }

        var buffer = new byte[512];
        var size = (nuint)buffer.Length;

        if (sysctlbyname(name, buffer, ref size, IntPtr.Zero, 0) != 0 || size == 0)
        {
            return false;
        }

        var length = Array.IndexOf(buffer, (byte)0);

        if (length < 0)
        {
            length = (int)Math.Min((ulong)size, (ulong)buffer.Length);
        }

        value = Encoding.UTF8.GetString(buffer, 0, length).Trim();

        return value.Length > 0;
    }

    /// <summary>
    /// macOS 的 sysctl uint64
    /// </summary>
    private static ulong TrySysctlUInt64(string name)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return 0;
        }

        var buffer = new byte[8];
        var size = (nuint)buffer.Length;

        return sysctlbyname(name, buffer, ref size, IntPtr.Zero, 0) == 0 && size >= 8
            ? BitConverter.ToUInt64(buffer, 0)
            : 0;
    }

    /// <summary>
    /// macOS 的交换分区用量
    /// </summary>
    private static bool TrySysctlSwap(out ulong total, out ulong available)
    {
        total = 0;
        available = 0;

        if (!OperatingSystem.IsMacOS())
        {
            return false;
        }

        var buffer = new byte[32];
        var size = (nuint)buffer.Length;

        if (sysctlbyname("vm.swapusage", buffer, ref size, IntPtr.Zero, 0) != 0 || size < 24)
        {
            return false;
        }

        total = BitConverter.ToUInt64(buffer, 0);
        available = BitConverter.ToUInt64(buffer, 8);

        return true;
    }

    /// <summary>
    /// Windows 的 FILETIME 结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    /// <summary>
    /// Windows 的内存状态结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    /// <summary>
    /// Windows 的 CPU 累计时间
    /// </summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    /// <summary>
    /// Windows 的内存状态
    /// </summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    /// <summary>
    /// sysctl，Linux / macOS 的 libc 都认这个名字
    /// </summary>
    [DllImport("libc", EntryPoint = "sysctlbyname", SetLastError = true)]
    private static extern int sysctlbyname(string name, byte[]? oldp, ref nuint oldlenp, IntPtr newp, nuint newlen);

    /// <summary>
    /// 系统负载
    /// </summary>
    [DllImport("libc", EntryPoint = "getloadavg", SetLastError = true)]
    private static extern int getloadavg([Out] double[] loadAverage, int count);
}

/// <summary>
/// CPU 累计时间
/// </summary>
/// <param name="Idle">空闲时间</param>
/// <param name="Total">总时间</param>
public readonly record struct CpuTimes(long Idle, long Total);

/// <summary>
/// 内存和交换分区，单位字节
/// </summary>
/// <param name="TotalBytes">物理内存总量</param>
/// <param name="AvailableBytes">可用物理内存</param>
/// <param name="SwapTotalBytes">交换分区总量</param>
/// <param name="SwapFreeBytes">交换分区可用量</param>
public readonly record struct MemoryInfo(long TotalBytes, long AvailableBytes, long SwapTotalBytes, long SwapFreeBytes);

/// <summary>
/// 一个磁盘的用量
/// </summary>
/// <param name="Name">盘符或挂载点</param>
/// <param name="TotalBytes">总容量</param>
/// <param name="FreeBytes">可用容量</param>
public readonly record struct DiskUsage(string Name, long TotalBytes, long FreeBytes)
{
    /// <summary>
    /// 已用容量
    /// </summary>
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);

    /// <summary>
    /// 已用百分比
    /// </summary>
    public double Percent => TotalBytes <= 0 ? 0 : UsedBytes * 100.0 / TotalBytes;
}

/// <summary>
/// 一块网卡
/// </summary>
/// <param name="Name">系统里的名字</param>
/// <param name="Description">描述</param>
/// <param name="Addresses">单播地址，IPv4 在前</param>
/// <param name="Speed">速率（bps）</param>
public sealed record NetworkInterfaceInfo(string Name, string Description, IReadOnlyList<string> Addresses, long Speed);

/// <summary>
/// 网卡累计收发
/// </summary>
/// <param name="Rx">累计接收字节</param>
/// <param name="Tx">累计发送字节</param>
/// <param name="Timestamp">采样时间</param>
public readonly record struct NetworkTotals(long Rx, long Tx, DateTime Timestamp);
