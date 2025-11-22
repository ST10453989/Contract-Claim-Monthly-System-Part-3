namespace ClaimSystem
{
    public class User
    {
        public string Username { get; set; }
        public string Password { get; set; } // For demo only — do NOT store plaintext passwords in production
        public string Role { get; set; } // Lecturer, Coordinator, Manager, HR
    }
}
