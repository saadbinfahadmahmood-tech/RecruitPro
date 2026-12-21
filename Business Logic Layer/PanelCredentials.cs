using System.Security.Cryptography;
using System.Text;
using Recruit_Pro.Data_Access_Layer;

namespace Recruit_Pro.Business_Logic_Layer;

public static class PanelCredentials
{
    public static string Version(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

    public static (int Id, string Name, string Hash)? Authenticate(string? name, string? password, bool ceo = false)
    {
        name = name?.Trim();
        if (name is not { Length: > 0 and <= 160 } || password is not { Length: >= 12 and <= 128 }) return null;
        var credentials = InterviewerDAL.GetPortalCredentialsByName(name, ceo);
        if (credentials.Count > 10) return null;

        (int Id, string Name, string Hash)? match = null;
        foreach (var record in credentials)
        {
            if (!PasswordHasher.Verify(password, record.Hash)) continue;
            if (match != null) return null;
            match = record;
        }
        return match;
    }

    public static bool IsCurrent(int id, string? version)
    {
        if (string.IsNullOrEmpty(version)) return false;
        var record = InterviewerDAL.GetPanelCredential(id);
        return record?.Hash is string hash && Version(hash) == version;
    }
}
