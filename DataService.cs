using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ClaimSystem
{
    public static class DataService
    {
        public static void SaveClaims(List<Claim> claims, string path)
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(claims, opts);
            File.WriteAllText(path, json);
        }

        public static List<Claim> LoadClaims(string path)
        {
            if (!File.Exists(path)) return new List<Claim>();
            string json = File.ReadAllText(path);
            var list = JsonSerializer.Deserialize<List<Claim>>(json);
            return list ?? new List<Claim>();
        }
    }
}
