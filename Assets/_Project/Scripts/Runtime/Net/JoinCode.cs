using System.Text;

namespace LastDescent.Net
{
    /// <summary>
    /// Cleans up and validates session join codes typed by players.
    /// Codes are case-insensitive letters and digits; spaces, dashes and underscores are ignored.
    /// </summary>
    public static class JoinCode
    {
        /// <summary>Shortest accepted code (Unity Sessions codes are 6 characters).</summary>
        public const int MinLength = 6;
        /// <summary>Longest accepted code.</summary>
        public const int MaxLength = 8;

        /// <summary>Upper-cases the code and drops separators and whitespace. Null becomes empty.</summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsWhiteSpace(c) || c == '-' || c == '_') continue;
                sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>True if the normalized code has a valid length and only A-Z / 0-9.</summary>
        public static bool IsValid(string normalized)
        {
            if (string.IsNullOrEmpty(normalized) || normalized.Length < MinLength || normalized.Length > MaxLength)
                return false;
            foreach (char c in normalized)
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            return true;
        }

        /// <summary>Normalizes <paramref name="raw"/>; returns true and the clean code if it is valid.</summary>
        public static bool TryNormalize(string raw, out string code)
        {
            code = Normalize(raw);
            return IsValid(code);
        }
    }
}
