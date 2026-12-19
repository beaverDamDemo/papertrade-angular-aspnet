using Microsoft.AspNetCore.Mvc;

namespace PaperTrade.Api.Controllers
{
    [ApiController]
    [Route("/")]
    public class RootController : ControllerBase
    {
        [HttpGet]
        public string Get() => "PaperTrade API is running.";
        // GET /health is served by the health checks in Program.cs (includes a database check)
    }
}
