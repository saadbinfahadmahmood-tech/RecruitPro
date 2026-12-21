using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using MySqlConnector;
using Recruit_Pro.Models;

namespace Recruit_Pro.Business_Logic_Layer;

public sealed class AuditTrail(ITempDataDictionaryFactory tempData, ILogger<AuditTrail> logger) : IAsyncActionFilter
{
    private const string SignInActor = "AuditTrail.SignInActor";
    private const string RecordedEvent = "AuditTrail.RecordedEvent";

    public static void MarkRecorded(HttpContext context) => context.Items[RecordedEvent] = true;

    internal static void RecruiterChange(MySqlConnection connection, MySqlTransaction tx, ClaimsPrincipal actor,
        string action, string target) => Record(connection, tx, "Recruiter", actor.FindFirst("recruiter_id")?.Value,
            actor.Identity?.Name, action, "Completed", target);

    public static void SignedIn(HttpContext context, string role, string id, string name) =>
        context.Items[SignInActor] = (role, id, name);

    private static (string Role, string? Id, string? Name) Actor(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true) return ("Anonymous", null, null);
        if (user.FindFirst("ceo_id")?.Value is string ceo) return ("CEO", ceo, user.Identity.Name);
        if (user.FindFirst("interviewer_id")?.Value is string interviewer) return ("Interviewer", interviewer, user.Identity.Name);
        return ("Recruiter", user.FindFirst("recruiter_id")?.Value, user.Identity.Name);
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var descriptor = (ControllerActionDescriptor)context.ActionDescriptor;
        string area = descriptor.ControllerName;
        string action = descriptor.ActionName;
        bool write = HttpMethods.IsPost(request.Method);
        bool sensitiveRead = HttpMethods.IsGet(request.Method) &&
            (action.StartsWith("Export", StringComparison.Ordinal) || action is "Profile" or "DownloadCallingSheet" ||
             area == "Candidate" && action == "Details" || area == "Audit");
        if ((!write && !sensitiveRead) || (area == "Screening" && action == "Filter"))
        {
            await next();
            return;
        }

        var actor = Actor(context.HttpContext.User);
        var result = await next();
        if (context.HttpContext.Items[SignInActor] is ValueTuple<string, string, string> signIn)
            actor = signIn;
        else if (write && (action == "Login" || action == "Register"))
            actor = ("Anonymous", null, null);

        int? status = (result.Result as Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult)?.StatusCode;
        string outcome = result.Exception != null || status >= 500 ? "Failed" :
            status >= 400 || write && tempData.GetTempData(context.HttpContext).Peek("Error") != null ? "Rejected" :
            "Completed";
        if (outcome == "Completed" && (context.HttpContext.Items.ContainsKey(RecordedEvent) ||
            area == "Ceo" && action == "Decision")) return;

