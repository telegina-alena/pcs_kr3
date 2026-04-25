// Services/RequestLogger.cs
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using HttpServerApp.Models;
using System.Linq;

namespace HttpServerApp.Services
{
    public class RequestLogger
    {
        private readonly ConcurrentQueue<RequestLog> _logs = new();
        private readonly string _logFilePath = "logs.txt";

        public event Action<RequestLog>? OnLogAdded;

        public RequestLogger()
        {
            // Загрузка существующих логов из файла при запуске
            LoadLogsFromFile();
        }

        public void AddLog(RequestLog log)
        {
            _logs.Enqueue(log);
            OnLogAdded?.Invoke(log);

            // Асинхронно сохраняем в файл
            Task.Run(() => SaveLogToFile(log));
        }

        public IEnumerable<RequestLog> GetAllLogs()
        {
            return _logs.ToArray();
        }

        public IEnumerable<RequestLog> GetFilteredLogs(string? method = null, int? statusCode = null)
        {
            var query = _logs.AsEnumerable();

            if (!string.IsNullOrEmpty(method))
                query = query.Where(l => l.Method.Equals(method, StringComparison.OrdinalIgnoreCase));

            if (statusCode.HasValue)
                query = query.Where(l => l.StatusCode == statusCode.Value);

            return query.OrderByDescending(l => l.Timestamp);
        }

        private void SaveLogToFile(RequestLog log)
        {
            try
            {
                File.AppendAllText(_logFilePath, log.ToString() + Environment.NewLine);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка записи лога: {ex.Message}");
            }
        }

        private void LoadLogsFromFile()
        {
            try
            {
                if (File.Exists(_logFilePath))
                {
                    var lines = File.ReadAllLines(_logFilePath);
                    foreach (var line in lines)
                    {
                        // Парсинг строки лога (упрощенный)
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            System.Diagnostics.Debug.WriteLine($"Загружен лог: {line}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка загрузки логов: {ex.Message}");
            }
        }

        public void ClearLogs()
        {
            while (_logs.TryDequeue(out _)) { }
            if (File.Exists(_logFilePath))
                File.WriteAllText(_logFilePath, string.Empty);
        }
    }
}