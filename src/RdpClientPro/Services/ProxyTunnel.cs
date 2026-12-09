using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Локальный TCP-туннель: AxMsRdpClient подключается к 127.0.0.1:LocalPort,
    /// а туннель сам устанавливает соединение с реальным RDP-сервером через
    /// SOCKS5 (с опциональной авторизацией user/pass, RFC 1929) либо через
    /// HTTP CONNECT (с опциональным Proxy-Authorization: Basic).
    /// Контрол ActiveX ничего не знает о прокси — он просто видит обычный TCP.
    /// </summary>
    public class ProxyTunnel : IDisposable
    {
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private readonly ProxySettings _proxy;
        private readonly string _targetHost;
        private readonly int _targetPort;

        public int LocalPort { get; private set; }

        public ProxyTunnel(ProxySettings proxy, string targetHost, int targetPort)
        {
            _proxy = proxy;
            _targetHost = targetHost;
            _targetPort = targetPort;
        }

        public void Start()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            LocalPort = ((IPEndPoint)_listener.LocalEndpoint).Port;

            _cts = new CancellationTokenSource();
            _ = AcceptLoopAsync(_cts.Token);
        }

        private async Task AcceptLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    _ = HandleClientAsync(client, token);
                }
            }
            catch (ObjectDisposedException) { /* listener остановлен — штатное завершение */ }
            catch (Exception) { /* туннель закрыт */ }
        }

        private async Task HandleClientAsync(TcpClient rdpControlSocket, CancellationToken token)
        {
            TcpClient upstream = null;
            try
            {
                upstream = new TcpClient();
                await upstream.ConnectAsync(_proxy.Host, _proxy.Port);

                var upstreamStream = upstream.GetStream();

                if (_proxy.Type == ProxyType.Socks5)
                {
                    await Socks5HandshakeAsync(upstreamStream);
                }
                else if (_proxy.Type == ProxyType.Http)
                {
                    await HttpConnectHandshakeAsync(upstreamStream);
                }

                var localStream = rdpControlSocket.GetStream();

                var t1 = PumpAsync(localStream, upstreamStream, token);
                var t2 = PumpAsync(upstreamStream, localStream, token);
                await Task.WhenAny(t1, t2);
            }
            catch (Exception)
            {
                // Не удалось установить/использовать туннель к прокси — просто закрываем сокет,
                // ActiveX-контрол получит обрыв соединения и покажет стандартную ошибку RDP.
            }
            finally
            {
                rdpControlSocket.Close();
                upstream?.Close();
            }
        }

        private async Task Socks5HandshakeAsync(NetworkStream stream)
        {
            bool auth = _proxy.RequiresAuthentication;
            byte[] greeting = auth ? new byte[] { 0x05, 0x02, 0x00, 0x02 } : new byte[] { 0x05, 0x01, 0x00 };
            await stream.WriteAsync(greeting, 0, greeting.Length);

            var reply = new byte[2];
            await ReadExactAsync(stream, reply, 2);
            if (reply[0] != 0x05) throw new IOException("Прокси не отвечает как SOCKS5.");

            if (reply[1] == 0x02)
            {
                if (!auth) throw new IOException("Прокси требует авторизацию, но она не настроена.");
                var password = SecretProtector.Unprotect(_proxy.ProtectedPassword);
                var userBytes = Encoding.UTF8.GetBytes(_proxy.Username ?? string.Empty);
                var passBytes = Encoding.UTF8.GetBytes(password ?? string.Empty);

                using (var ms = new MemoryStream())
                {
                    ms.WriteByte(0x01);
                    ms.WriteByte((byte)userBytes.Length);
                    ms.Write(userBytes, 0, userBytes.Length);
                    ms.WriteByte((byte)passBytes.Length);
                    ms.Write(passBytes, 0, passBytes.Length);
                    var buf = ms.ToArray();
                    await stream.WriteAsync(buf, 0, buf.Length);
                }

                var authReply = new byte[2];
                await ReadExactAsync(stream, authReply, 2);
                if (authReply[1] != 0x00) throw new IOException("SOCKS5: неверные логин/пароль прокси.");
            }
            else if (reply[1] == 0xFF)
            {
                throw new IOException("SOCKS5: прокси отклонил все методы авторизации.");
            }

            // CONNECT request, адрес как домен (0x03) — работает и для IP, и для имени.
            var hostBytes = Encoding.ASCII.GetBytes(_targetHost);
            using (var ms = new MemoryStream())
            {
                ms.WriteByte(0x05); // VER
                ms.WriteByte(0x01); // CMD = CONNECT
                ms.WriteByte(0x00); // RSV
                ms.WriteByte(0x03); // ATYP = domain name
                ms.WriteByte((byte)hostBytes.Length);
                ms.Write(hostBytes, 0, hostBytes.Length);
                var portBytes = BitConverter.GetBytes((ushort)_targetPort);
                ms.WriteByte(portBytes[1]); // big-endian port
                ms.WriteByte(portBytes[0]);
                var buf = ms.ToArray();
                await stream.WriteAsync(buf, 0, buf.Length);
            }

            var connectReplyHeader = new byte[4];
            await ReadExactAsync(stream, connectReplyHeader, 4);
            if (connectReplyHeader[1] != 0x00)
                throw new IOException($"SOCKS5 CONNECT отклонён, код {connectReplyHeader[1]}.");

            int addrLen;
            switch (connectReplyHeader[3])
            {
                case 0x01: addrLen = 4; break; // IPv4
                case 0x04: addrLen = 16; break; // IPv6
                case 0x03:
                    var lenByte = new byte[1];
                    await ReadExactAsync(stream, lenByte, 1);
                    addrLen = lenByte[0];
                    break;
                default: throw new IOException("SOCKS5: неизвестный тип адреса в ответе.");
            }
            var skip = new byte[addrLen + 2]; // + порт
            await ReadExactAsync(stream, skip, skip.Length);
        }

        private async Task HttpConnectHandshakeAsync(NetworkStream stream)
        {
            var sb = new StringBuilder();
            sb.Append($"CONNECT {_targetHost}:{_targetPort} HTTP/1.1\r\n");
            sb.Append($"Host: {_targetHost}:{_targetPort}\r\n");
            if (_proxy.RequiresAuthentication)
            {
                var password = SecretProtector.Unprotect(_proxy.ProtectedPassword);
                var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_proxy.Username}:{password}"));
                sb.Append($"Proxy-Authorization: Basic {token}\r\n");
            }
            sb.Append("Proxy-Connection: Keep-Alive\r\n\r\n");

            var requestBytes = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(requestBytes, 0, requestBytes.Length);

            // Читаем ответ построчно до пустой строки.
            var responseBuilder = new StringBuilder();
            var singleByte = new byte[1];
            int consecutiveNewlines = 0;
            while (consecutiveNewlines < 4)
            {
                int n = await stream.ReadAsync(singleByte, 0, 1);
                if (n == 0) throw new IOException("Прокси закрыл соединение до ответа на CONNECT.");
                char c = (char)singleByte[0];
                responseBuilder.Append(c);
                if (c == '\r' || c == '\n') consecutiveNewlines++;
                else consecutiveNewlines = 0;
            }

            var statusLine = responseBuilder.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
            var parts = statusLine.Split(' ');
            if (parts.Length < 2 || parts[1] != "200")
                throw new IOException($"HTTP-прокси отклонил CONNECT: {statusLine}");
        }

        private static async Task ReadExactAsync(NetworkStream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = await stream.ReadAsync(buffer, offset, count - offset);
                if (read == 0) throw new IOException("Соединение с прокси закрыто неожиданно.");
                offset += read;
            }
        }

        private static async Task PumpAsync(NetworkStream from, NetworkStream to, CancellationToken token)
        {
            var buffer = new byte[16 * 1024];
            try
            {
                while (!token.IsCancellationRequested)
                {
                    int read = await from.ReadAsync(buffer, 0, buffer.Length, token);
                    if (read == 0) break;
                    await to.WriteAsync(buffer, 0, read, token);
                }
            }
            catch { /* сторона закрыла соединение — нормальное завершение туннеля */ }
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
        }
    }
}
