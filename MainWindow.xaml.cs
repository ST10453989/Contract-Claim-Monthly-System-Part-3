using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ClaimSystem
{
    public partial class MainWindow : Window
    {
        private User CurrentUser;
        private string UploadedFilePath = "";
        private List<Claim> AllClaims = new List<Claim>();
        private readonly string DatabaseFile = "claims.json";

        public MainWindow()
        {
            InitializeComponent();
            LoadClaimsFromFile();
        }

        #region Login / Logout
        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = UsernameBox.Text.Trim();
            string password = PasswordBox.Password.Trim();
            string role = (RoleComboBox.SelectedItem as ComboBoxItem)?.Content.ToString();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Enter username and password.");
                return;
            }

            CurrentUser = new User { Username = username, Password = password, Role = role };
            LoggedInUserText.Text = $"{CurrentUser.Username} ({CurrentUser.Role})";

            SwitchToDashboard(role);
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            LecturerPanel.Visibility = Visibility.Collapsed;
            ApprovalPanel.Visibility = Visibility.Collapsed;
            HRPanel.Visibility = Visibility.Collapsed;
            SignInPanel.Visibility = Visibility.Visible;

            UsernameBox.Text = "";
            PasswordBox.Password = "";
            RoleComboBox.SelectedIndex = 0;
            CurrentUser = null;
            UploadedFilePath = "";
            UploadedFileName.Text = "";
            LoggedInUserText.Text = "";
        }

        private void SwitchToDashboard(string role)
        {
            SignInPanel.Visibility = Visibility.Collapsed;
            LecturerPanel.Visibility = Visibility.Collapsed;
            ApprovalPanel.Visibility = Visibility.Collapsed;
            HRPanel.Visibility = Visibility.Collapsed;

            if (role == "Lecturer")
            {
                LecturerPanel.Visibility = Visibility.Visible;
                RefreshLecturerClaims();
            }
            else if (role == "HR")
            {
                HRPanel.Visibility = Visibility.Visible;
                RefreshAllClaims();
            }
            else // Coordinator or Manager
            {
                ApprovalTitle.Text = $"{role} Dashboard";
                ApprovalPanel.Visibility = Visibility.Visible;
                RefreshAllClaims();
            }
        }
        #endregion

        #region Upload
        private void UploadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog
                {
                    Filter = "Documents (*.pdf;*.docx;*.xlsx)|*.pdf;*.docx;*.xlsx"
                };

                if (dlg.ShowDialog() == true)
                {
                    FileInfo file = new FileInfo(dlg.FileName);
                    if (file.Length > 5 * 1024 * 1024)
                    {
                        MessageBox.Show("File must be under 5MB.");
                        return;
                    }
                    UploadedFilePath = dlg.FileName;
                    UploadedFileName.Text = Path.GetFileName(UploadedFilePath);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error uploading file: {ex.Message}");
            }
        }
        #endregion

        #region Auto-calculation (Lecturer)
        private void HoursOrRate_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Auto-calc total in real time
            if (double.TryParse(HoursWorkedBox.Text, out double hours) &&
                double.TryParse(HourlyRateBox.Text, out double rate))
            {
                double total = Math.Round(hours * rate, 2);
                TotalAmountBox.Text = total.ToString("C2");
            }
            else
            {
                TotalAmountBox.Text = "";
            }
        }
        #endregion

        #region Submit Claim
        private void SubmitClaim_Click(object sender, RoutedEventArgs e)
        {
            // Server-side validations
            if (!double.TryParse(HoursWorkedBox.Text, out double hours) ||
                !double.TryParse(HourlyRateBox.Text, out double rate))
            {
                MessageBox.Show("Enter valid numbers for hours and rate.");
                return;
            }

            if (hours <= 0 || rate <= 0)
            {
                MessageBox.Show("Hours worked and hourly rate must be greater than zero.");
                return;
            }

            // Max hours validation
            if (!ValidationService.ValidateMaxHours(hours, out string maxReason))
            {
                MessageBox.Show(maxReason);
                return;
            }

            // Upload required
            if (string.IsNullOrEmpty(UploadedFilePath))
            {
                MessageBox.Show("Please upload a document.");
                return;
            }

            // Duplicate check (same lecturer, same month+year)
            if (ValidationService.IsDuplicateClaim(AllClaims, CurrentUser.Username, DateTime.Now, hours, rate))
            {
                MessageBox.Show("Possible duplicate claim detected for this period. Please check your previous submissions.");
                return;
            }

            var claim = new Claim
            {
                LecturerName = CurrentUser.Username,
                HoursWorked = hours,
                HourlyRate = rate,
                Notes = NotesBox.Text,
                DocumentFile = UploadedFilePath,
                Status = "Submitted",
                DateSubmitted = DateTime.Now
            };

            // Auto-flag checks (e.g., rate out of expected range or hours high)
            var flagReasons = ValidationService.GetFlagReasons(claim);
            if (flagReasons.Any())
            {
                claim.IsFlagged = true;
                claim.FlagReason = string.Join("; ", flagReasons);
            }

            AllClaims.Add(claim);
            SaveClaimsToFile();
            RefreshLecturerClaims();
            RefreshAllClaims();

            MessageBox.Show("Claim submitted successfully!");

            HoursWorkedBox.Clear();
            HourlyRateBox.Clear();
            NotesBox.Clear();
            UploadedFileName.Text = "";
            UploadedFilePath = "";
        }
        #endregion

        #region Approve / Reject / Delete / Under Review
        private void MarkUnderReview_Click(object sender, RoutedEventArgs e)
        {
            UpdateClaimStatus("Under Review");
        }

        private void Approve_Click(object sender, RoutedEventArgs e)
        {
            // Only managers can approve
            if (!CanChangeStatus(CurrentUser, "Approved"))
            {
                MessageBox.Show("Only Managers can Approve claims.");
                return;
            }
            UpdateClaimStatus("Approved");
        }

        private void Reject_Click(object sender, RoutedEventArgs e)
        {
            // Managers and Coordinators can Reject (example rule)
            if (!CanChangeStatus(CurrentUser, "Rejected"))
            {
                MessageBox.Show("You do not have permission to reject claims.");
                return;
            }
            UpdateClaimStatus("Rejected");
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PendingClaimsListBox.SelectedIndex == -1)
                {
                    MessageBox.Show("Select a claim to delete.");
                    return;
                }

                var claim = IndexToClaim(PendingClaimsListBox.SelectedIndex);
                if (claim == null)
                {
                    MessageBox.Show("Selected claim not found.");
                    return;
                }

                // Deleting allowed only for HR or the original submitter (example rule)
                if (!(CurrentUser.Role == "HR" || claim.LecturerName == CurrentUser.Username))
                {
                    MessageBox.Show("Only HR or the claim owner may delete this claim.");
                    return;
                }

                if (MessageBox.Show($"Delete claim from {claim.LecturerName} ({claim.Status})?",
                    "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    AllClaims.Remove(claim);
                    SaveClaimsToFile();
                    RefreshAllClaims();
                    RefreshLecturerClaims();
                    MessageBox.Show("Claim deleted successfully!");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error deleting claim: {ex.Message}");
            }
        }

        private void UpdateClaimStatus(string newStatus)
        {
            if (PendingClaimsListBox.SelectedIndex == -1)
            {
                MessageBox.Show("Select a claim first.");
                return;
            }

            var claim = IndexToClaim(PendingClaimsListBox.SelectedIndex);
            if (claim == null) { MessageBox.Show("Claim not found."); return; }

            // Example status progression rules
            if (!CanChangeStatus(CurrentUser, newStatus))
            {
                MessageBox.Show("You do not have permission to change to this status.");
                return;
            }

            claim.Status = newStatus;
            if (newStatus == "Approved")
            {
                claim.DateApproved = DateTime.Now;
            }

            SaveClaimsToFile();
            RefreshAllClaims();
            RefreshLecturerClaims();

            MessageBox.Show($"Claim marked '{newStatus}'.");
        }

        private bool CanChangeStatus(User user, string targetStatus)
        {
            if (user == null) return false;
            // Simple role-policy mapping
            switch (targetStatus)
            {
                case "Under Review":
                case "Sent Back":
                    return user.Role == "Coordinator" || user.Role == "Manager";
                case "Approved":
                    return user.Role == "Manager";
                case "Rejected":
                    return user.Role == "Manager" || user.Role == "Coordinator";
                case "Processed":
                    return user.Role == "HR";
                default:
                    return false;
            }
        }
        #endregion

        #region Refresh Methods & Helpers
        private void RefreshLecturerClaims()
        {
            ClaimsListBox.Items.Clear();
            if (CurrentUser == null) return;

            foreach (var c in AllClaims.Where(c => c.LecturerName == CurrentUser.Username).OrderByDescending(c => c.DateSubmitted))
            {
                string flag = c.IsFlagged ? "[FLAG] " : "";
                ClaimsListBox.Items.Add($"{flag}{c.DateSubmitted:dd MMM yyyy} | {c.HoursWorked}h @ {c.HourlyRate:C} = {c.TotalAmount:C} | Status: {c.Status}");
            }
        }

        private void RefreshAllClaims()
        {
            PendingClaimsListBox.Items.Clear();
            // Maintain same order as AllClaims so SelectedIndex maps to AllClaims index via helper
            for (int i = 0; i < AllClaims.Count; i++)
            {
                var c = AllClaims[i];
                string flag = c.IsFlagged ? "[FLAG] " : "";
                string display = $"{flag}{i + 1}. {c.LecturerName} - {c.TotalAmount:C} - {c.Status}";
                if (c.IsFlagged) display += $" (Reason: {c.FlagReason})";
                PendingClaimsListBox.Items.Add(display);
            }
        }

        // Convert selected index in PendingClaimsListBox to index in AllClaims (we kept them aligned)
        private Claim IndexToClaim(int selectedIndex)
        {
            if (selectedIndex < 0 || selectedIndex >= AllClaims.Count) return null;
            return AllClaims[selectedIndex];
        }
        #endregion

        #region Save / Load
        private void SaveClaimsToFile()
        {
            try
            {
                DataService.SaveClaims(AllClaims, DatabaseFile);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving data: {ex.Message}");
            }
        }

        private void LoadClaimsFromFile()
        {
            try
            {
                AllClaims = DataService.LoadClaims(DatabaseFile) ?? new List<Claim>();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading data: {ex.Message}");
            }
        }
        #endregion

        #region HR - CSV export
        private void GenerateCSV_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // For demo we export all approved claims (could add date-range UI)
                var approved = AllClaims.Where(c => c.Status == "Approved").ToList();
                if (!approved.Any())
                {
                    MessageBox.Show("No approved claims to export.");
                    return;
                }

                var dlg = new SaveFileDialog { Filter = "CSV files (*.csv)|*.csv", FileName = "ApprovedClaims.csv" };
                if (dlg.ShowDialog() != true) return;

                ReportService.ExportApprovedClaimsToCsv(approved, dlg.FileName);
                MessageBox.Show("CSV generated successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error generating CSV: {ex.Message}");
            }
        }
        #endregion
    }
}
