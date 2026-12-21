using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.RateLimiting;

namespace Recruit_Pro.Controllers
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AuthenticationsController(IConfiguration configuration) : Controller
    {
        // Login page. When there is no recruiter yet, the page asks to create the first account.
        [AllowAnonymous, HttpGet]
        public IActionResult Index(string? returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.FirstRun = RecruiterDAL.CountRecruiters() == 0;
            ViewBag.SetupEnabled = !string.IsNullOrWhiteSpace(configuration["RecruiterSetup:Key"]);
            return View();
        }

        [AllowAnonymous, HttpPost, EnableRateLimiting("sign-in")]
        public async Task<IActionResult> Login(string? email, string password, string? returnUrl)
        {
            email = email?.Trim();
            Recruiter? recruiter = email is { Length: > 0 and <= 254 } ? RecruiterDAL.GetRecruiterByEmail(email) : null;
            bool ok = false;
            if (recruiter != null && !string.IsNullOrEmpty(password) && password.Length <= 512)
            {
                if (PasswordHasher.IsHashed(recruiter.password_hash))
                {
                    ok = PasswordHasher.Verify(password, recruiter.password_hash);
                }
                else if (recruiter.password_hash == password)
                {
                    // old account saved with a plain password: accept it once and store a proper hash
                    ok = true;
                    RecruiterDAL.UpdatePasswordHash(recruiter.recruiter_id, PasswordHasher.Hash(password));
                }
            }
            if (!ok)
            {
                TempData["Error"] = "Invalid email address or password.";
                return RedirectToAction("Index", new { returnUrl = returnUrl });
            }

            await SignIn(recruiter!);
            AuditTrail.SignedIn(HttpContext, "Recruiter", recruiter!.recruiter_id, recruiter.username);
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index", "Dashboard");
        }

        // Only possible while the recruiter table is empty (first run)
        [AllowAnonymous, HttpPost, EnableRateLimiting("sign-in")]
        public async Task<IActionResult> Register(string username, string email, string password, string confirm_password, string? setupKey)
        {
            var configuredKey = configuration["RecruiterSetup:Key"];
            if (string.IsNullOrWhiteSpace(configuredKey) || setupKey is null || setupKey.Length > 512 ||
                !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey)),
                    SHA256.HashData(Encoding.UTF8.GetBytes(setupKey))))
            {
                TempData["Error"] = "The recruiter setup key is invalid or setup is disabled.";
                return RedirectToAction("Index");
            }
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            {
                TempData["Error"] = "Name, email address and password are required.";
                return RedirectToAction("Index");
            }
            if (password.Length is < 12 or > 128 || password != confirm_password)
            {
                TempData["Error"] = "Use a matching password between 12 and 128 characters.";
                return RedirectToAction("Index");
            }
            Recruiter recruiter = new Recruiter();
            recruiter.recruiter_id = "REC-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            recruiter.username = username.Trim();
            recruiter.email = email.Trim();
            recruiter.password_hash = PasswordHasher.Hash(password);
            if (!RecruiterDAL.TryInsertFirstRecruiter(recruiter))
            {
                TempData["Error"] = "A recruiter account already exists, or setup is in progress. Please sign in or try again.";
                return RedirectToAction("Index");
            }
            await SignIn(recruiter);
            AuditTrail.SignedIn(HttpContext, "Recruiter", recruiter.recruiter_id, recruiter.username);
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index");
        }

        private async Task SignIn(Recruiter recruiter)
        {
            List<Claim> claims = new List<Claim>
            {
                new Claim("recruiter_id", recruiter.recruiter_id),
                new Claim(ClaimTypes.Name, recruiter.username)
            };
            ClaimsIdentity identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        }
    }
}
