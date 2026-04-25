// Models/MessageData.cs
using System.Text.Json.Serialization;
using System;

namespace HttpServerApp.Models
{
    public class MessageData
    {
        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("timestamp")]
        public DateTime Timestamp { get; set; }
    }
}