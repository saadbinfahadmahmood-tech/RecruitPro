using System.Globalization;
using ClosedXML.Excel;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Business_Logic_Layer;

public static class RecruitmentReports
{
    public static string Eligibility(ApplicationEligibility? value) => value switch
    {
        ApplicationEligibility.Eligible => "Eligible",
        ApplicationEligibility.InEligible => "Ineligible",
        _ => "Pending review"
    };

    public static byte[] CallingSheet(Advertisement ad, Interview? interview, IEnumerable<Application> applications)
    {
        var contacts = CandidateDAL.GetCallingSheetContacts(ad.advertisement_id);
        var rows = applications.Select((item, index) =>
        {
            var contact = contacts.GetValueOrDefault(item.cnic);
            return new[] { Number(index + 1), item.candidate_name, item.cnic,
                contact.Domicile, contact.Email, contact.Cell };
        }).ToList();

        using var workbook = new XLWorkbook();
        const int headerRow = 4;
        var sheet = ExcelExporter.AddSheet(workbook, "Calling sheet",
            ["Sr.", "Name", "CNIC", "Domicile", "Email", "Cell", "Interview\nDate", "Interview\nTime", "Remarks"],
            rows, headerRow);
        sheet.Row(headerRow).Height = 32;
        sheet.Column(7).Width = 14;
        sheet.Column(8).Width = 12;
        sheet.Column(9).Width = 28;

        var scheduled = interview?.interview_date;
        for (int index = 0; index < rows.Count; index++)
        {
            int rowNumber = headerRow + 1 + index;
            sheet.Cell(rowNumber, 1).Value = index + 1;
            if (scheduled is DateTime appointment && appointment != DateTime.MinValue)
            {
                var dateCell = sheet.Cell(rowNumber, 7);
                dateCell.Value = appointment.Date;
                dateCell.Style.DateFormat.Format = "yyyy-mm-dd";
                var timeCell = sheet.Cell(rowNumber, 8);
                timeCell.Value = appointment.TimeOfDay;
                timeCell.Style.DateFormat.Format = "hh:mm";
            }
        }

        sheet.Range("A1:I1").Merge().Value = "Interview calling sheet";
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(18);
        sheet.Range("A2:I2").Merge().Value = $"{ad.Position.title} · Advertisement #{ad.advertisement_id} · {ad.ipl}";
        sheet.Range("A3:I3").Merge().Value = interview == null ? "Advertisement shortlist" : $"Interview #{interview.interview_id}";
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, headerRow);
        return ExcelExporter.Save(workbook);
    }

    public static byte[] Evaluations(Interview interview, string? cnic = null, int? interviewerId = null)
    {
        var candidates = interview.CandidatesInterviews.Where(candidate => cnic == null || candidate.cnic == cnic).ToList();
        var evaluations = InterviewDAL.GetEvaluations("ie.interview_id = @id", [SqlHelper.Param("@id", interview.interview_id)])
            .Where(item => (cnic == null || item.cnic == cnic) && (interviewerId == null || item.interviewer_id == interviewerId))
            .ToLookup(item => item.cnic);

        using var workbook = new XLWorkbook();
        ExcelExporter.AddSheet(workbook, "Candidates",
            interviewerId == null
                ? ["Candidate", "CNIC", "Application ID", "HR eligibility", "Attendance", "Panel average / 50", "Evaluations", "Hiring decision"]
                : ["Candidate", "CNIC", "Attendance", "Your score / 50", "Your recommendation"],
            candidates.OrderByDescending(item => interviewerId == null ? item.total_marks : evaluations[item.cnic].FirstOrDefault()?.score.Total ?? 0)
                .Select(item => interviewerId == null
                    ? new[] { item.candidate_name, item.cnic, Number(item.application_id), Eligibility(item.eligibility),
                        item.attendance_status.ToString(), item.evaluations_count > 0 ? Number(item.total_marks) : "",
                        Number(item.evaluations_count), item.status }
                    : new[] { item.candidate_name, item.cnic, item.attendance_status.ToString(),
                        Number(evaluations[item.cnic].FirstOrDefault()?.score.Total),
                        evaluations[item.cnic].FirstOrDefault()?.remarks.ToString() }));
        AddEvaluationSheet(workbook, evaluations.SelectMany(group => group), candidates.ToDictionary(item => item.cnic, item => item.candidate_name));
        if (interviewerId == null)
        {
            var decisions = CeoDAL.Decisions(interview.interview_id);
            ExcelExporter.AddSheet(workbook, "CEO decisions",
                ["Candidate", "Application ID", "Decision", "Recorded by", "Decision time (UTC)", "Notes"],
                candidates.Where(item => decisions.ContainsKey(item.application_id)).Select(item =>
                {
                    var decision = decisions[item.application_id];
                    return new[] { item.candidate_name, Number(item.application_id), decision.Decision, decision.Actor,
                        Date(decision.DecidedAtUtc, true), decision.Comments };
                }));
        }
        return ExcelExporter.Save(workbook);
    }

    public static byte[] CandidateProfile(Candidate candidate)
    {
        using var workbook = new XLWorkbook();
        ExcelExporter.AddSheet(workbook, "Profile", ["Field", "Value"],
        [
            ["Name", candidate.name], ["Father's name", candidate.father_name], ["CNIC", candidate.cnic],
            ["Gender", candidate.gender.ToString()], ["Domicile", candidate.domicile], ["Religion", candidate.religion],
            ["Date of birth", Date(candidate.dob)], ["Email", candidate.email], ["Phone numbers", string.Join(", ", candidate.CandidateCell)],
            ["Disability", candidate.disability], ["Address", candidate.address], ["Last salary", Number(candidate.last_salary)],
            ["Expected salary", Number(candidate.expected_salary)], ["Status", candidate.status.ToString()], ["Comments", candidate.comments]
        ]);
        AddProfileSheets(workbook, candidate);
        ExcelExporter.AddSheet(workbook, "Applications",
            ["Application ID", "Advertisement ID", "Position", "Applied", "HR eligibility", "Remarks", "HR comment"],
            candidate.CandiateApplications.Select(item => new[] { Number(item.application_id),
                Number(item.Advertisement?.advertisement_id), item.Advertisement?.Position?.title, Date(item.applied_date),
                Eligibility(item.eligibility), item.remarks, item.comments_from_hr }));
        ExcelExporter.AddSheet(workbook, "Interviews", ["Interview ID", "Date", "Attendance", "Hiring decision", "Hiring date"],
            candidate.CandidateInterviews.Select(item => new[] { Number(item.interview_id), Date(item.interview?.interview_date, true),
                item.attendance_status.ToString(), item.status, Date(item.hiring_date) }));
        AddEvaluationSheet(workbook, candidate.CandidateInterviewsEvalutions, new Dictionary<string, string> { [candidate.cnic] = candidate.name });
        return ExcelExporter.Save(workbook);
    }

    private static void AddProfileSheets(XLWorkbook workbook, Candidate candidate)
    {
        ExcelExporter.AddSheet(workbook, "Qualifications", ["Degree", "Qualification", "Institute", "Start", "End", "Percentage", "Division"],
            candidate.CandidateQualifications.Select(item => new[] { item.degree_title, item.candidate_qualification?.qualification,
                item.institute, Date(item.start_date), Date(item.end_date), Number(item.percentage), item.division }));
        ExcelExporter.AddSheet(workbook, "Experience", ["Designation", "Organization", "Start", "End"],
            candidate.CandidateExperiences.Select(item => new[] { item.designation, item.organization, Date(item.start_date), Date(item.end_date) }));
    }

    private static void AddEvaluationSheet(XLWorkbook workbook, IEnumerable<Interview_Evaluation> evaluations,
        Dictionary<string, string> names)
    {
        ExcelExporter.AddSheet(workbook, "Panel evaluations",
            ["Interview ID", "Candidate", "CNIC", "Interviewer ID", "Interviewer", "Qualification / 10", "Experience / 10",
             "Administrative / 15", "Knowledge / 5", "Appearance / 5", "Communication / 5", "Total / 50", "Recommendation", "Status", "Comments"],
            evaluations.Select(item => new[] { Number(item.interview_id), names.GetValueOrDefault(item.cnic), item.cnic,
                Number(item.interviewer_id), item.interviewer_name, Number(item.score.qualification_marks), Number(item.score.experience_marks),
                Number(item.score.administrative_marks), Number(item.score.general_knowledge_marks), Number(item.score.physical_appearance_marks),
                Number(item.score.communication_marks), Number(item.score.Total), item.remarks.ToString(), item.status, item.comments }));
    }

    private static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
    private static string Date(DateTime? value, bool time = false) =>
        value > DateTime.MinValue ? value.Value.ToString(time ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
}
