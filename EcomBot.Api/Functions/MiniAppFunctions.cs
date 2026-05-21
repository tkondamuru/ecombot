using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace EcomBot.Api.Functions
{
    public class MiniAppFunctions
    {
        private readonly ILogger<MiniAppFunctions> _logger;

        public MiniAppFunctions(ILogger<MiniAppFunctions> logger)
        {
            _logger = logger;
        }

        [Function("TestApp")]
        public IActionResult RunTest([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "app/test")] HttpRequest req)
        {
            string html = "<html><body><h1>App is working!</h1></body></html>";
            return new ContentResult { Content = html, ContentType = "text/html; charset=utf-8" };
        }
    }
}
