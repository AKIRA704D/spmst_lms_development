using System;
using System.Collections.Generic;
using System.Web;

namespace spmst_lms_development.Assets.Helper
{
    public static class ProfileHelper
    {
        /// <summary>
        /// Normalises a stored image path to an app-relative URL.
        /// Returns null if the path is empty or the file doesn't exist on disk,
        /// so the caller can fall back to initials.
        ///
        /// Static-safe variant: uses HttpContext.Current.Server and
        /// VirtualPathUtility so it can be called from any context
        /// (Page, MasterPage, UserControl, plain class).
        /// </summary>
        public static string ResolveProfileImage(string profilePath)
        {
            if (string.IsNullOrWhiteSpace(profilePath)) return null;

            // Tolerate backslashes copied in from Windows tooling.
            string raw = profilePath.Trim().Replace('\\', '/');

            // Absolute URLs are left alone.
            if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return raw;
            }

            // Anything without "~/" or "/" is treated as app-root-relative.
            if (!raw.StartsWith("~/") && !raw.StartsWith("/"))
                raw = "~/" + raw;

            // Make sure the file actually exists on disk.
            try
            {
                var ctx = HttpContext.Current;
                if (ctx == null) return null;

                if (!System.IO.File.Exists(ctx.Server.MapPath(raw)))
                    return null;

                return VirtualPathUtility.ToAbsolute(raw);
            }
            catch
            {
                return null;
            }
        }

        // ---------------------------------------------------------------- initials + avatar (single implementation)

        /// <summary>Two-letter initials from structured name parts: first-name initial + last-name initial.</summary>
        public static string GetInitials(string firstName, string lastName)
        {
            string f = FirstLetters(firstName, 1), l = FirstLetters(lastName, 1);
            if (f.Length > 0 && l.Length > 0) return (f + l).ToUpperInvariant();
            string only = f.Length > 0 ? firstName : lastName;
            string two = FirstLetters(only, 2);
            return two.Length > 0 ? two.ToUpperInvariant() : "?";
        }

        /// <summary>Initials from one display name: first word + last word ("Maria Clara Reyes" -> "MR").</summary>
        public static string GetInitialsFromFullName(string fullName)
        {
            var parts = (fullName ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            int n = parts.Length;
            // Ignore trailing name suffixes (Jr., Sr., II, III, IV) so "John Santos Jr." -> JS.
            while (n > 2 && IsNameSuffix(parts[n - 1])) n--;
            if (n == 1) return GetInitials(parts[0], null);
            return GetInitials(parts[0], parts[n - 1]);
        }

        private static bool IsNameSuffix(string token)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in token ?? "") if (char.IsLetter(c)) sb.Append(char.ToLowerInvariant(c));
            string t = sb.ToString();
            return t == "jr" || t == "sr" || t == "ii" || t == "iii" || t == "iv" || t == "v";
        }

        private static string FirstLetters(string s, int count)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s ?? "")
            {
                if (char.IsLetter(c)) { sb.Append(c); if (sb.Length == count) break; }
            }
            return sb.ToString();
        }

        /// <summary>
        /// HTML for a person's avatar: the real picture when the file exists, otherwise their initials.
        /// Never emits a broken image, an empty box or a book/logo placeholder. If the browser still fails to load
        /// the file, the &lt;img&gt; swaps itself for the initials element. Output is HTML-encoded.
        /// </summary>
        public static string AvatarHtml(string profilePath, string firstName, string lastName, string cssClass)
        {
            string initials = HttpUtility.HtmlEncode(GetInitials(firstName, lastName));
            string css = HttpUtility.HtmlAttributeEncode(cssClass ?? "");
            string url = ResolveProfileImage(profilePath);
            if (url == null)
                return "<span class=\"sp-avatar-initials " + css + "\" aria-hidden=\"true\">" + initials + "</span>";
            return "<img class=\"sp-avatar-img " + css + "\" src=\"" + HttpUtility.HtmlAttributeEncode(url) +
                   "\" alt=\"\" loading=\"lazy\" data-initials=\"" + initials + "\" data-css=\"" + css + "\" " +
                   "onerror=\"this.onerror=null;var s=document.createElement('span');s.className='sp-avatar-initials '+this.getAttribute('data-css');" +
                   "s.setAttribute('aria-hidden','true');s.textContent=this.getAttribute('data-initials');this.parentNode.replaceChild(s,this);\" />";
        }

        /// <summary>
        /// Defines which fields are available for each role based on the database schema.
        /// </summary>
        public static HashSet<string> GetAllowedFields(string role)
        {
            var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Fields common to ALL roles
            string[] commonFields = {
                "first_name", "middle_name", "last_name", "extension_name",
                "gender", "mobile_number", "email", "department", "address"
            };

            foreach (var f in commonFields)
                fields.Add(f);

            role = (role ?? string.Empty).Trim().ToLower();

            if (role == "student")
            {
                fields.Add("course");
                fields.Add("year_level");
                fields.Add("section");
            }

            return fields;
        }

        /// <summary>
        /// Converts a string to Sentence case (e.g., "JOHN DOE" -> "John doe").
        /// Keeps emails and specific codes untouched if needed, but applies standard sentence casing.
        /// </summary>
        public static string ToSentenceCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input) || input == "N/A")
                return input;

            string trimmed = input.Trim().ToLower();

            // Capitalize the very first letter of the string
            return char.ToUpper(trimmed[0]) + trimmed.Substring(1);
        }
    }
}