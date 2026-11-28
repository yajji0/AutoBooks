using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers.Admin
{
    public class OverviewController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
