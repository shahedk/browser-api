using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Browser.Core.Test
{
    /// <summary>A small local web server, so the tests don't depend on a live site.</summary>
    internal sealed class TestServer : IDisposable
    {
        private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly Func<string, string> _respond;
        private readonly ConcurrentBag<TcpClient> _unanswered = new ConcurrentBag<TcpClient>();

        public string Url { get; }

        /// <param name="respond">Turns a request path into a response. Return null to never answer.</param>
        public TestServer(Func<string, string> respond)
        {
            _respond = respond;
            _listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
            _ = Task.Run(AcceptLoop);
        }

        public static string Html(string body) =>
            "HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n" +
            $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";

        public static string Redirect(string location) =>
            $"HTTP/1.1 302 Found\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

        public void Dispose()
        {
            _listener.Stop();
            foreach (var client in _unanswered)
            {
                client.Dispose();
            }
        }

        private async Task AcceptLoop()
        {
            try
            {
                while (true)
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => Answer(client));
                }
            }
            catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                // The server was stopped
            }
        }

        private async Task Answer(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[8192];
                var read = await stream.ReadAsync(buffer);
                var requestLine = Encoding.ASCII.GetString(buffer, 0, read).Split(' ');

                var response = requestLine.Length > 1 ? _respond(requestLine[1]) : "";
                if (response == null)
                {
                    _unanswered.Add(client); // Keeps the connection open without an answer
                    return;
                }

                await stream.WriteAsync(Encoding.UTF8.GetBytes(response));
                client.Close();
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is SocketException)
            {
                // The browser closed the connection first
            }
        }
    }
}
