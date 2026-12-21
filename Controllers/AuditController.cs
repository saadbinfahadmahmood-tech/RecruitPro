using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Business_Logic_Layer;

namespace Recruit_Pro.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditController : Controller
{
    [HttpGet]
    public IActionResult Index(string? role, long? before)
    {
        if (role is not ("Recruiter" or "Interviewer" or "CEO" or "Anonymous")) role = null;
        ViewBag.Role = role;
        return View(AuditTrail.Read(role, before));
    }
}
