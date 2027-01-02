using System.Threading;
using System.Threading.Tasks;

namespace Browser.Core
{
    public interface IBrowser
    {
        Task<BrowserContent> GetContentAsync(BrowserSettings settings, CancellationToken cancellationToken = default);
    }
}
