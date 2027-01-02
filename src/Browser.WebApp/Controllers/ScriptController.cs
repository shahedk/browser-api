using Browser.Core;
using Browser.WebApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Browser.WebApp.Controllers
{
    // ApiController answers 400 when the body is missing or invalid
    [ApiController]
    [Produces("application/json")]
    [Route("/Script")]
    [EnableRateLimiting(RateLimits.Browser)]
    public class ScriptController : Controller
    {
        private readonly IBrowserService _browserService;

        public ScriptController(IBrowserService browserService)
        {
            _browserService = browserService;
        }

        [HttpPost]
        public async Task<ActionResult<BrowserContent>> Post([FromBody] BrowserDataModel model)
        {
            var content = await _browserService.GetContentAsync(model.Url, model.Script, model.Height, model.Width,
                cancellationToken: HttpContext.RequestAborted);
            if (!string.IsNullOrEmpty(content.Error))
            {
                return StatusCode(StatusCodes.Status502BadGateway, content);
            }

            return content;
        }

    }
}
