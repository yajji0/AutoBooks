using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers.Admin
{
    public class DeliveriesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
