using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Browser.Core.Test
{
    public class BrowserServiceTest : IAsyncLifetime
    {
        private readonly BrowserOptions _options = new BrowserOptions
        {
            AllowPrivateNetworks = true,
            // Lets the tests run where Chromium's sandbox isn't available, such as in Docker
            ChromiumSandbox = Environment.GetEnvironmentVariable("Browser__ChromiumSandbox") != "false"
        };

        private readonly ChromiumBrowser _browser;
        private readonly BrowserService _service;

        public BrowserServiceTest()
        {
            _browser = new ChromiumBrowser(_options);
            _service = new BrowserService(_browser, _options);
        }

        private static CancellationToken Token => TestContext.Current.CancellationToken;

        public ValueTask InitializeAsync() => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => _browser.DisposeAsync();

        [Theory]
        [InlineData("file:///etc/passwd")]
        [InlineData("not a url")]
        [InlineData(null)]
        [InlineData("http://127.0.0.1/")]
        [InlineData("http://2130706433/")]
        [InlineData("http://localhost/")]
        [InlineData("http://169.254.169.254/latest/meta-data")]
        [InlineData("http://192.168.1.1/")]
        [InlineData("http://[::1]/")]
        [InlineData("http://[::ffff:10.0.0.1]/")]
        public void Rejects_Unsafe_Urls(string url)
        {
            Assert.Throws<ArgumentException>(() => UrlValidator.Validate(url, false));
        }

        [Fact]
        public void Allows_Public_And_OptedIn_Private_Urls()
        {
            Assert.Equal("http://8.8.8.8/", UrlValidator.Validate("http://8.8.8.8", false));
            Assert.Equal("http://127.0.0.1/", UrlValidator.Validate("http://127.0.0.1", true));
        }

        [Fact]
        public async Task Returns_Html_After_Page_Scripts_Ran()
        {
            using var server = new TestServer(_ => TestServer.Html("<p id='greeting'></p><script>document.getElementById('greeting').innerHTML = 'Hello ' + 'there';</script>"));

            var content = await _service.GetRawHtmlAsync(server.Url, cancellationToken: Token);

            AssertNoError(content);
            Assert.Equal($"{content.UniqueId}.html", Path.GetFileName(content.RawHtmlPath));
            Assert.Contains("Hello there", await File.ReadAllTextAsync(content.RawHtmlPath, Token));
        }

        [Fact]
        public async Task Saves_Screenshot_Of_Requested_Width()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));

            var content = await _service.TakeScreenShotAsync(server.Url, height: 432, width: 765, cancellationToken: Token);

            AssertNoError(content);
            var image = await File.ReadAllBytesAsync(Path.Combine(Constants.OutputFolderPath, content.ScreenShotPath), Token);
            Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, image[..4]);
            Assert.Equal(765, (image[18] << 8) + image[19]); // Width in the png header
        }

        [Fact]
        public async Task Uses_Requested_Window_Size_And_Keeps_Quotes_In_Url()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));

            var content = await _service.GetContentAsync(server.Url + "?q=\" 1 2 \"",
                "scan_data = [window.innerWidth, window.innerHeight]; scan_status = 'done';", 432, 765, cancellationToken: Token);

            AssertNoError(content);
            Assert.Equal(new[] { 765, 432 }, JObject.Parse(content.ParsedData)["data"].ToObject<int[]>());
        }

        [Fact]
        public async Task Returns_Data_Collected_By_Script()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));
            var script = await File.ReadAllTextAsync(Path.Combine("Test_Data", "Scripts", "page-info.js"), Token);

            var content = await _service.GetContentAsync(server.Url, script, cancellationToken: Token);

            AssertNoError(content);
            Assert.Equal("Test title", (string)JObject.Parse(content.ParsedData)["data"][0]["title"]);
        }

        [Fact]
        public async Task Script_Runs_On_Page_With_Content_Security_Policy()
        {
            using var server = new TestServer(_ => TestServer.Html("<meta http-equiv='Content-Security-Policy' content=\"script-src 'none'\"><p>Hello</p>"));

            var content = await _service.GetContentAsync(server.Url, "scan_data = ['ran'];", cancellationToken: Token);

            AssertNoError(content);
            Assert.Equal("ran", (string)JObject.Parse(content.ParsedData)["data"][0]);
        }

        [Fact]
        public async Task Script_Error_Is_In_Plain_Text_Log()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));

            var content = await _service.GetContentAsync(server.Url, "throw new Error('script went wrong');", cancellationToken: Token);

            Assert.Contains("script went wrong", content.ConsoleOutput);
            Assert.DoesNotContain("<br", content.ConsoleOutput);
        }

        [Fact]
        public async Task Reports_Page_That_Cannot_Be_Loaded()
        {
            string url;
            using (var server = new TestServer(_ => null))
            {
                url = server.Url;
            }

            var content = await _service.GetContentAsync(url, cancellationToken: Token);

            Assert.Contains("Page could not be loaded", content.Error);
        }

        [Fact]
        public async Task Times_Out_When_Page_Never_Responds()
        {
            using var server = new TestServer(_ => null);

            await AssertTimesOut(server.Url, null);
        }

        [Fact]
        public async Task Times_Out_When_Script_Never_Ends()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));

            await AssertTimesOut(server.Url, "while (true) { }");
        }

        private async Task AssertTimesOut(string url, string script)
        {
            _options.TimeoutSeconds = 4;

            var watch = Stopwatch.StartNew();
            var content = await _service.GetContentAsync(url, script, cancellationToken: Token);

            Assert.Contains("did not finish within 4 seconds", content.Error);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), watch.Elapsed.ToString());
        }

        private static void AssertNoError(BrowserContent content)
        {
            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
        }
    }
}
