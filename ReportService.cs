using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClaimSystem
{
    public static class ReportService
    {
        public static void ExportApprovedClaimsToCsv(List<Claim> approvedClaims, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ClaimId,LecturerName,DateSubmitted,HoursWorked,HourlyRate,TotalAmount,Notes");

            foreach (var c in approvedClaims.OrderBy(c => c.DateSubmitted))
            {
                var line = $"{c.ClaimId},{Escape(c.LecturerName)},{c.DateSubmitted:yyyy-MM-dd},{c.HoursWorked},{c.HourlyRate},{c.TotalAmount},{Escape(c.Notes)}";
                sb.AppendLine(line);
            }

            File.WriteAllText(filePath, sb.ToString());
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return $"\"{s.Replace("\"", "\"\"")}\"";
        }
    }
}
