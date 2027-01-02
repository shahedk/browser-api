using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace Browser.Core
{
    /// <summary>
    /// Opens pages in headless Chromium. One browser process is shared, and each request gets
    /// its own context, so cookies and storage are never shared between requests.
    /// </summary>
    public sealed class ChromiumBrowser : IBrowser, IAsyncDisposable
    {
        private const int MaxWindowSize = 10000;

        // Gives the page time to finish its own scripts and rendering after it has loaded
        private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);

        private readonly BrowserOptions _options;
        private readonly SemaphoreSlim _launchLock = new SemaphoreSlim(1, 1);
        private readonly Lazy<PublicNetworkProxy> _proxy = new Lazy<PublicNetworkProxy>(() => new PublicNetworkProxy());
        private IPlaywright _playwright;
        private Microsoft.Playwright.IBrowser _browser;

        public ChromiumBrowser(BrowserOptions options = null)
        {
            _options = options ?? new BrowserOptions();
        }

        public async Task<BrowserContent> GetContentAsync(BrowserSettings settings, CancellationToken cancellationToken = default)
        {
            var content = new BrowserContent(settings.UniqueId, settings.TakeScreenShot, settings.SaveRawHtml);
            var log = new PageLog(settings.IsDebugMode, settings.LogToConsole);

            try
            {
                if (settings.WindowWidth < 1 || settings.WindowWidth > MaxWindowSize ||
                    settings.WindowHeight < 1 || settings.WindowHeight > MaxWindowSize)
                {
                    throw new ArgumentException($"Width and height must be between 1 and {MaxWindowSize}.");
                }

                var url = UrlValidator.Validate(settings.PageUrl, settings.AllowPrivateNetworks);
                var browser = await GetBrowserAsync(cancellationToken);

                await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
                {
                    ViewportSize = new ViewportSize { Width = settings.WindowWidth, Height = settings.WindowHeight },
                    AcceptDownloads = false,
                    Proxy = settings.AllowPrivateNetworks ? null : new Proxy { Server = _proxy.Value.Url },
                    BypassCSP = true // Otherwise a page's content security policy can block the submitted script
                });
                context.SetDefaultTimeout(0); // The time limit below covers all steps together

                var work = LoadPageAsync(context, url, settings, content, log);
                try
                {
                    content.ParsedData = await work.WaitAsync(TimeSpan.FromSeconds(settings.TimeoutSeconds), cancellationToken);
                }
                catch (Exception) when (!work.IsCompleted)
                {
                    // Closing the context ends the work with an error that nobody needs
                    _ = work.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    cancellationToken.ThrowIfCancellationRequested();
                    throw new TimeoutException($"Page did not finish within {settings.TimeoutSeconds} seconds.");
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                content.Error = FirstLine(ex.Message);
                log.Add("Error: " + content.Error);
            }

            content.ConsoleOutput = log.ToString();
            return content;
        }

        public async ValueTask DisposeAsync()
        {
            if (_browser != null)
            {
                await _browser.DisposeAsync();
            }

            if (_proxy.IsValueCreated)
            {
                _proxy.Value.Dispose();
            }

            _playwright?.Dispose();
            _launchLock.Dispose();
        }

        private static async Task<string> LoadPageAsync(IBrowserContext context, string url, BrowserSettings settings,
            BrowserContent content, PageLog log)
        {
            var page = await context.NewPageAsync();
            page.PageError += (_, error) => log.Add("Script error: " + FirstLine(error));

            log.Add($"Opening {url} at {settings.WindowWidth}x{settings.WindowHeight}");
            try
            {
                var response = await page.GotoAsync(url);
                log.Add("Page loaded with status " + response?.Status);
            }
            catch (PlaywrightException ex)
            {
                throw new InvalidOperationException("Page could not be loaded: " + FirstLine(ex.Message));
            }

            await Task.Delay(SettleTime);

            await page.EvaluateAsync(
                "() => { window.scan_waitTime = 500; window.scan_data = []; window.scan_error = []; window.scan_status = 'pending'; }");

            if (string.IsNullOrWhiteSpace(settings.Script))
            {
                await page.EvaluateAsync("() => { window.scan_status = 'done'; }");
            }
            else
            {
                log.Add("Running the submitted script");
                await page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = settings.Script });

                // The script can ask for more time
                var waitTime = await page.EvaluateAsync<double>("() => Number(window.scan_waitTime) || 100");
                waitTime = Math.Clamp(waitTime, 0, settings.TimeoutSeconds * 1000.0);
                log.Add($"Waiting {waitTime} ms for the script");
                await Task.Delay(TimeSpan.FromMilliseconds(waitTime));
            }

            var data = await CollectDataAsync(page);
            data["instanceId"] = settings.UniqueId;
            data["screenShotFileName"] = "";
            data["rawHtmlFileName"] = "";

            if (settings.TakeScreenShot)
            {
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = Path.Combine(Constants.OutputFolderPath, content.ScreenShotPath),
                    FullPage = true
                });
                data["screenShotFileName"] = content.ScreenShotPath;
                log.Add("Screenshot saved");
            }

            if (settings.SaveRawHtml)
            {
                await File.WriteAllTextAsync(content.RawHtmlPath, await page.ContentAsync());
                data["rawHtmlFileName"] = Path.GetFileName(content.RawHtmlPath);
                log.Add("Html saved");
            }

            return data.ToJsonString();
        }

        private static async Task<JsonObject> CollectDataAsync(IPage page)
        {
            try
            {
                var json = await page.EvaluateAsync<string>(
                    @"() => JSON.stringify({
                        data: window.scan_data,
                        errors: window.scan_error ? [window.scan_error] : [],
                        status: window.scan_status,
                        count: window.scan_data ? window.scan_data.length : 0
                    })");

                return JsonNode.Parse(json).AsObject();
            }
            catch (Exception ex) when (ex is PlaywrightException || ex is JsonException ||
                                       ex is InvalidOperationException || ex is ArgumentNullException)
            {
                throw new InvalidOperationException("Could not read the data collected by the script: " + FirstLine(ex.Message));
            }
        }

        private async Task<Microsoft.Playwright.IBrowser> GetBrowserAsync(CancellationToken cancellationToken)
        {
            await _launchLock.WaitAsync(cancellationToken);
            try
            {
                // Also starts a new browser when the previous one crashed
                if (_browser == null || !_browser.IsConnected)
                {
                    _playwright ??= await Playwright.CreateAsync();
                    _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
                    {
                        ChromiumSandbox = _options.ChromiumSandbox,
                        // WebRTC would otherwise connect without using the proxy
                        Args = new[] { "--force-webrtc-ip-handling-policy=disable_non_proxied_udp" }
                    });
                }

                return _browser;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The details can include server paths, so they only go to the server's console
                Console.Error.WriteLine(ex);
                throw new InvalidOperationException("The browser could not be started. See the server log for details.");
            }
            finally
            {
                _launchLock.Release();
            }
        }

        private static string FirstLine(string text)
        {
            return text.Split('\n', 2)[0].Trim();
        }
    }
}
