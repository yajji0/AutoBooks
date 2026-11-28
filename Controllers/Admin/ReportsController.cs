using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers.Admin
{
    public class ReportsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
