using ClosedXML.Excel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Recruit_Pro.Business_Logic_Layer;
using Recruit_Pro.Models;

namespace Recruit_Pro.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LegacyImportController(IDataProtectionProvider protections, ILogger<LegacyImportController> logger) : Controller
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(30);
    private static readonly string Staging = Path.Combine(Path.GetTempPath(), "RecruitProLegacyImports");
    private const string WorkbookError = "Choose a valid .xlsx workbook made from the legacy import templates.";

    [HttpGet]
    public IActionResult Index() => View(new LegacyImportResult());

    [HttpGet]
    public IActionResult Template(string? sheet)
    {
        if (sheet != null && !LegacyWorkbook.Sheets.Any(definition => definition.Name == sheet)) return NotFound();
        var suffix = sheet == null ? "all-sheets" : sheet.ToLowerInvariant().Replace(' ', '-');
        return File(LegacyWorkbook.Template(sheet), ExcelExporter.ContentType, $"Recruit-Pro-import-{suffix}.xlsx");
    }

    [HttpPost, RequestSizeLimit(LegacyWorkbook.MaxUploadBytes + 1024 * 1024)]
    public async Task<IActionResult> Preview(IFormFile? workbookFile, CancellationToken cancellationToken)
    {
        if (workbookFile == null || workbookFile.Length == 0 || workbookFile.Length > LegacyWorkbook.MaxUploadBytes ||
            !Path.GetExtension(workbookFile.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return ShowError("Choose an .xlsx workbook up to 10 MB.");

        Directory.CreateDirectory(Staging);
        CleanOldUploads();
        var id = Guid.NewGuid();
        string path = UploadPath(id);
        var recruiterId = User.FindFirst("recruiter_id")!.Value;
        bool staged = false;
        try
        {
            await using (var upload = System.IO.File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await workbookFile.CopyToAsync(upload, cancellationToken);
            using var stream = System.IO.File.OpenRead(path);
            using var workbook = LegacyWorkbook.Open(stream);
            var result = new LegacyImporter().Run(workbook, recruiterId, commit: false);
            if (!result.HasErrors && result.NewRows > 0)
            {
                result.Token = OwnerProtector(recruiterId).Protect(id.ToString("N"), UploadLifetime);
                staged = true;
            }
            return View("Index", result);
        }
        catch (Exception error) when (IsWorkbookError(error))
        {
            return ShowError(WorkbookError);
        }
        catch (MySqlException error)
        {
            logger.LogWarning("Legacy import validation failed with database error {Number}", error.Number);
            return ShowError("The database could not validate the workbook. No rows were saved.");
        }
        finally
        {
            if (!staged) System.IO.File.Delete(path);
        }
    }

    [HttpPost]
    public IActionResult Commit(string? token)
    {
        var recruiterId = User.FindFirst("recruiter_id")!.Value;
        Guid id;
        try
        {
            if (string.IsNullOrEmpty(token) || !Guid.TryParseExact(OwnerProtector(recruiterId).Unprotect(token), "N", out id))
                return ShowError("This preview has expired. Upload the workbook again.");
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return ShowError("This preview has expired. Upload the workbook again.");
        }

        string staged = UploadPath(id);
        string claimed = staged + ".processing";
        try
        {
            System.IO.File.Move(staged, claimed);
        }
        catch (IOException)
        {
            return ShowError("This preview is expired or has already been used. Upload the workbook again.");
        }

        try
        {
            using var stream = System.IO.File.OpenRead(claimed);
            using var workbook = LegacyWorkbook.Open(stream);
            return View("Index", new LegacyImporter().Run(workbook, recruiterId, commit: true));
        }
        catch (Exception error) when (IsWorkbookError(error))
        {
            return ShowError(WorkbookError);
        }
        catch (MySqlException error)
        {
            logger.LogWarning("Legacy import failed with database error {Number}", error.Number);
            return ShowError("The database could not finish the import. Upload the workbook again to check the current records.");
        }
        finally
        {
            System.IO.File.Delete(claimed);
        }
    }

    private IActionResult ShowError(string error)
    {
        var model = new LegacyImportResult();
        model.Lines.Add(new("Workbook", 0, "Error", error));
        return View("Index", model);
    }

    private ITimeLimitedDataProtector OwnerProtector(string recruiterId) =>
        protections.CreateProtector("RecruitPro.LegacyImport.v1", recruiterId).ToTimeLimitedDataProtector();

    private static string UploadPath(Guid id) => Path.Combine(Staging, $"{id:N}.xlsx");

    private static bool IsWorkbookError(Exception error) =>
        error is InvalidDataException or ArgumentException or FormatException or
            DocumentFormat.OpenXml.Packaging.OpenXmlPackageException or System.Xml.XmlException;

    private static void CleanOldUploads()
    {
        foreach (var path in Directory.EnumerateFiles(Staging, "*.xlsx*"))
        {
            if (System.IO.File.GetLastWriteTimeUtc(path) >= DateTime.UtcNow.AddHours(-2)) continue;
            try { System.IO.File.Delete(path); }
            catch (IOException) { }
        }
    }
}
