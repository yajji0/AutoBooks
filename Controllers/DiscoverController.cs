using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    public class DiscoverController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
