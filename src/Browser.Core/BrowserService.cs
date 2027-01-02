using System.Threading;
using System.Threading.Tasks;

namespace Browser.Core
{
    public class BrowserService : IBrowserService
    {
        private readonly IBrowser _browser;
        private readonly BrowserOptions _options;

        public BrowserService(IBrowser browser, BrowserOptions options = null)
        {
            _browser = browser;
            _options = options ?? new BrowserOptions();
        }

        public Task<BrowserContent> GetRawHtmlAsync(string url, string script = null, int height = 900, int width = 1200,
            CancellationToken cancellationToken = default)
        {
            return GetContentAsync(url, script, height, width, false, true, cancellationToken);
        }

        public Task<BrowserContent> TakeScreenShotAsync(string url, string script = null, int height = 900, int width = 1200,
            CancellationToken cancellationToken = default)
        {
            return GetContentAsync(url, script, height, width, true, false, cancellationToken);
        }

        public Task<BrowserContent> GetContentAsync(string url, string script = null, int height = 900, int width = 1200,
            bool takeScreenshot = false, bool saveRawHtml = false, CancellationToken cancellationToken = default)
        {
            var settings = new BrowserSettings()
            {
                TakeScreenShot = takeScreenshot,
                SaveRawHtml = saveRawHtml,
                PageUrl = url,
                Script = script,
                WindowHeight = height,
                WindowWidth = width,
                AllowPrivateNetworks = _options.AllowPrivateNetworks,
                TimeoutSeconds = _options.TimeoutSeconds,
                LogToConsole = _options.LogToConsole
            };

            return _browser.GetContentAsync(settings, cancellationToken);
        }
    }
}
