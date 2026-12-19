using Microsoft.AspNetCore.Mvc;

namespace AspNetDemoPortalAPI.Controllers
{
    [ApiController]
    [Route("/")]
    public class RootController : ControllerBase
    {
        [HttpGet]
        public string Get() => "API is running.";
        // GET /health is served by the health checks in Program.cs (includes a database check)
    }
}
