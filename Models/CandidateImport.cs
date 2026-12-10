using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Models
{
    // What happened (or, in preview mode, what WILL happen) to one Excel row
    public enum ImportOutcome
    {
        NewCandidate,        // candidate + qualifications + experience + application
        ExistingCandidate,   // candidate already in DB -> only the application is added
        AlreadyApplied,      // candidate already has an application for this advertisement -> skipped
        DuplicateInFile,     // same CNIC appears earlier in the same sheet -> skipped
        Error                // row has a blocking problem -> skipped
    }

    public class ImportAdvertisementInfo
    {
        public int AdvertisementId { get; set; }
        public string PositionTitle { get; set; } = "";
        public DateTime PostedDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public string Remarks { get; set; } = "";
    }

    public class QualificationOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Level { get; set; } = "";
        public int LevelId { get; set; }
    }

    public class LookupOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class ImportedQualification
    {
        public int? QualificationId { get; set; }          // null = unclassified (title only)
        public string DegreeTitle { get; set; } = "";       // exactly what the candidate typed
        public string Institute { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public decimal Percentage { get; set; }
        public string Division { get; set; } = "";
    }

    public class ImportedExperience
    {
        public string Designation { get; set; } = "";
        public string Organization { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class ImportedCandidate
    {
        public string Cnic { get; set; } = "";
        public string Name { get; set; } = "";
        public string FatherName { get; set; } = "";
        public int GenderId { get; set; }
        public string Domicile { get; set; } = "";
        public string Religion { get; set; } = "";
        public DateTime Dob { get; set; }
        public string Email { get; set; } = "";
        public string? Disability { get; set; }
        public string Address { get; set; } = "";
        public int? LastSalary { get; set; }
        public int ExpectedSalary { get; set; }
        public List<string> Cells { get; set; } = new List<string>();
        public List<ImportedQualification> Qualifications { get; set; } = new List<ImportedQualification>();
        public List<ImportedExperience> Experiences { get; set; } = new List<ImportedExperience>();

        // application part
        public DateTime AppliedDate { get; set; }
        public string? ApplicationRemarks { get; set; }
        public ApplicationEligibility Eligibility { get; set; } = ApplicationEligibility.PendingReview;  // from the optional "Eligibility" column
        public string? CommentsFromHr { get; set; }                                                      // from the optional "Comments from HR" column
    }

    public class ImportRowResult
    {
        public int RowNumber { get; set; }
        public string Cnic { get; set; } = "";
        public string Name { get; set; } = "";
        public ImportOutcome Outcome { get; set; } = ImportOutcome.NewCandidate;
        public List<string> Errors { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
        public int QualificationsFound { get; set; }
        public int ExperiencesFound { get; set; }
        public string Eligibility { get; set; } = "";   // shown in the preview
    }

    // A degree text from the sheet that could not be matched to the qualification table
    public class UnmappedDegree
    {
        public string Text { get; set; } = "";
        public string Key { get; set; } = "";
        public int Count { get; set; }

        // filled by the AI classifier (suggestions only - the user always confirms)
        public int? SuggestedId { get; set; }
        public string? SuggestedNewName { get; set; }
        public int? SuggestedLevelId { get; set; }
        public int? SuggestedAreaId { get; set; }
        public string Reason { get; set; } = "";
    }

    public class ImportReport
    {
        public int AdvertisementId { get; set; }
        public string AdvertisementTitle { get; set; } = "";
        public bool Committed { get; set; }
        public List<string> FileErrors { get; set; } = new List<string>();
        public List<ImportRowResult> Rows { get; set; } = new List<ImportRowResult>();
        public List<UnmappedDegree> UnmappedDegrees { get; set; } = new List<UnmappedDegree>();

        public int Count(ImportOutcome outcome)
        {
            int n = 0;
            foreach (ImportRowResult row in Rows)
            {
                if (row.Outcome == outcome) n++;
            }
            return n;
        }

        public int RowsWithWarnings
        {
            get
            {
                int n = 0;
                foreach (ImportRowResult row in Rows)
                {
                    if (row.Outcome != ImportOutcome.Error && row.Warnings.Count > 0) n++;
                }
                return n;
            }
        }

        public int ImportableRows
        {
            get { return Count(ImportOutcome.NewCandidate) + Count(ImportOutcome.ExistingCandidate); }
        }
    }

    public class ImportFormViewModel
    {
        public List<ImportAdvertisementInfo> Advertisements { get; set; } = new List<ImportAdvertisementInfo>();
        public int SelectedAdvertisementId { get; set; }
        public string? Error { get; set; }
    }

    public class ImportPreviewViewModel
    {
        public string Token { get; set; } = "";
        public string FileName { get; set; } = "";
        public ImportReport Report { get; set; } = new ImportReport();
        public List<QualificationOption> QualificationOptions { get; set; } = new List<QualificationOption>();
        public List<LookupOption> Levels { get; set; } = new List<LookupOption>();
        public List<LookupOption> Areas { get; set; } = new List<LookupOption>();
        public string? AiMessage { get; set; }
    }
}
