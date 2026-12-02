using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using PlugBotSharp.Api;

namespace SystemInfoPlugin;

/// <summary>
/// 把采样结果摊成模板变量表。所有变量名见 <see cref="SysInfoHelp.Groups"/>，
/// 数值变量给模板格式化用，*_text 是已经带单位的显示文本
/// </summary>
public sealed class SysInfoCollector
{
    private readonly SysInfoSampler _sampler;

    /// <summary>
    /// 建一个采集器
    /// </summary>
    /// <param name="sampler">CPU / 网速采样器</param>
    public SysInfoCollector(SysInfoSampler sampler)
    {
        _sampler = sampler ?? throw new ArgumentNullException(nameof(sampler));
    }

    /// <summary>
    /// 采集一次
    /// </summary>
    /// <param name="topCount">列表最多显示几行</param>
    /// <param name="pluginStartedAt">插件加载时间，用来算插件运行时长</param>
    /// <returns>变量表</returns>
    public Dictionary<string, object> Collect(int topCount, DateTime pluginStartedAt)
    {
        topCount = Math.Clamp(topCount, 1, 50);

        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        var now = DateTime.Now;

        AddOs(values, now);
        AddCpu(values);
        AddMemory(values);
        AddDisk(values, topCount);
        AddNetwork(values, topCount);
        AddProcess(values, now, pluginStartedAt);
        AddBot(values);

        var cpu = _sampler.CpuUsage ?? 0;
        var memory = values["mem_percent"] is double memPercent ? memPercent : 0;
        var disk = values["disk_percent"] is double diskPercent ? diskPercent : 0;

        AddHealth(values, Math.Max(cpu, Math.Max(memory, disk)));

        return values;
    }

