using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;

namespace Recruit_Pro.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Index()
        {
            DashboardStats stats = DashboardDAL.GetStats();
            return View(stats);
        }

        [Microsoft.AspNetCore.Mvc.ResponseCache(Duration = 0, Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.None, NoStore = true)]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [IgnoreAntiforgeryToken]
        public IActionResult Error()
        {
            Response.StatusCode = 500;
            return View("Status", 500);
        }

        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [IgnoreAntiforgeryToken]
        public IActionResult Status(int code)
        {
            code = code is 400 or 403 or 404 or 405 or 413 or 429 or 500 ? code : 404;
            Response.StatusCode = code;
            return View(code);
        }
    }
}
