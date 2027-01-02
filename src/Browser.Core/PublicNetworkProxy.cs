using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Browser.Core
{
    /// <summary>
    /// A local proxy that refuses connections to private networks. The browser sends all its traffic
    /// through it, so redirects and requests made by a page are checked as well as the first url.
    /// It connects to the address it checked, so a host name can't resolve to another one afterwards.
    /// </summary>
    public sealed class PublicNetworkProxy : IDisposable
    {
        private const int MaxHeaderBytes = 64 * 1024;
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(30);

        private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stopping = new CancellationTokenSource();
        private readonly Func<IPEndPoint, bool> _isBlocked;

        public string Url { get; }

        /// <param name="isBlocked">Replaces the check for private addresses. Used by the tests.</param>
        public PublicNetworkProxy(Func<IPEndPoint, bool> isBlocked = null)
        {
            _isBlocked = isBlocked ?? (endPoint => UrlValidator.IsPrivate(endPoint.Address));
            _listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
            _ = Task.Run(AcceptLoopAsync);
        }

        public void Dispose()
        {
            _stopping.Cancel();
            _listener.Stop();
        }

        private async Task AcceptLoopAsync()
        {
            while (!_stopping.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(_stopping.Token);
                    _ = Task.Run(() => HandleAsync(client));
                }
                catch (Exception) when (_stopping.IsCancellationRequested)
                {
                    return;
                }
                catch (SocketException)
                {
                    // That client went away or the system is out of sockets. Keep serving the others.
                    await Task.Delay(50);
                }
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var browser = client.GetStream();
                    var (header, bodyStart) = await ReadHeaderAsync(browser);
                    if (header == null)
                    {
                        return;
                    }

                    var lines = header.Split("\r\n");
                    var requestLine = lines[0].Split(' ');
                    if (requestLine.Length != 3)
                    {
                        return;
                    }

                    // CONNECT is used for https and web sockets, and has only a host and port
                    var isTunnel = requestLine[0] == "CONNECT";
                    if (!Uri.TryCreate(isTunnel ? "http://" + requestLine[1] : requestLine[1], UriKind.Absolute, out var target) ||
                        target.Scheme != Uri.UriSchemeHttp)
                    {
                        return;
                    }

                    using var server = await ConnectAsync(target.DnsSafeHost, target.Port);
                    if (server == null)
                    {
                        // A plain http request gets no answer, because the browser would show one as the page
                        if (isTunnel)
                        {
                            await WriteAsync(browser, "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n");
                        }

                        return;
                    }

                    var site = server.GetStream();
                    if (isTunnel)
                    {
                        await WriteAsync(browser, "HTTP/1.1 200 Connection Established\r\n\r\n");
                    }
                    else
                    {
                        // One request per connection, because the next one can be for another host
                        var headers = lines.Skip(1).Where(line =>
                            !line.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase) &&
                            !line.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase));
                        await WriteAsync(site, $"{requestLine[0]} {target.PathAndQuery} {requestLine[2]}\r\n" +
                                               string.Concat(headers.Select(line => line + "\r\n")) +
                                               "Connection: close\r\n\r\n");
                    }

                    await site.WriteAsync(bodyStart, _stopping.Token);
                    await RelayAsync(browser, site, server);
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException ||
                                           ex is OperationCanceledException || ex is ObjectDisposedException)
                {
                    // Either side closed the connection
                }
            }
        }

        private async Task<TcpClient> ConnectAsync(string host, int port)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
            timeout.CancelAfter(ConnectTimeout);

            var addresses = await Dns.GetHostAddressesAsync(host, timeout.Token);
            if (addresses.Length == 0 || addresses.Any(address => _isBlocked(new IPEndPoint(address, port))))
            {
                return null;
            }

            SocketException lastError = null;
            foreach (var address in addresses)
            {
                var server = new TcpClient(address.AddressFamily);
                try
                {
                    await server.ConnectAsync(address, port, timeout.Token);
                    return server;
                }
                catch (SocketException ex)
                {
                    server.Dispose();
                    lastError = ex;
                }
                catch
                {
                    server.Dispose();
                    throw;
                }
            }

            throw lastError;
        }

        private async Task RelayAsync(NetworkStream browser, NetworkStream site, TcpClient server)
        {
            var upload = browser.CopyToAsync(site, _stopping.Token);
            var download = site.CopyToAsync(browser, _stopping.Token);

            if (await Task.WhenAny(upload, download) == upload)
            {
                // The browser has nothing more to send, but can still be reading the answer
                await upload;
                server.Client.Shutdown(SocketShutdown.Send);
                await download;
                return;
            }

            // The streams are closed when this returns, which also ends the upload
            _ = upload.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            await download;
        }

        /// <summary>Reads up to the empty line that ends the header. What follows is the start of the body.</summary>
        private async Task<(string Header, ReadOnlyMemory<byte> BodyStart)> ReadHeaderAsync(NetworkStream stream)
        {
            var buffer = new byte[MaxHeaderBytes];
            var length = 0;

            while (length < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(length), _stopping.Token);
                if (read == 0)
                {
                    break;
                }

                length += read;
                var end = buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8);
                if (end >= 0)
                {
                    return (Encoding.Latin1.GetString(buffer, 0, end), buffer.AsMemory(end + 4, length - end - 4));
                }
            }

            return (null, default);
        }

        private async Task WriteAsync(NetworkStream stream, string text)
        {
            await stream.WriteAsync(Encoding.Latin1.GetBytes(text), _stopping.Token);
        }
    }
}
