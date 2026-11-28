using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers.Admin
{
    public class SettingsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
