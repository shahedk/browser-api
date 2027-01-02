using Browser.Core;
using Browser.WebApp.Models;
using Microsoft.AspNetCore.Mvc;

namespace Browser.WebApp.Controllers
{
    // ApiController answers 400 when the body is missing or invalid
    [ApiController]
    [Produces("application/json")]
    [Route("/Script")]
    public class ScriptController : Controller
    {
        private readonly IBrowserService _browserService;

        public ScriptController(IBrowserService browserService)
        {
            _browserService = browserService;
        }

        [HttpPost]
        public ActionResult<BrowserContent> Post([FromBody] BrowserDataModel model)
        {
            var content = _browserService.GetContent(model.Url, model.Script, model.Height, model.Width);
            if (!string.IsNullOrEmpty(content.Error))
            {
                return StatusCode(StatusCodes.Status502BadGateway, content);
            }

            return content;
        }

    }
}
