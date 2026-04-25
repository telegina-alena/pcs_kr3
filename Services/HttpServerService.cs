using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;  // Добавлено для StreamReader
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using HttpServerApp.Models;

namespace HttpServerApp.Services
{
    public class HttpServerService
    {
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private readonly RequestLogger _logger;
        private readonly ConcurrentDictionary<string, MessageData> _messages = new();
        private ServerStats _stats;

        private int _totalRequests = 0;
        private int _getRequests = 0;
        private int _postRequests = 0;
        private readonly ConcurrentDictionary<DateTime, int> _requestsPerMinute = new();

        public event Action<ServerStats>? OnStatsUpdated;
        public event Action<string>? OnLogUpdated;

        public bool IsRunning { get; private set; }

        public HttpServerService(RequestLogger logger)
        {
            _logger = logger;
            _stats = new ServerStats { StartTime = DateTime.Now };

            // Запуск фоновой задачи для обновления статистики
            Task.Run(() => UpdateStatsPeriodically());
        }

        public async Task StartAsync(int port)
        {
            if (_listener != null && IsRunning)
                return;

            _cts = new CancellationTokenSource();
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://*:{port}/");
            _listener.Prefixes.Add($"http://localhost:{port}/");

            try
            {
                _listener.Start();
                IsRunning = true;
                OnLogUpdated?.Invoke($"Сервер запущен на порту {port}");

                await Task.Run(() => ProcessRequestsAsync(_cts.Token));
            }
            catch (Exception ex)
            {
                OnLogUpdated?.Invoke($"Ошибка запуска сервера: {ex.Message}");
                throw;
            }
        }

        public void Stop()
        {
            if (!IsRunning) return;

            _cts?.Cancel();
            _listener?.Stop();
            _listener?.Close();
            IsRunning = false;
            OnLogUpdated?.Invoke("Сервер остановлен");
        }

        private async Task ProcessRequestsAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _listener != null && _listener.IsListening)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequestAsync(context));
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    OnLogUpdated?.Invoke($"Ошибка обработки запроса: {ex.Message}");
                }
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext context)
        {
            var stopwatch = Stopwatch.StartNew();
            var request = context.Request;
            var response = context.Response;

            // Логирование запроса
            string body = await ReadRequestBody(request);
            var requestLog = new RequestLog
            {
                Id = _totalRequests + 1,
                Timestamp = DateTime.Now,
                Method = request.HttpMethod,
                Url = request.Url?.ToString() ?? string.Empty,
                Headers = string.Join("; ", request.Headers.AllKeys.Select(k => $"{k}:{request.Headers[k]}")),
                Body = body,
                ClientIp = request.RemoteEndPoint?.Address?.ToString() ?? "Unknown"
            };

            // Обновление статистики
            Interlocked.Increment(ref _totalRequests);
            if (request.HttpMethod == "GET")
                Interlocked.Increment(ref _getRequests);
            else if (request.HttpMethod == "POST")
                Interlocked.Increment(ref _postRequests);

            var minute = DateTime.Now.AddSeconds(-DateTime.Now.Second);
            _requestsPerMinute.AddOrUpdate(minute, 1, (_, count) => count + 1);

            try
            {
                string responseText;
                int statusCode = 200;

                if (request.HttpMethod == "GET")
                {
                    responseText = GetServerStats();
                }
                else if (request.HttpMethod == "POST")
                {
                    responseText = await ProcessPostRequest(body);
                }
                else
                {
                    responseText = "Метод не поддерживается";
                    statusCode = 405;
                }

                byte[] buffer = Encoding.UTF8.GetBytes(responseText);
                response.StatusCode = statusCode;
                response.ContentType = "application/json";
                response.ContentLength64 = buffer.Length;
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);

                requestLog.StatusCode = statusCode;
            }
            catch (Exception ex)
            {
                requestLog.StatusCode = 500;
                string errorResponse = JsonSerializer.Serialize(new { error = ex.Message });
                byte[] buffer = Encoding.UTF8.GetBytes(errorResponse);
                response.StatusCode = 500;
                response.ContentType = "application/json";
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            }
            finally
            {
                stopwatch.Stop();
                requestLog.ResponseTimeMs = stopwatch.ElapsedMilliseconds;
                _logger.AddLog(requestLog);
                response.OutputStream.Close();

                // Обновление статистики
                UpdateStats();
            }
        }

        private string GetServerStats()
        {
            var stats = new
            {
                total_requests = _totalRequests,
                get_requests = _getRequests,
                post_requests = _postRequests,
                uptime_seconds = (DateTime.Now - _stats.StartTime).TotalSeconds,
                average_response_time_ms = _totalRequests > 0
                    ? _logger.GetAllLogs().Average(l => l.ResponseTimeMs)
                    : 0,
                requests_per_minute = _requestsPerMinute
                    .OrderByDescending(kv => kv.Key)
                    .Take(10)
                    .ToDictionary(kv => kv.Key.ToString("HH:mm"), kv => kv.Value)
            };

            return JsonSerializer.Serialize(stats, new JsonSerializerOptions { WriteIndented = true });
        }

        private async Task<string> ProcessPostRequest(string body)
        {
            try
            {
                var message = JsonSerializer.Deserialize<MessageData>(body);
                if (message == null || string.IsNullOrEmpty(message.Message))
                    throw new Exception("Неверный формат сообщения");

                var id = Guid.NewGuid().ToString();
                var savedMessage = new MessageData
                {
                    Id = id,
                    Message = message.Message,
                    Timestamp = DateTime.Now
                };

                _messages.TryAdd(id, savedMessage);

                return JsonSerializer.Serialize(new
                {
                    id = id,
                    message = "Сообщение сохранено",
                    timestamp = savedMessage.Timestamp
                });
            }
            catch (JsonException)
            {
                throw new Exception("Неверный JSON формат");
            }
        }

        private async Task<string> ReadRequestBody(HttpListenerRequest request)
        {
            if (!request.HasEntityBody)
                return string.Empty;

            using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
            return await reader.ReadToEndAsync();
        }

        private void UpdateStats()
        {
            var avgTime = _totalRequests > 0
                ? _logger.GetAllLogs().Average(l => l.ResponseTimeMs)
                : 0;

            _stats.TotalRequests = _totalRequests;
            _stats.GetRequests = _getRequests;
            _stats.PostRequests = _postRequests;
            _stats.AverageResponseTime = avgTime;
            _stats.RequestsPerMinute = _requestsPerMinute
                .OrderByDescending(kv => kv.Key)
                .Take(60)
                .ToDictionary(kv => kv.Key, kv => kv.Value);

            OnStatsUpdated?.Invoke(_stats);
        }

        private async void UpdateStatsPeriodically()
        {
            while (true)
            {
                await Task.Delay(1000);
                if (IsRunning)
                {
                    UpdateStats();
                }
            }
        }
    }
}