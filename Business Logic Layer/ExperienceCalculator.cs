using Recruit_Pro.Models;

namespace Recruit_Pro.Business_Logic_Layer
{
    // Adds up a candidate's experience. Overlapping jobs are counted only once.
    public class ExperienceCalculator
    {
        // Years / months / days between two dates (start inclusive of its day, end exclusive)
        public static void Difference(DateTime start, DateTime end, out int years, out int months, out int days)
        {
            if (end < start)
            {
                years = 0; months = 0; days = 0;
                return;
            }
            years = end.Year - start.Year;
            months = end.Month - start.Month;
            days = end.Day - start.Day;
            if (days < 0)
            {
                DateTime previousMonth = end.AddMonths(-1);
                days += DateTime.DaysInMonth(previousMonth.Year, previousMonth.Month);
                months--;
            }
            if (months < 0)
            {
                months += 12;
                years--;
            }
        }

        public static ExperiencePeriod MakePeriod(string designation, string organization, DateTime start, DateTime? end, DateTime asOf)
        {
            ExperiencePeriod period = new ExperiencePeriod();
            period.designation = designation;
            period.organization = organization;
            period.start_date = start;
            period.is_current = !end.HasValue;
            period.end_date = end.HasValue ? end.Value : asOf;
            int y, m, d;
            Difference(period.start_date, period.end_date, out y, out m, out d);
            period.years = y;
            period.months = m;
            period.days = d;
            return period;
        }

        private static bool Matches(Candidate_Experience e, string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                return true;
            }
            string k = keyword.Trim().ToLowerInvariant();
            return e.designation.ToLowerInvariant().Contains(k) || e.organization.ToLowerInvariant().Contains(k);
        }

        // keyword: only jobs whose designation / organization contains it are counted (empty = all jobs)
        public static ExperienceResult Calculate(List<Candidate_Experience> experiences, string keyword, DateTime asOf)
        {
            ExperienceResult result = new ExperienceResult();
            result.keyword = keyword ?? "";
            result.as_of = asOf;

            List<DateTime[]> ranges = new List<DateTime[]>();
            foreach (Candidate_Experience e in experiences)
            {
                if (!Matches(e, keyword ?? ""))
                {
                    continue;
                }
                DateTime? cappedEnd = e.end_date.HasValue && e.end_date.Value > asOf ? asOf : e.end_date;
                ExperiencePeriod period = MakePeriod(e.designation, e.organization, e.start_date, cappedEnd, asOf);
                if (period.end_date < period.start_date)
                {
                    continue;
                }
                result.periods.Add(period);
                ranges.Add(new DateTime[] { period.start_date, period.end_date });
            }

            // merge overlapping ranges (sorted by start date, simple insertion sort)
            for (int i = 1; i < ranges.Count; i++)
            {
                DateTime[] current = ranges[i];
                int j = i - 1;
                while (j >= 0 && ranges[j][0] > current[0])
                {
                    ranges[j + 1] = ranges[j];
                    j--;
                }
                ranges[j + 1] = current;
            }
            List<DateTime[]> merged = new List<DateTime[]>();
            foreach (DateTime[] range in ranges)
            {
                if (merged.Count > 0 && range[0] <= merged[merged.Count - 1][1])
                {
                    if (range[1] > merged[merged.Count - 1][1])
                    {
                        merged[merged.Count - 1][1] = range[1];
                    }
                }
                else
                {
                    merged.Add(new DateTime[] { range[0], range[1] });
                }
            }

            int totalY = 0, totalM = 0, totalD = 0;
            foreach (DateTime[] range in merged)
            {
                int y, m, d;
                Difference(range[0], range[1], out y, out m, out d);
                totalY += y; totalM += m; totalD += d;
            }
            totalM += totalD / 30;
            totalD = totalD % 30;
            totalY += totalM / 12;
            totalM = totalM % 12;
            result.total_years = totalY;
            result.total_months = totalM;
            result.total_days = totalD;
            return result;
        }

        public static double ToYears(ExperienceResult result)
        {
            return result.total_years + (result.total_months / 12.0) + (result.total_days / 365.0);
        }
    }
}
