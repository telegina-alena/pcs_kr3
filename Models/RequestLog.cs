// Models/RequestLog.cs
using System;

namespace HttpServerApp.Models
{
    public class RequestLog
    {
        public int Id { get; set; }
        public DateTime Timestamp { get; set; }
        public string Method { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Headers { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public long ResponseTimeMs { get; set; }
        public string ClientIp { get; set; } = string.Empty;

        public override string ToString()
        {
            return $"[{Timestamp:yyyy-MM-dd HH:mm:ss}] {Method} {Url} - Status: {StatusCode} - Time: {ResponseTimeMs}ms - IP: {ClientIp}";
        }
    }
}