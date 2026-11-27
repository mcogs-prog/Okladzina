using System.IO;
using System.Text;

namespace Okladzina
{
    public static class SecurityShield
    {
        private const long MaxImageBytes = 50L * 1024 * 1024;
        private const long MaxAudioBytes = 250L * 1024 * 1024;
        private const long MaxProjectBytes = 35L * 1024 * 1024;

        private static readonly string[] BlockedExts =
        {
            ".exe", ".dll", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".jse", ".wsf",
            ".msi", ".scr", ".com", ".pif", ".hta", ".reg", ".lnk"
        };

        public static int VerifiedCount { get; private set; }
        public static int BlockedCount { get; private set; }
        public static List<string> RecentLogs { get; } = new();

        private static void AddLog(string msg)
        {
            RecentLogs.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
            if (RecentLogs.Count > 40) RecentLogs.RemoveAt(0);
        }

        public static bool IsSafePath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (path.Contains("..")) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (BlockedExts.Contains(ext)) return false;
            return true;
        }

        public static bool ValidateImageFile(string path, out string reason)
        {
            reason = "";
            if (!IsSafePath(path) || !File.Exists(path))
            {
                BlockedCount++;
                reason = "Niebezpieczna ścieżka lub brak pliku.";
                AddLog($"ZABLOKOWANO (obraz): {Path.GetFileName(path)} — {reason}");
                return false;
            }

            try
            {
                var fi = new FileInfo(path);
                if (fi.Length < 12 || fi.Length > MaxImageBytes)
                {
                    BlockedCount++;
                    reason = "Nieprawidłowy rozmiar pliku graficznego.";
                    AddLog($"ZABLOKOWANO (rozmiar): {fi.Name}");
                    return false;
                }

                byte[] header = new byte[12];
                using (var fs = File.OpenRead(path))
                    _ = fs.Read(header, 0, header.Length);

                bool isJpeg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
                bool isGif = header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38;
                bool isBmp = header[0] == 0x42 && header[1] == 0x4D;
                bool isWebp = header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                              header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;

                if (!isJpeg && !isPng && !isGif && !isBmp && !isWebp)
                {
                    BlockedCount++;
                    reason = "Niezgodny nagłówek binarny (magic bytes) — plik nie jest poprawnym obrazem.";
                    AddLog($"ZABLOKOWANO (magic bytes): {fi.Name}");
                    return false;
                }

                VerifiedCount++;
                return true;
            }
            catch (Exception ex)
            {
                BlockedCount++;
                reason = ex.Message;
                AddLog($"BŁĄD WERYFIKACJI: {Path.GetFileName(path)}");
                return false;
            }
        }

        public static bool ValidateAudioFile(string path, out string reason)
        {
            reason = "";
            if (!IsSafePath(path) || !File.Exists(path))
            {
                BlockedCount++;
                reason = "Niebezpieczna ścieżka lub brak pliku audio.";
                return false;
            }

            try
            {
                var fi = new FileInfo(path);
                if (fi.Length < 12 || fi.Length > MaxAudioBytes)
                {
                    BlockedCount++;
                    reason = "Nieprawidłowy rozmiar pliku audio.";
                    return false;
                }

                byte[] h = new byte[12];
                using (var fs = File.OpenRead(path))
                    _ = fs.Read(h, 0, h.Length);

                bool isId3 = h[0] == 0x49 && h[1] == 0x44 && h[2] == 0x33; // ID3
                bool isMp3Frame = h[0] == 0xFF && (h[1] & 0xE0) == 0xE0;
                bool isFlac = h[0] == 0x66 && h[1] == 0x4C && h[2] == 0x61 && h[3] == 0x43; // fLaC
                bool isRiff = h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46; // WAV
                bool isOgg = h[0] == 0x4F && h[1] == 0x67 && h[2] == 0x67 && h[3] == 0x53; // OggS
                bool isM4a = h[4] == 0x66 && h[5] == 0x74 && h[6] == 0x79 && h[7] == 0x70; // ftyp
                bool isWma = h[0] == 0x30 && h[1] == 0x26 && h[2] == 0xB2 && h[3] == 0x75; // ASF

                if (!isId3 && !isMp3Frame && !isFlac && !isRiff && !isOgg && !isM4a && !isWma)
                {
                    BlockedCount++;
                    reason = "Niezgodny nagłówek binarny pliku audio.";
                    AddLog($"ZABLOKOWANO (audio): {fi.Name}");
                    return false;
                }

                VerifiedCount++;
                return true;
            }
            catch (Exception ex)
            {
                BlockedCount++;
                reason = ex.Message;
                return false;
            }
        }

        public static bool ValidateProjectFile(string path, out string reason)
        {
            reason = "";
            if (!IsSafePath(path) || !File.Exists(path))
            {
                BlockedCount++;
                reason = "Nieprawidłowa ścieżka projektu.";
                return false;
            }

            try
            {
                var fi = new FileInfo(path);
                if (fi.Length < 2 || fi.Length > MaxProjectBytes)
                {
                    BlockedCount++;
                    reason = "Nieprawidłowy rozmiar pliku projektu.";
                    return false;
                }

                string head = File.ReadAllText(path, Encoding.UTF8).TrimStart();
                if (!head.StartsWith("{"))
                {
                    BlockedCount++;
                    reason = "Plik projektu nie jest poprawnym obiektem JSON.";
                    AddLog($"ZABLOKOWANO (projekt): {fi.Name}");
                    return false;
                }

                VerifiedCount++;
                return true;
            }
            catch (Exception ex)
            {
                BlockedCount++;
                reason = ex.Message;
                return false;
            }
        }

        public static string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("TARCZA BEZPIECZEŃSTWA OGŚ — RAPORT OFFLINE");
            sb.AppendLine("-------------------------------------------");
            sb.AppendLine($"Status: AKTYWNA (weryfikacja magic bytes + filtr ścieżek)");
            sb.AppendLine($"Zweryfikowane pliki w sesji: {VerifiedCount}");
            sb.AppendLine($"Zablokowane podejrzane pliki: {BlockedCount}");
            sb.AppendLine();
            if (RecentLogs.Count == 0)
                sb.AppendLine("Brak incydentów bezpieczeństwa w tej sesji.");
            else
                foreach (var l in RecentLogs.TakeLast(12)) sb.AppendLine(l);
            return sb.ToString();
        }
    }
}
