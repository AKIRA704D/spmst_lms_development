using System;
using System.IO;
using System.Web;

namespace spmst_lms_development.Assets.Helper
{
    /// <summary>
    /// The ONLY place that resolves, renders, saves and cleans up book covers.
    /// Display: actual cover if the file exists, otherwise the bundled default cover (never a broken image).
    /// Save:    bytes -> ImageService (validated, resized, WebP) -> Assets/Images/BookCovers.
    /// </summary>
    public static class BookCoverHelper
    {
        public const string DefaultRelative = ImageFolders.DefaultCover;

        public static string DefaultUrl
        {
            get { return VirtualPathUtility.ToAbsolute("~/" + DefaultRelative); }
        }

        /// <summary>Relative DB-form path ("Assets/..") of the cover, or the default when missing/invalid.</summary>
        public static string ResolveRelative(string coverPath)
        {
            string rel = ImageFolders.Normalize(coverPath);
            if (rel.Length == 0 || rel.Contains("..")) return DefaultRelative;
            try
            {
                if (!File.Exists(ImageService.SafeMap(rel))) return DefaultRelative;
                return rel;
            }
            catch { return DefaultRelative; }
        }

        /// <summary>Browser URL of the cover (application-relative, so it works under any virtual directory).</summary>
        public static string Resolve(string coverPath)
        {
            if (!string.IsNullOrWhiteSpace(coverPath))
            {
                string raw = coverPath.Trim();
                if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    return raw;                      // external URL: cannot be checked; <img onerror> covers failures
            }
            return VirtualPathUtility.ToAbsolute("~/" + ResolveRelative(coverPath));
        }

        /// <summary>
        /// Ready-to-render, HTML-encoded &lt;img&gt;. The whole cover is shown (object-fit: contain, see .sp-cover in
        /// spamast-theme.css); if the file fails to load in the browser it swaps to the default cover once.
        /// </summary>
        public static string Img(string coverPath, string alt, string cssClass)
        {
            string url = Resolve(coverPath);
            string fallback = DefaultUrl;
            return "<img class=\"sp-cover " + HttpUtility.HtmlAttributeEncode(cssClass ?? "") + "\" src=\"" +
                   HttpUtility.HtmlAttributeEncode(url) + "\" alt=\"" + HttpUtility.HtmlAttributeEncode(alt ?? "Book cover") +
                   "\" loading=\"lazy\" onerror=\"this.onerror=null;this.src='" + HttpUtility.JavaScriptStringEncode(fallback) + "';\" />";
        }

        /// <summary>Existing saved cover for this ISBN/ISSN, if any (covers are shared by identifier).</summary>
        public static string FindExisting(string identifier)
        {
            try
            {
                string id = CleanIdentifier(identifier);
                if (id.Length == 0) return null;
                string folderRel = ImageFolders.Resolve(ImageFolders.BookCovers);
                string folderAbs = ImageService.SafeMap(folderRel);
                if (!Directory.Exists(folderAbs)) return null;
                foreach (string f in Directory.GetFiles(folderAbs, id + "_*"))
                {
                    var fi = new FileInfo(f);
                    if (fi.Length > 0 && !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                        return folderRel + "/" + fi.Name;
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Validate + convert + store downloaded/uploaded cover bytes. Always returns a DB-safe relative path:
        /// the saved WebP cover, or the default cover when the bytes are invalid. Nothing is written on failure.
        /// </summary>
        public static string Save(byte[] data, string isbn, string issn)
        {
            string id = CleanIdentifier(!string.IsNullOrWhiteSpace(isbn) ? isbn : issn);
            if (id.Length == 0 || data == null || data.Length == 0) return DefaultRelative;

            string existing = FindExisting(id);
            if (existing != null) return existing;

            ImageResult res = ImageService.Process(data, ImageCategory.Cover, ImageFolders.BookCovers, id);
            return res.Success ? res.RelativePath : DefaultRelative;
        }

        /// <summary>Delete a cover file only when no resource references it any more (never the default cover).</summary>
        public static bool DeleteIfUnreferenced(string coverPath)
        {
            return ImageService.TryDeleteIfUnreferenced(coverPath);
        }

        private static string CleanIdentifier(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s ?? "")
                if (char.IsLetterOrDigit(c) || c == '-') sb.Append(c);
            return sb.Length > 40 ? sb.ToString(0, 40) : sb.ToString();
        }
    }
}
