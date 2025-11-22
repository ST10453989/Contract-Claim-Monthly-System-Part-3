using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaimSystem
{
    public static class ValidationService
    {
        private const double MaxHoursPerMonth = 176; // example max

        public static bool ValidateMaxHours(double hours, out string reason)
        {
            reason = "";
            if (hours > MaxHoursPerMonth)
            {
                reason = $"Claim hours exceed maximum allowed per month ({MaxHoursPerMonth}).";
                return false;
            }
            return true;
        }

        public static bool IsDuplicateClaim(List<Claim> allClaims, string lecturerName, DateTime date, double hours, double rate)
        {
            // Consider duplicate if same lecturer and submission in same month/year with similar hours+rate
            return allClaims.Any(c =>
                c.LecturerName.Equals(lecturerName, StringComparison.OrdinalIgnoreCase) &&
                c.DateSubmitted.Month == date.Month &&
                c.DateSubmitted.Year == date.Year &&
                Math.Abs(c.HoursWorked - hours) < 0.001 &&
                Math.Abs(c.HourlyRate - rate) < 0.001);
        }

        public static List<string> GetFlagReasons(Claim claim)
        {
            var reasons = new List<string>();

            // Example checks:
            if (claim.HoursWorked > 160) // high hours
                reasons.Add("High hours claimed");

            if (claim.HourlyRate < 50 || claim.HourlyRate > 2000) // arbitrary range
                reasons.Add("Hourly rate outside expected range");

            // TODO: add lecturer contract rate lookup if lecturer data exists

            return reasons;
        }
    }
}
