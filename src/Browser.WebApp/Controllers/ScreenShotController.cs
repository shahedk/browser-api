using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Browser.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Browser.WebApp.Controllers
{
    [Route("/Screenshot")]
    public class ScreenShotController : Controller
    {
        private readonly IBrowserService _browserService;

        public ScreenShotController( IBrowserService browserService)
        {
            _browserService = browserService;
        }


        [HttpPost]
        [EnableRateLimiting(RateLimits.Browser)]
        public async Task<ActionResult<BrowserContent>> Post(string url, string script = "", int width=1200, int height=900)
        {
            var content = await _browserService.TakeScreenShotAsync(url, script, height, width, HttpContext.RequestAborted);
            if (!string.IsNullOrEmpty(content.Error))
            {
                return StatusCode(StatusCodes.Status502BadGateway, content);
            }

            return content;
        }

        
        [HttpGet]
        public ActionResult Get(string fileName)
        {
            // Only the name is used, so the request can't reach outside the screenshot folder
            var name = Path.GetFileName(fileName ?? "");
            var filePath = Path.Combine(Constants.OutputFolderPath, Constants.ScreenShotFolderName, name);

            if (Path.GetExtension(name) != ".png" || !System.IO.File.Exists(filePath))
            {
                return NotFound("File not found");
            }

            return PhysicalFile(filePath, "image/png", "screenshot.png");
        }
    }
}
