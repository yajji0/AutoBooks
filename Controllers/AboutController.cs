using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    // Public information page. No login required.
    public class AboutController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }
    }
}
