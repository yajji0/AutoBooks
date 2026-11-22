using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    public class AccountController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
