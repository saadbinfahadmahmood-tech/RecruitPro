using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Rule based screening of the applications of one advertisement against the criteria of its position:
    // age (on the closing date), gender, domicile, required degrees and required experience.
    public class ScreeningEngine
    {
        public static int CalculateAge(DateTime dob, DateTime onDate)
        {
            int age = onDate.Year - dob.Year;
            if (dob.Date > onDate.Date.AddYears(-age))
            {
                age--;
            }
            return age;
        }

        private static bool DomicileMatches(string? required, string candidateDomicile)
        {
            if (string.IsNullOrWhiteSpace(required))
            {
                return true;
            }
            string c = (candidateDomicile ?? "").Trim().ToLowerInvariant();
            string[] options = required.Split(new char[] { '/', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string option in options)
            {
                string o = option.Trim().ToLowerInvariant();
                if (o.Length > 0 && (c.Contains(o) || o.Contains(c)) && c.Length > 0)
                {
                    return true;
                }
            }
            return false;
        }

        public static ScreeningRow Evaluate(Application application, Advertisement advertisement)
        {
            Position position = advertisement.Position;
            ScreeningRow row = new ScreeningRow();
            row.application = application;
            List<string> reasons = new List<string>();

            Candidate candidate = CandidateDAL.GetCandidateProfileByCNIC(application.cnic);
            if (candidate == null)
            {
                row.reasons = "Candidate record not found.";
                return row;
            }

            // age on the closing date of the advertisement
            row.age = CalculateAge(candidate.dob, advertisement.expiry_date);
            row.age_ok = true;
            if (position.minimum_age.HasValue && row.age < position.minimum_age.Value)
            {
                row.age_ok = false;
                reasons.Add("Age " + row.age + " is below the minimum " + position.minimum_age.Value);
            }
            if (position.maximum_age.HasValue && row.age > position.maximum_age.Value)
            {
                row.age_ok = false;
                reasons.Add("Age " + row.age + " is above the maximum " + position.maximum_age.Value);
            }

            // gender
            row.gender_ok = true;
            if (position.gender.HasValue && position.gender.Value != GenderType.Both && position.gender.Value != candidate.gender)
            {
                row.gender_ok = false;
                reasons.Add("Position is for " + position.gender.Value + " candidates only");
            }

            // domicile
            row.domicile_ok = DomicileMatches(position.domicile, candidate.domicile);
            if (!row.domicile_ok)
            {
                reasons.Add("Domicile \"" + candidate.domicile + "\" does not match \"" + position.domicile + "\"");
            }

            // qualification: at least one of the degrees required by the position
            row.qualification_ok = true;
            if (position.Qualifications.Count > 0)
            {
                row.qualification_ok = false;
                foreach (Candidate_Qualification cq in candidate.CandidateQualifications)
                {
                    if (cq.candidate_qualification == null) continue;
                    foreach (Qualification required in position.Qualifications)
                    {
                        if (required.qualification_id == cq.candidate_qualification.qualification_id)
                        {
                            row.qualification_ok = true;
                        }
                    }
                }
                if (!row.qualification_ok)
                {
                    reasons.Add("None of the required degrees found");
                }
            }

            // experience: it is enough to satisfy ONE of the experience requirements of the position
            row.experience_ok = true;
            if (position.Experiences.Count > 0)
            {
                row.experience_ok = false;
                bool areaOnlyMismatch = false;
                DateTime asOf = advertisement.expiry_date;
                double bestMissing = 0;
                foreach (Experience required in position.Experiences)
                {
                    ExperienceResult inArea = ExperienceCalculator.Calculate(candidate.CandidateExperiences, required.experience_area, asOf);
                    double years = ExperienceCalculator.ToYears(inArea);
                    if (years + 0.0001 >= required.experience_years)
                    {
                        row.experience_ok = true;
                        row.experience_years = years;
                        break;
                    }
                    ExperienceResult anyArea = ExperienceCalculator.Calculate(candidate.CandidateExperiences, "", asOf);
                    double anyYears = ExperienceCalculator.ToYears(anyArea);
                    if (anyYears + 0.0001 >= required.experience_years)
                    {
                        areaOnlyMismatch = true; // enough years, but the "area" text was not found in his jobs
                    }
                    if (years > row.experience_years) row.experience_years = years;
                    bestMissing = required.experience_years;
                }
                if (!row.experience_ok)
                {
                    if (areaOnlyMismatch)
                    {
                        row.needs_review = true;
                        reasons.Add("Enough total experience, but the required area was not found in the job titles - please review");
                    }
                    else
                    {
                        reasons.Add("Experience " + Math.Round(row.experience_years, 1) + " yrs, required " + bestMissing + " yrs");
                    }
                }
            }

            bool hardPass = row.age_ok && row.gender_ok && row.domicile_ok && row.qualification_ok;
            row.is_eligible = hardPass && row.experience_ok;
            if (!hardPass)
            {
                row.needs_review = false;
            }
            row.reasons = row.is_eligible ? "Meets all criteria" : string.Join("; ", reasons);
            return row;
        }

        public static ApplicationEligibility ToEligibility(ScreeningRow row)
        {
            if (row.is_eligible) return ApplicationEligibility.Eligible;
            if (row.needs_review) return ApplicationEligibility.PendingReview;
            return ApplicationEligibility.InEligible;
        }

        public static List<ScreeningRow> EvaluateAdvertisement(Advertisement advertisement)
        {
            List<ScreeningRow> rows = new List<ScreeningRow>();
            List<Application> applications = ApplicationDAL.GetApplicationsByAdvertisementID(advertisement.advertisement_id);
            foreach (Application application in applications)
            {
                rows.Add(Evaluate(application, advertisement));
            }
            return rows;
        }
    }
}
