using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Выбор адреса подключения для записи с несколькими Endpoints: ручной выбор,
    /// фиксированный адрес по умолчанию либо автоматический (первый доступный / самый быстрый
    /// по TCP-пингу порта).
    /// </summary>
    public static class EndpointSelector
    {
        private const int ProbeTimeoutMs = 1500;

        /// <summary>
        /// Возвращает выбранный адрес, либо null, если для Manual-режима решение должен принять
        /// пользователь (UI должен сам показать список) или ни один адрес не ответил.
        /// </summary>
        public static async Task<EndpointEntry> ResolveAsync(ConnectionEntry entry, IProgress<string> progress = null)
        {
            if (entry.Endpoints.Count == 0) return null;
            if (entry.Endpoints.Count == 1) return entry.Endpoints[0];

            switch (entry.SelectionMode)
            {
                case EndpointSelectionMode.FixedDefault:
                    return entry.GetDefaultEndpoint();

                case EndpointSelectionMode.AutoFirstAvailable:
                    foreach (var ep in entry.Endpoints.OrderBy(e => e.Priority))
                    {
                        progress?.Report($"Проверяю {ep}...");
                        if (await ProbeAsync(ep.Host, ep.Port))
                            return ep;
                    }
                    return null;

                case EndpointSelectionMode.AutoFastest:
                    var tasks = entry.Endpoints.Select(async ep =>
                    {
                        var sw = Stopwatch.StartNew();
                        var ok = await ProbeAsync(ep.Host, ep.Port);
                        sw.Stop();
                        return (ep, ok, elapsed: sw.ElapsedMilliseconds);
                    }).ToList();

                    var results = await Task.WhenAll(tasks);
                    var best = results.Where(r => r.ok).OrderBy(r => r.elapsed).FirstOrDefault();
                    return best.ep;

                case EndpointSelectionMode.Manual:
                default:
                    return null;
            }
        }

        public static async Task<bool> ProbeAsync(string host, int port)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var connectTask = client.ConnectAsync(host, port);
                    var completed = await Task.WhenAny(connectTask, Task.Delay(ProbeTimeoutMs));
                    return completed == connectTask && client.Connected;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
