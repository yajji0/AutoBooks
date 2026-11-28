using Microsoft.AspNetCore.Mvc;

namespace AutoBooks.Controllers.Admin
{
    public class AuditLogsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
