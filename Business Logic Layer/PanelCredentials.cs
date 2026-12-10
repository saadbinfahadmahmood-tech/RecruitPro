using System.Security.Cryptography;
using System.Text;
using Recruit_Pro.Data_Access_Layer;

namespace Recruit_Pro.Business_Logic_Layer;

public static class PanelCredentials
{
    public static string Version(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

    public static bool IsCurrent(int id, string? version)
    {
        if (string.IsNullOrEmpty(version)) return false;
        var record = InterviewerDAL.GetPanelCredential(id);
        return record?.Hash is string hash && Version(hash) == version;
    }
}
