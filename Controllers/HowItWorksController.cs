using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    public class HowItWorksController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
