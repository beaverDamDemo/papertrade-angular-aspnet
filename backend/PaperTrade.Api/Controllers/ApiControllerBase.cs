using Microsoft.AspNetCore.Mvc;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Controllers
{
    /// <summary>Shared helpers: turning service errors into ProblemDetails responses.</summary>
    public abstract class ApiControllerBase : ControllerBase
    {
        /// <summary>Field errors become 400 validation problems keyed by the field; others keep their status.</summary>
        protected ActionResult FromError(ServiceError error)
        {
            if (error.Field != null)
            {
                ModelState.AddModelError(error.Field, error.Title);
                return ValidationProblem(ModelState);
            }
            return Problem(statusCode: error.Status, title: error.Title);
        }
    }
}
