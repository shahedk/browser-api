using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace Browser.Core.Test
{
    public class PublicNetworkProxyTest
    {
        [Theory]
        [InlineData("192.0.0.8")]
        [InlineData("198.18.0.1")]
        [InlineData("64:ff9b::a9fe:a9fe")] // 169.254.169.254 through NAT64
        [InlineData("2002:7f00:1::")] // 127.0.0.1 through 6to4
        [InlineData("fd00::1")]
        public void Recognizes_Private_Addresses(string address)
        {
            Assert.True(UrlValidator.IsPrivate(IPAddress.Parse(address)));
        }

        [Theory]
        [InlineData("8.8.8.8")]
        [InlineData("192.0.1.1")]
        [InlineData("64:ff9b::808:808")]
        [InlineData("2606:4700::1111")]
        public void Allows_Public_Addresses(string address)
        {
            Assert.False(UrlValidator.IsPrivate(IPAddress.Parse(address)));
        }

        [Fact]
        public async Task Blocks_Private_Redirects_And_Page_Requests()
        {
            var internalRequests = 0;
            using var internalServer = new TestServer(_ =>
            {
                Interlocked.Increment(ref internalRequests);
                return TestServer.Html("internal");
            });
            using var publicServer = new TestServer(path => path switch
            {
                "/redirect" => TestServer.Redirect(internalServer.Url),
                "/frame" => TestServer.Html($"<p>Outer</p><iframe src='{internalServer.Url}'></iframe><img src='{internalServer.Url}'>" +
                                            $"<script>new WebSocket('{internalServer.Url.Replace("http", "ws")}')</script>"),
                _ => TestServer.Html("<p>Hello</p>")
            });

            // Both servers are local, so the port decides which one counts as private
            var internalPort = new Uri(internalServer.Url).Port;
            using var proxy = new PublicNetworkProxy(endPoint => endPoint.Port == internalPort);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                ChromiumSandbox = Environment.GetEnvironmentVariable("Browser__ChromiumSandbox") != "false",
                Proxy = new Proxy { Server = proxy.Url }
            });
            var page = await browser.NewPageAsync();

            await page.GotoAsync(publicServer.Url);
            Assert.Contains("Hello", await page.ContentAsync());

            await Assert.ThrowsAsync<PlaywrightException>(() => page.GotoAsync(publicServer.Url + "redirect"));

            // The failed page is still showing its error page, which can interrupt the next one
            page = await browser.NewPageAsync();
            await page.GotoAsync(publicServer.Url + "frame");
            await page.WaitForTimeoutAsync(500);
            Assert.Contains("Outer", await page.ContentAsync());

            Assert.Equal(0, internalRequests);
        }
    }
}
