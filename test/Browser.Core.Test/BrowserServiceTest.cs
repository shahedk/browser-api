using System;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Browser.Core.Test
{
    public class BrowserServiceTest
    {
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
        public void Uses_Requested_Window_Size_And_Keeps_Quotes_In_Url()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));
            var service = new BrowserService(new BrowserOptions { AllowPrivateNetworks = true });

            var content = service.GetContent(server.Url + "?q=\" 1 2 \"",
                "scan_data = [window.innerWidth, window.innerHeight]; scan_status = 'done';", 432, 765);

            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
            Assert.Equal(new[] { 765, 432 }, JObject.Parse(content.ParsedData)["data"].ToObject<int[]>());
        }

        [Fact]
        public void Reports_Page_That_Cannot_Be_Loaded()
        {
            string url;
            using (var server = new TestServer(_ => null))
            {
                url = server.Url;
            }

            var service = new BrowserService(new BrowserOptions { AllowPrivateNetworks = true });

            Assert.Contains("Page could not be loaded", service.GetContent(url).Error);
        }

        [Fact]
        public void Times_Out_When_Page_Never_Responds()
        {
            using var server = new TestServer(_ => null);
            var service = new BrowserService(new BrowserOptions { AllowPrivateNetworks = true, TimeoutSeconds = 2 });

            var watch = Stopwatch.StartNew();
            var content = service.GetContent(server.Url);

            Assert.Contains("did not finish within 2 seconds", content.Error);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15));
        }
    }
}