    /// <summary>
    /// 系统 / 主机信息
    /// </summary>
    private static void AddOs(Dictionary<string, object> values, DateTime now)
    {
        var bootTime = SysInfoMetrics.ReadBootTime()?.LocalDateTime
            ?? now - TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64));
        var uptime = now - bootTime;

        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        values["os"] = string.IsNullOrWhiteSpace(System.Runtime.InteropServices.RuntimeInformation.OSDescription)
            ? "未知"
            : System.Runtime.InteropServices.RuntimeInformation.OSDescription.Trim();
        values["os_version"] = Environment.OSVersion.VersionString;
        values["os_arch"] = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
        values["machine"] = Environment.MachineName;
        values["user"] = Environment.UserName;
        values["now"] = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        values["date"] = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        values["time"] = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        values["timezone"] = TimeZoneInfo.Local.Id;
        values["boot_time"] = bootTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        values["uptime"] = SysInfoFormat.Duration(uptime);
        values["uptime_days"] = Math.Round(uptime.TotalDays, 2);
        values["uptime_hours"] = Math.Round(uptime.TotalHours, 2);
        values["uptime_minutes"] = Math.Round(uptime.TotalMinutes, 1);
        values["dotnet"] = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
        values["dotnet_version"] = Environment.Version.ToString();
        values["culture"] = CultureInfo.CurrentCulture.Name;
    }

    /// <summary>
    /// CPU 和负载
    /// </summary>
    private void AddCpu(Dictionary<string, object> values)
    {
        var usage = _sampler.CpuUsage;

        values["cpu_name"] = SysInfoMetrics.ReadCpuName();
        values["cpu_count"] = Environment.ProcessorCount;
        values["cpu_usage"] = Math.Round(usage ?? 0, 1);
        values["cpu_usage_text"] = usage.HasValue ? SysInfoFormat.Percent(usage.Value) : "未知";

        var load = SysInfoMetrics.ReadLoad();

        if (load is { } current)
        {
            values["load1"] = Math.Round(current.One, 2);
            values["load5"] = Math.Round(current.Five, 2);
            values["load15"] = Math.Round(current.Fifteen, 2);
            values["load_text"] = string.Join(" / ", new[]
            {
                SysInfoFormat.Number(current.One, "0.00"),
                SysInfoFormat.Number(current.Five, "0.00"),
                SysInfoFormat.Number(current.Fifteen, "0.00")
            });
        }
        else
        {
            values["load1"] = 0d;
            values["load5"] = 0d;
            values["load15"] = 0d;
            values["load_text"] = "未知";
        }
    }

    /// <summary>
    /// 内存和交换分区
    /// </summary>
    private static void AddMemory(Dictionary<string, object> values)
    {
        var memory = SysInfoMetrics.ReadMemory();
        var total = Math.Max(0, memory.TotalBytes);
        var available = Math.Clamp(memory.AvailableBytes, 0, total);
        var used = Math.Max(0, total - available);
        var percent = total > 0 ? used * 100.0 / total : 0;

        values["mem_total"] = ToGb(total);
        values["mem_used"] = ToGb(used);
        values["mem_free"] = ToGb(available);
        values["mem_percent"] = Math.Round(percent, 1);
        values["mem_total_text"] = total > 0 ? SysInfoFormat.Bytes(total) : "未知";
        values["mem_used_text"] = total > 0 ? SysInfoFormat.Bytes(used) : "未知";
        values["mem_free_text"] = total > 0 ? SysInfoFormat.Bytes(available) : "未知";
        values["mem_percent_text"] = total > 0 ? SysInfoFormat.Percent(percent) : "未知";

        var swapTotal = Math.Max(0, memory.SwapTotalBytes);
        var swapFree = Math.Clamp(memory.SwapFreeBytes, 0, swapTotal);
        var swapUsed = Math.Max(0, swapTotal - swapFree);
        var swapPercent = swapTotal > 0 ? swapUsed * 100.0 / swapTotal : 0;

        values["swap_total"] = ToGb(swapTotal);
        values["swap_used"] = ToGb(swapUsed);
        values["swap_percent"] = Math.Round(swapPercent, 1);
        values["swap_total_text"] = SysInfoFormat.Bytes(swapTotal);
        values["swap_used_text"] = SysInfoFormat.Bytes(swapUsed);
        values["swap_percent_text"] = SysInfoFormat.Percent(swapPercent);
    }

    /// <summary>
    /// 磁盘
    /// </summary>
    private static void AddDisk(Dictionary<string, object> values, int topCount)
    {
        var drives = SysInfoMetrics.ReadDrives();
        var total = drives.Sum(item => item.TotalBytes);
        var used = drives.Sum(item => item.UsedBytes);
        var free = drives.Sum(item => item.FreeBytes);
        var percent = total > 0 ? used * 100.0 / total : 0;

        values["disk_count"] = drives.Count;
        values["disk_total"] = ToGb(total);
        values["disk_used"] = ToGb(used);
        values["disk_free"] = ToGb(free);
        values["disk_percent"] = Math.Round(percent, 1);
        values["disk_total_text"] = total > 0 ? SysInfoFormat.Bytes(total) : "未知";
        values["disk_used_text"] = total > 0 ? SysInfoFormat.Bytes(used) : "未知";
        values["disk_free_text"] = total > 0 ? SysInfoFormat.Bytes(free) : "未知";
        values["disk_percent_text"] = total > 0 ? SysInfoFormat.Percent(percent) : "未知";
        values["disk_list"] = BuildDiskList(drives, topCount);
    }

    /// <summary>
    /// 网络
    /// </summary>
    private void AddNetwork(Dictionary<string, object> values, int topCount)
    {
        var (rxTotal, txTotal) = _sampler.Totals;
        var (rxSpeed, txSpeed) = _sampler.Speeds;

        values["net_rx_total"] = (double)Math.Max(0, rxTotal);
        values["net_tx_total"] = (double)Math.Max(0, txTotal);
        values["net_rx_total_text"] = SysInfoFormat.Bytes(rxTotal);
        values["net_tx_total_text"] = SysInfoFormat.Bytes(txTotal);
        values["net_rx_speed"] = Math.Round(Math.Max(0, rxSpeed), 1);
        values["net_tx_speed"] = Math.Round(Math.Max(0, txSpeed), 1);
        values["net_rx_speed_text"] = SysInfoFormat.Rate(rxSpeed);
        values["net_tx_speed_text"] = SysInfoFormat.Rate(txSpeed);

        var interfaces = SysInfoMetrics.ReadInterfaces();
        var ipv4 = interfaces.SelectMany(item => item.Addresses)
            .Where(IsIPv4)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (ipv4.Count == 0)
        {
            ipv4 = interfaces.SelectMany(item => item.Addresses)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        values["net_ip"] = ipv4.Count > 0 ? string.Join(", ", ipv4) : "未知";
        values["net_if_list"] = BuildInterfaceList(interfaces, topCount);
    }

    /// <summary>
    /// 当前进程和 GC
    /// </summary>
    private static void AddProcess(Dictionary<string, object> values, DateTime now, DateTime pluginStartedAt)
    {
        var name = "未知";
        var start = now;
        var workingSet = 0L;
        var threads = 0;

        try
        {
            using var process = Process.GetCurrentProcess();

            name = string.IsNullOrWhiteSpace(process.ProcessName) ? "未知" : process.ProcessName;
            start = process.StartTime;
            workingSet = process.WorkingSet64;
            threads = process.Threads.Count;
        }
        catch
        {
            // 进程信息读不到就用默认值
        }

        var uptime = now - start;

        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        var pluginUptime = now - pluginStartedAt;

        if (pluginUptime < TimeSpan.Zero)
        {
            pluginUptime = TimeSpan.Zero;
        }

        var heap = GC.GetTotalMemory(false);

        values["process_name"] = name;
        values["process_id"] = Environment.ProcessId;
        values["process_mem"] = ToMb(workingSet);
        values["process_mem_text"] = SysInfoFormat.Bytes(workingSet);
        values["process_threads"] = threads;
        values["process_start"] = start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        values["process_uptime"] = SysInfoFormat.Duration(uptime);
        values["process_uptime_text"] = SysInfoFormat.Duration(uptime);
        values["plugin_uptime_text"] = SysInfoFormat.Duration(pluginUptime);
        values["gc_heap"] = ToMb(heap);
        values["gc_heap_text"] = SysInfoFormat.Bytes(heap);
        values["gc_gen0"] = GC.CollectionCount(0);
        values["gc_gen1"] = GC.CollectionCount(1);
        values["gc_gen2"] = GC.CollectionCount(2);
    }

    /// <summary>
    /// 宿主里的组件和实例
    /// </summary>
    private static void AddBot(Dictionary<string, object> values)
    {
        var components = 0;
        var enabledComponents = 0;
        var instances = 0;
        var enabledInstances = 0;

        try
        {
            var list = ComponentApi.GetComponents();

            components = list.Count;
            enabledComponents = list.Count(item => item.Enabled);

            var instanceList = ComponentApi.GetInstances();

            instances = instanceList.Count;
            enabledInstances = instanceList.Count(item => item.Enabled);
        }
        catch
        {
            // 单测或宿主还没起来时读不到，保持 0
        }

        values["bot_components"] = components;
        values["bot_enabled_components"] = enabledComponents;
        values["bot_instances"] = instances;
        values["bot_enabled_instances"] = enabledInstances;
        values["bot_version"] = typeof(ComponentApi).Assembly.GetName().Version?.ToString() ?? "未知";
    }

    /// <summary>
    /// 健康度：CPU / 内存 / 磁盘里最紧张的那项
    /// </summary>
    private static void AddHealth(Dictionary<string, object> values, double peak)
    {
        var level = peak >= 95 ? "danger" : peak >= 80 ? "warn" : "ok";
        var health = level switch
        {
            "danger" => "告警",
            "warn" => "繁忙",
            _ => "正常"
        };

        values["health_level"] = level;
        values["health"] = health;
        values["health_percent"] = Math.Round(peak, 1);
        values["health_text"] = health + "（" + SysInfoFormat.Percent(peak) + "）";
    }

    /// <summary>
    /// 磁盘列表
    /// </summary>
    private static string BuildDiskList(List<DiskUsage> drives, int topCount)
    {
        if (drives.Count == 0)
        {
            return "未知";
        }

        var lines = drives.Take(topCount)
            .Select(item =>
                $"{item.Name} 已用 {SysInfoFormat.Bytes(item.UsedBytes)} / {SysInfoFormat.Bytes(item.TotalBytes)}（{SysInfoFormat.Percent(item.Percent)}）")
            .ToList();

        if (drives.Count > topCount)
        {
            lines.Add($"… 另有 {drives.Count - topCount} 个磁盘");
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// 网卡列表
    /// </summary>
    private static string BuildInterfaceList(List<NetworkInterfaceInfo> interfaces, int topCount)
    {
        if (interfaces.Count == 0)
        {
            return "未知";
        }

        var lines = interfaces.Take(topCount)
            .Select(item =>
            {
                var address = item.Addresses.FirstOrDefault() ?? "无地址";
                var speed = item.Speed > 0 ? " · " + SysInfoFormat.BitsPerSecond(item.Speed) : "";

                return $"{item.Name} · {address}{speed}";
            })
            .ToList();

        if (interfaces.Count > topCount)
        {
            lines.Add($"… 另有 {interfaces.Count - topCount} 块网卡");
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// 是不是 IPv4
    /// </summary>
    private static bool IsIPv4(string address)
    {
        return IPAddress.TryParse(address, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork;
    }

    /// <summary>
    /// 字节转 GB，保留两位小数
    /// </summary>
    private static double ToGb(long bytes)
    {
        return Math.Round(Math.Max(0, bytes) / 1024d / 1024d / 1024d, 2);
    }

    /// <summary>
    /// 字节转 MB，保留一位小数
    /// </summary>
    private static double ToMb(long bytes)
    {
        return Math.Round(Math.Max(0, bytes) / 1024d / 1024d, 1);
    }
}