        try
        {
            var targets = new List<string>();
            IFormCollection? form = write && request.HasFormContentType ? await request.ReadFormAsync() : null;
            foreach (string key in new[] { "id", "interviewId", "interview_id", "applicationId", "advertisementId",
                         "advertisement_id", "interviewerId", "interviewer_id", "evaluationId" })
            {
                string? value = form?[key].FirstOrDefault() ?? request.Query[key].FirstOrDefault() ??
                    request.RouteValues.GetValueOrDefault(key)?.ToString();
                if (int.TryParse(value, out int number) && number > 0)
                    targets.Add($"{key}={number}");
            }

            Record(null, null, actor.Role, actor.Id, actor.Name, Describe(area, action), outcome,
                string.Join(", ", targets));
        }
        catch (Exception error)
        {
            logger.LogError(error, "Could not persist audit event for {Controller}.{Action}", area, action);
        }
    }

    private static string Describe(string area, string action) => (area, action) switch
    {
        ("Authentications", "Login") => "Recruiter sign-in",
        ("Authentications", "Register") => "Register first recruiter",
        ("Panel", "Login") => "Interviewer sign-in",
        ("Ceo", "Login") => "CEO sign-in",
        (_, "Logout") => "Sign out",
        ("Candidate", "Delete") => "Delete candidate",
        ("Candidate", "Blacklist") => "Blacklist candidate",
        ("Candidate", "RemoveBlacklist") => "Remove candidate from blacklist",
        ("Candidate", "Apply") => "Apply candidate to advertisement",
        ("Candidate", "ImportConfirm") => "Import candidate applications",
        ("Candidate", "ImportPreview") => "Preview candidate import",
        ("Interview", "Create") => "Schedule interview",
        ("Interview", "AddCandidates") => "Add candidates to interview",
        ("Interview", "RemoveCandidate") => "Remove candidate from interview",
        ("Interviewer", "SetPanelPassword") => "Set portal password",
        ("Interviewer", "SetCeoAccess") => "Change CEO login access",
        ("Screening", "SetEligibility") => "Update eligibility remarks",
        ("Screening", "Run") => "Start Intelligent Screening",
        ("Screening", "ExportCallingSheet") => "Export interview calling sheet",
        ("LegacyImport", "Preview") => "Preview legacy import",
        ("LegacyImport", "Commit") => "Import legacy recruitment records",
        ("Attendance", "Save") => "Save interview attendance",
        ("Panel" or "Evaluation", "Save") => "Save panel evaluation",
        ("Panel", "FinalizeSheet") => "Finalize panel evaluation sheet",
        ("Evaluation", "DeleteEvaluation") => "Delete panel evaluation",
        ("Ceo", "Decision") => "Record final CEO hiring decision",
        ("Ceo", "UpdateRemarks") => "Update CEO remarks",
        ("Audit", "Index") => "View action log",
        ("Panel" or "Ceo", "Profile") or ("Candidate", "Details") => "View candidate profile",
        (_, "ExportProfile" or "ExportDetails") => "Export candidate profile",
        (_, "Export") => $"Export {Subject(area)} records",
        (_, "Create") => $"Add {Subject(area)}",
        (_, "Edit") => $"Update {Subject(area)}",
        (_, "Delete") => $"Delete {Subject(area)}",
        _ => $"{Humanize(action)} ({Subject(area)})"
    };

    private static string Subject(string area) => Humanize(area).ToLowerInvariant();

    private static string Humanize(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value, "(?<=[a-z])(?=[A-Z])", " ");

    private static string DisplayAction(string value)
    {
        var parts = value.Split('.', 2);
        return parts.Length == 2 ? Describe(parts[0], parts[1]) : value;
    }

    internal static void Record(MySqlConnection? connection, MySqlTransaction? tx, string role, string? id,
        string? name, string action, string outcome, string? target)
    {
        const string sql = """
            INSERT INTO action_audit (occurred_at_utc,actor_role,actor_id,actor_name,action_name,outcome,target)
            VALUES (UTC_TIMESTAMP(6),@role,@id,@name,@action,@outcome,@target);
            """;
        var parameters = new[] { SqlHelper.Param("@role", role), SqlHelper.Param("@id", Limit(id, 64)),
            SqlHelper.Param("@name", Limit(name, 160)), SqlHelper.Param("@action", action),
            SqlHelper.Param("@outcome", outcome), SqlHelper.Param("@target", Limit(target, 255)) };
        if (connection == null) SqlHelper.ExecuteNonQuery(sql, parameters);
        else SqlHelper.ExecuteNonQuery(connection, tx!, sql, parameters);
    }

    private static string? Limit(string? value, int length) =>
        value != null && value.Length > length ? value[..length] : value;

    public static IReadOnlyList<AuditEntry> Read(string? role, long? before) => SqlHelper.ExecuteQuery("""
        SELECT * FROM action_audit
        WHERE (@role IS NULL OR actor_role=@role) AND (@before IS NULL OR audit_id<@before)
        ORDER BY audit_id DESC LIMIT 100;
        """, [SqlHelper.Param("@role", role), SqlHelper.Param("@before", before)])
        .Rows.Cast<DataRow>().Select(row => new AuditEntry(
            row.Field<long>("audit_id"), row.Field<DateTime>("occurred_at_utc"), row.Field<string>("actor_role")!,
            row.Field<string>("actor_id") ?? "", row.Field<string>("actor_name") ?? "", DisplayAction(row.Field<string>("action_name")!),
            row.Field<string>("outcome")!, row.Field<string>("target") ?? "")).ToList();
}
