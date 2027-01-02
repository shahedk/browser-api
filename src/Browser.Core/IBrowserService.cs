using System.Threading;
using System.Threading.Tasks;

namespace Browser.Core
{
    public interface IBrowserService
    {
        Task<BrowserContent> GetRawHtmlAsync(string url, string script = null, int height = 900, int width = 1200,
            CancellationToken cancellationToken = default);

        Task<BrowserContent> TakeScreenShotAsync(string url, string script = null, int height = 900, int width = 1200,
            CancellationToken cancellationToken = default);

        Task<BrowserContent> GetContentAsync(string url, string script = null, int height = 900, int width = 1200,
            bool takeScreenshot = false, bool saveRawHtml = false, CancellationToken cancellationToken = default);
    }
}
