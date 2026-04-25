// Models/ServerStats.cs
using System;
using System.Collections.Generic;

namespace HttpServerApp.Models
{
    public class ServerStats
    {
        public int TotalRequests { get; set; }
        public int GetRequests { get; set; }
        public int PostRequests { get; set; }
        public double AverageResponseTime { get; set; }
        public DateTime StartTime { get; set; }
        public TimeSpan Uptime => DateTime.Now - StartTime;

        // Для графика нагрузки
        public Dictionary<DateTime, int> RequestsPerMinute { get; set; } = new();
    }
}