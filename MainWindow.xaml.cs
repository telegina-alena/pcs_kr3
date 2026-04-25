using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HttpServerApp.Models;
using HttpServerApp.Services;

namespace HttpServerApp
{
    public partial class MainWindow : Window
    {
        private HttpServerService? _server;
        private RequestLogger _logger;
        private readonly HttpClient _httpClient = new();

        public MainWindow()
        {
            InitializeComponent();
            _logger = new RequestLogger();
            _logger.OnLogAdded += OnLogAdded;

            _server = new HttpServerService(_logger);
            _server.OnStatsUpdated += UpdateStatsDisplay;
            _server.OnLogUpdated += (log) => Dispatcher.Invoke(() => txtLogs.AppendText($"{log}{Environment.NewLine}"));
        }

        private void OnLogAdded(RequestLog log)
        {
            Dispatcher.Invoke(() =>
            {
                string logText = $"[{log.Timestamp:HH:mm:ss}] {log.Method} {log.Url} - {log.StatusCode} ({log.ResponseTimeMs}ms){Environment.NewLine}";
                txtLogs.AppendText(logText);
                txtLogs.ScrollToEnd();
            });
        }

        private void UpdateStatsDisplay(ServerStats stats)
        {
            Dispatcher.Invoke(() =>
            {
                txtTotalRequests.Text = stats.TotalRequests.ToString();
                txtGetRequests.Text = stats.GetRequests.ToString();
                txtPostRequests.Text = stats.PostRequests.ToString();
                txtUptime.Text = $"{(int)stats.Uptime.TotalHours:D2}:{stats.Uptime.Minutes:D2}:{stats.Uptime.Seconds:D2}";
            });
        }

        private async void BtnStartServer_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(txtPort.Text, out int port))
            {
                MessageBox.Show("Введите корректный номер порта", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                await _server!.StartAsync(port);
                btnStartServer.IsEnabled = false;
                btnStopServer.IsEnabled = true;
                txtPort.IsEnabled = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка запуска сервера: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnStopServer_Click(object sender, RoutedEventArgs e)
        {
            _server?.Stop();
            btnStartServer.IsEnabled = true;
            btnStopServer.IsEnabled = false;
            txtPort.IsEnabled = true;
        }

        private void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string? method = null;
            int? statusCode = null;

            if (cmbMethodFilter.SelectedItem is ComboBoxItem methodItem)
            {
                string methodValue = methodItem.Content.ToString()!;
                if (methodValue != "Все")
                    method = methodValue;
            }

            if (cmbStatusFilter.SelectedItem is ComboBoxItem statusItem)
            {
                string statusValue = statusItem.Content.ToString()!;
                if (statusValue != "Все")
                    statusCode = int.Parse(statusValue);
            }

            var filteredLogs = _logger.GetFilteredLogs(method, statusCode);
            Dispatcher.Invoke(() =>
            {
                txtLogs.Clear();
                foreach (var log in filteredLogs)
                {
                    txtLogs.AppendText(log.ToString() + Environment.NewLine);
                }
            });
        }

        private void BtnClearLogs_Click(object sender, RoutedEventArgs e)
        {
            _logger.ClearLogs();
            Dispatcher.Invoke(() => txtLogs.Clear());
        }

        private async void BtnSendRequest_Click(object sender, RoutedEventArgs e)
        {
            string url = txtUrl.Text;
            string method = (cmbMethod.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "GET";

            try
            {
                HttpResponseMessage response;

                if (method == "GET")
                {
                    response = await _httpClient.GetAsync(url);
                }
                else
                {
                    string body = txtRequestBody.Text;
                    var content = new StringContent(body, Encoding.UTF8, "application/json");
                    response = await _httpClient.PostAsync(url, content);
                }

                string responseBody = await response.Content.ReadAsStringAsync();

                txtResponseStatus.Text = $"Статус: {(int)response.StatusCode} {response.ReasonPhrase}";
                txtResponseBody.Text = FormatJson(responseBody);
            }
            catch (Exception ex)
            {
                txtResponseStatus.Text = "Статус: Ошибка";
                txtResponseBody.Text = ex.Message;
            }
        }

        private async void BtnTestApi_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var response = await _httpClient.GetAsync("https://jsonplaceholder.typicode.com/posts/1");
                string body = await response.Content.ReadAsStringAsync();
                txtResponseStatus.Text = $"Статус: {(int)response.StatusCode} {response.ReasonPhrase}";
                txtResponseBody.Text = FormatJson(body);
            }
            catch (Exception ex)
            {
                txtResponseBody.Text = ex.Message;
            }
        }

        private async void BtnRandomFact_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var response = await _httpClient.GetAsync("https://catfact.ninja/fact");
                string body = await response.Content.ReadAsStringAsync();
                txtResponseStatus.Text = $"Статус: {(int)response.StatusCode} {response.ReasonPhrase}";
                txtResponseBody.Text = FormatJson(body);
            }
            catch (Exception ex)
            {
                txtResponseBody.Text = ex.Message;
            }
        }

        private string FormatJson(string json)
        {
            try
            {
                var obj = JsonSerializer.Deserialize<object>(json);
                return JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true });
            }
            catch
            {
                return json;
            }
        }
    }
}