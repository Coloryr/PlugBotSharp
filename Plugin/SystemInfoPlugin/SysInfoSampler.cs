namespace SystemInfoPlugin;

/// <summary>
/// 后台采样器：定时读两次 CPU 累计时间算使用率，读两次网卡累计字节算上下行速度。
/// 查询时只取最近一次结果，不用在消息回调里等
/// </summary>
public sealed class SysInfoSampler
{
    private readonly object _sync = new();

    private CpuTimes? _lastCpu;
    private long _lastRx;
    private long _lastTx;
    private DateTime _lastNetAt;
    private bool _hasNet;

    private double? _cpuUsage;
    private double _rxSpeed;
    private double _txSpeed;
    private long _rxTotal;
    private long _txTotal;

    /// <summary>
    /// 采集一次；第一次只记基线，第二次才有使用率和速度
    /// </summary>
    public void Sample()
    {
        var cpu = SysInfoMetrics.ReadCpuTimes();
        var net = SysInfoMetrics.ReadNetworkTotals();

        lock (_sync)
        {
            if (cpu is { } currentCpu)
            {
                if (_lastCpu is { } previousCpu && currentCpu.Total > previousCpu.Total)
                {
                    var total = currentCpu.Total - previousCpu.Total;
                    var idle = currentCpu.Idle - previousCpu.Idle;

                    _cpuUsage = Math.Clamp((total - idle) * 100.0 / total, 0, 100);
                }

                _lastCpu = currentCpu;
            }

            if (net is { } currentNet)
            {
                if (_hasNet)
                {
                    var seconds = (currentNet.Timestamp - _lastNetAt).TotalSeconds;

                    if (seconds > 0)
                    {
                        _rxSpeed = Math.Max(0, (currentNet.Rx - _lastRx) / seconds);
                        _txSpeed = Math.Max(0, (currentNet.Tx - _lastTx) / seconds);
                    }
                }

                _lastRx = currentNet.Rx;
                _lastTx = currentNet.Tx;
                _lastNetAt = currentNet.Timestamp;
                _hasNet = true;
                _rxTotal = currentNet.Rx;
                _txTotal = currentNet.Tx;
            }
        }
    }

    /// <summary>
    /// 最近一次算出来的 CPU 使用率，还没采到就是 null
    /// </summary>
    public double? CpuUsage
    {
        get
        {
            lock (_sync)
            {
                return _cpuUsage;
            }
        }
    }

    /// <summary>
    /// 最近一次算出来的收发速度，字节每秒
    /// </summary>
    public (double Rx, double Tx) Speeds
    {
        get
        {
            lock (_sync)
            {
                return (_rxSpeed, _txSpeed);
            }
        }
    }

    /// <summary>
    /// 累计收发字节
    /// </summary>
    public (long Rx, long Tx) Totals
    {
        get
        {
            lock (_sync)
            {
                return (_rxTotal, _txTotal);
            }
        }
    }
}
