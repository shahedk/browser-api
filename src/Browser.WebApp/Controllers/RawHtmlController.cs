using Browser.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Browser.WebApp.Controllers
{
    [Route("/RawHtml")]
    [EnableRateLimiting(RateLimits.Browser)]
    public class RawHtmlController : Controller
    {
        private readonly IBrowserService _browserService;
        public RawHtmlController(IBrowserService browserService)
        {
            _browserService = browserService;
        }

        [HttpPost]
        public ActionResult Post(string url, string script = "", int width = 1600, int height = 1200)
        {
            var content = _browserService.GetRawHtml(url, script, height, width);
            if (!string.IsNullOrEmpty(content.Error))
            {
                return StatusCode(StatusCodes.Status502BadGateway, content.Error);
            }

            return PhysicalFile(content.RawHtmlPath, "text/html", Path.GetFileName(content.RawHtmlPath));
        }


        [HttpGet]
        public ActionResult Get(string url, string script = "", int width = 1600, int height = 1200)
        {
            var content = _browserService.GetRawHtml(url, script, height, width);
            if (!string.IsNullOrEmpty(content.Error))
            {
                return StatusCode(StatusCodes.Status502BadGateway, content.Error);
            }

            return PhysicalFile(content.RawHtmlPath, "text/html", Path.GetFileName(content.RawHtmlPath));
        }
    }
}
