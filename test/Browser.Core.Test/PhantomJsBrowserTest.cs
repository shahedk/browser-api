using System.IO;
using Xunit;

namespace Browser.Core.Test
{
    public class PhantomJsBrowserTest
    {
        [Fact]
        public void GetRawHtml()
        {
            using var server = new TestServer(_ => TestServer.Html("<p id='greeting'></p><script>document.getElementById('greeting').innerHTML = 'Hello ' + 'there';</script>"));
            var settings = new BrowserSettings()
            {
                TakeScreenShot = false,
                SaveRawHtml = true,
                PageUrl = server.Url,
                AllowPrivateNetworks = true
            };

            var content = new PhantomJsBrowser().GetContent(settings);

            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
            Assert.Equal($"{settings.UniqueId}.html", Path.GetFileName(content.RawHtmlPath));
            Assert.Contains("Hello there", File.ReadAllText(content.RawHtmlPath));
        }

        [Fact]
        public void GetScreenShot()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));
            var settings = new BrowserSettings()
            {
                TakeScreenShot = true,
                SaveRawHtml = false,
                PageUrl = server.Url,
                AllowPrivateNetworks = true
            };

            var content = new PhantomJsBrowser().GetContent(settings);

            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
            Assert.Equal($"{settings.UniqueId}.png", Path.GetFileName(content.ScreenShotPath));

            var image = File.ReadAllBytes(Path.Combine(Constants.OutputFolderPath, content.ScreenShotPath));
            Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, image[..4]);
        }
    }
}
