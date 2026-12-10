using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace AutoBooks.Controllers
{
    // Shared helpers for Step 2 partials and Step 5 limits.
    public static class PartialHelper
    {
        public static bool IsPartial(HttpContext context) =>
            string.Equals(context.Request.Headers["X-Partial"].ToString(), "1", StringComparison.Ordinal);

        public static async Task<IActionResult> PartialOrView(Controller controller, string partialName, object model, string? viewName = null)
        {
            if (IsPartial(controller.HttpContext))
            {
                controller.ViewData.Model = model;
                return new PartialViewResult
                {
                    ViewName = partialName,
                    ViewData = new ViewDataDictionary(controller.ViewData)
                };
            }
            return controller.View(viewName, model);
        }
    }
}
