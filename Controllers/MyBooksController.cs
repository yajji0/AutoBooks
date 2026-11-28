using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers
{
    public class MyBooksController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
