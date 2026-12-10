using System.Security.Claims;

namespace Recruit_Pro.Business_Logic_Layer
{
    public static class UserExtensions
    {
        // id of the logged in recruiter (stored in the login cookie)
        public static string RecruiterId(this ClaimsPrincipal user)
        {
            Claim? claim = user.FindFirst("recruiter_id");
            return claim == null ? "" : claim.Value;
        }
    }
}
