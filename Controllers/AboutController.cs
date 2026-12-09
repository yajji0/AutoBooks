using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    public class AboutController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }
    }
}
