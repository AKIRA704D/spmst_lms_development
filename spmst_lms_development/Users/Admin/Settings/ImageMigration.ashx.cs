using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Hosting;
using System.Web.Script.Serialization;
using System.Web.SessionState;
using MySql.Data.MySqlClient;
using spmst_lms_development.Assets.Helper;

namespace spmst_lms_development.Users.Admin.Settings
{
    /// <summary>
    /// Safe, resumable conversion of EXISTING images (borrower photos + branding logos) to WebP.
    ///   scan      dry run: counts, sizes, missing files, engine check (changes nothing)
    ///   migrate   converts up to `limit` images, updates DB refs only after each file converts and verifies.
    ///             Originals stay on disk. Every step is recorded in App_Data/image-migration/{batch}.json
    ///   finalize  deletes originals that nothing references any more (only after you confirm)
    ///   rollback  points DB refs back to the originals and removes the converted files
    /// Admin only. Bundled defaults (Assets/Images/Logo/Defaults, Assets/Covers/default-cover.jpg) are never touched.
    /// </summary>
    public class ImageMigration : IHttpHandler, IRequiresSessionState
    {
        public bool IsReusable { get { return false; } }

        public class Entry
        {
            public string OldPath { get; set; }
            public string NewPath { get; set; }
            public string Status { get; set; }      // converted | failed | skipped | finalized | rolledback
            public string Error { get; set; }
            public long OldBytes { get; set; }
            public long NewBytes { get; set; }
            public int RowsUpdated { get; set; }
            public bool TildeStyle { get; set; }
        }
        public class Manifest
        {
            public string BatchId { get; set; }
            public string Created { get; set; }
            public List<Entry> Entries { get; set; }
        }

        private class Ref { public string Table; public string Col; public string Path; public bool Tilde; public string Category; }

        public void ProcessRequest(HttpContext context)
        {
            context.Response.ContentType = "application/json";
            context.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!IsCallerAdmin()) { Write(context, new { success = false, message = "Administrator access required." }); return; }

            string action = (context.Request.QueryString["action"] ?? "").Trim().ToLowerInvariant();
            try
            {
                object data;
                switch (action)
                {
                    case "scan": data = Scan(); break;
                    case "migrate": data = Migrate(context); break;
                    case "finalize": data = Finalize(context); break;
                    case "rollback": data = Rollback(context); break;
                    default: throw new ArgumentException("Unknown action.");
                }
                Write(context, new { success = true, data = data });
            }
            catch (ArgumentException ex) { Write(context, new { success = false, message = ex.Message }); }
            catch (Exception) { Write(context, new { success = false, message = "The operation failed. Nothing was deleted." }); }
        }

        // ------------------------------------------------------------ collect references
        private List<Ref> CollectRefs(MySqlConnection conn)
        {
            var list = new List<Ref>();
            Action<string, string, string, string> add = (table, col, cat, sql) =>
            {
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        string raw = Convert.ToString(r[0]).Trim();
                        if (raw.Length == 0) continue;
                        bool tilde = raw.StartsWith("~/");
                        string rel = ImageFolders.Normalize(raw);
                        list.Add(new Ref { Table = table, Col = col, Path = rel, Tilde = tilde, Category = cat });
                    }
            };
            add("students", "profile_path", "Profile", "SELECT DISTINCT profile_path FROM students WHERE profile_path IS NOT NULL");
            add("faculty", "profile_path", "Profile", "SELECT DISTINCT profile_path FROM faculty WHERE profile_path IS NOT NULL");
            add("staff", "profile_path", "Profile", "SELECT DISTINCT profile_path FROM staff WHERE profile_path IS NOT NULL");
            add("branding_logos", "logo_path", "Logo", "SELECT DISTINCT logo_path FROM branding_logos");
            add("library_resources", "cover_path", "Cover", "SELECT DISTINCT cover_path FROM library_resources WHERE cover_path IS NOT NULL");
            return list;
        }

        /// <summary>
        /// A referenced file needs migrating when it lives in an OLD upload location (Assets/Profile, Assets/Branding,
        /// Assets/Covers/&lt;isbn&gt;.jpg, Assets/Other). Files already in Assets/Images/... and bundled defaults are left alone.
        /// </summary>
        private static bool Eligible(string rel)
        {
            if (rel.Contains("..")) return false;
            if (ImageFolders.IsBundledDefault(rel)) return false;
            if (ImageFolders.IsInNewTree(rel)) return false;
            if (!ImageFolders.IsLegacyManaged(rel)) return false;
            string ext = Path.GetExtension(rel).ToLowerInvariant();
            return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".bmp" || ext == ".webp";
        }

        private static string Abs(string rel)
        {
            string root = Path.GetFullPath(HostingEnvironment.MapPath("~/"));
            string full = Path.GetFullPath(HostingEnvironment.MapPath("~/" + rel));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException();
            return full;
        }

        /// <summary>Profile pictures go to the folder of the table that references them (students/faculty/staff).</summary>
        private static string ProfileKeyForTable(string table)
        {
            switch (table)
            {
                case "students": return ImageFolders.ProfileStudents;
                case "faculty":  return ImageFolders.ProfileFaculty;
                default:         return ImageFolders.ProfileStaff;
            }
        }

        private static string FolderKeyFor(string rel, Ref firstRef)
        {
            return ImageFolders.KeyForLegacyPath(rel, ProfileKeyForTable(firstRef == null ? null : firstRef.Table));
        }

        private static ImageCategory CategoryOf(string refCategory)
        {
            return refCategory == "Logo" ? ImageCategory.Logo : refCategory == "Cover" ? ImageCategory.Cover : ImageCategory.Profile;
        }

        // ------------------------------------------------------------ scan (read-only)
        private object Scan()
        {
            int eligible = 0, inNewTree = 0, missing = 0, bundled = 0, unmanaged = 0; long bytes = 0;
            var missingList = new List<string>();
            var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var conn = Open())
            {
                var refs = CollectRefs(conn);
                foreach (var g in refs.GroupBy(r => r.Path, StringComparer.OrdinalIgnoreCase))
                {
                    string rel = g.Key;
                    referenced.Add(rel);
                    if (ImageFolders.IsBundledDefault(rel)) { bundled++; continue; }
                    if (rel.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { unmanaged++; continue; }
                    FileInfo fi;
                    try { fi = new FileInfo(Abs(rel)); } catch { unmanaged++; continue; }
                    if (!fi.Exists || fi.Length == 0) { missing++; if (missingList.Count < 50) missingList.Add(rel); continue; }
                    if (ImageFolders.IsInNewTree(rel)) { inNewTree++; continue; }
                    if (Eligible(rel)) { eligible++; bytes += fi.Length; } else unmanaged++;
                }
            }

            // Files sitting in the OLD upload folders that no database row points to (report only; never deleted here).
            int orphanCount = 0; var orphanSample = new List<string>();
            foreach (string dir in new[] { "Assets/Profile", "Assets/Branding", "Assets/Other", "Assets/Covers" })
            {
                string absDir;
                try { absDir = Abs(dir); } catch { continue; }
                if (!Directory.Exists(absDir)) continue;
                foreach (string f in Directory.GetFiles(absDir, "*", SearchOption.AllDirectories))
                {
                    string rel = dir + "/" + f.Substring(absDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (ImageFolders.IsBundledDefault(rel) || referenced.Contains(rel)) continue;
                    orphanCount++; if (orphanSample.Count < 50) orphanSample.Add(rel);
                }
            }

            return new
            {
                engineAvailable = ImageService.WebPAvailable(),
                eligible = eligible, alreadyWebp = inNewTree, bundledDefaults = bundled,
                missingFiles = missing, missingSample = missingList,
                unmanagedReferences = unmanaged,
                unreferencedFilesInOldFolders = orphanCount, unreferencedSample = orphanSample,
                originalBytes = bytes,
                note = "Nothing was changed. Back up the site and database before running Migrate."
            };
        }

        // ------------------------------------------------------------ migrate (convert to WebP + move into Assets/Images)
        private object Migrate(HttpContext ctx)
        {
            if (!ImageService.WebPAvailable())
                throw new ArgumentException("The WebP engine (Magick.NET) is not available on this server, so nothing was converted or moved.");

            int limit; if (!int.TryParse(ctx.Request.QueryString["limit"], out limit) || limit < 1 || limit > 200) limit = 50;
            string batchId = Sanitize(ctx.Request.QueryString["batch"]);
            Manifest m = string.IsNullOrEmpty(batchId) ? NewManifest() : LoadManifest(batchId);
            var done = new HashSet<string>(m.Entries.Select(e => e.OldPath), StringComparer.OrdinalIgnoreCase);

            int processed = 0, remaining = 0;
            using (var conn = Open())
            {
                var groups = CollectRefs(conn).GroupBy(r => r.Path, StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var g in groups)
                {
                    string rel = g.Key;
                    if (done.Contains(rel) || !Eligible(rel)) continue;
                    if (processed >= limit) { remaining++; continue; }
                    processed++;

                    var first = g.First();
                    var e = new Entry { OldPath = rel, TildeStyle = g.Any(x => x.Tilde) };
                    m.Entries.Add(e);
                    string abs = Abs(rel);
                    if (!File.Exists(abs) || new FileInfo(abs).Length == 0) { e.Status = "skipped"; e.Error = "File missing on disk."; continue; }
                    try
                    {
                        byte[] data = File.ReadAllBytes(abs);
                        e.OldBytes = data.Length;
                        string folderKey = FolderKeyFor(rel, first);
                        ImageResult res;
                        if (rel.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                            res = ImageService.RelocateExisting(rel, folderKey, "mig");            // already WebP: just move
                        else
                            res = ImageService.Process(data, CategoryOf(first.Category), folderKey, "mig"); // convert to WebP + move
                        if (!res.Success || !res.IsWebP) { if (res.Success) ImageService.TryDeleteIfUnreferenced(res.RelativePath); e.Status = "failed"; e.Error = res.Error ?? "Not encoded as WebP."; continue; }
                        if (!File.Exists(Abs(res.RelativePath)) || res.NewBytes <= 0) { e.Status = "failed"; e.Error = "Converted file could not be verified."; continue; }

                        e.NewPath = res.RelativePath; e.NewBytes = res.NewBytes;
                        e.RowsUpdated = RepointAll(conn, rel, res.RelativePath, e.TildeStyle);
                        e.Status = "converted";   // "converted" = migrated (converted and/or moved); original stays until Finalize
                    }
                    catch (Exception) { e.Status = "failed"; e.Error = "Unexpected error."; }
                }
            }
            SaveManifest(m);
            BrandingService.Invalidate();
            return Report(m, processed, remaining);
        }

        /// <summary>Update every reference to oldRel (both "~/..." and plain styles) atomically.</summary>
        private static int RepointAll(MySqlConnection conn, string oldRel, string newRel, bool anyTilde)
        {
            int rows = 0;
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    foreach (var t in new[] { "students", "faculty", "staff" })
                        using (var c = new MySqlCommand("UPDATE " + t + " SET profile_path = IF(profile_path LIKE '~/%', CONCAT('~/', @n), @n) WHERE profile_path IN (@o, CONCAT('~/', @o))", conn, tx))
                        { c.Parameters.AddWithValue("@n", newRel); c.Parameters.AddWithValue("@o", oldRel); rows += c.ExecuteNonQuery(); }
                    using (var c = new MySqlCommand("UPDATE library_resources SET cover_path = IF(cover_path LIKE '~/%', CONCAT('~/', @n), @n) WHERE cover_path IN (@o, CONCAT('~/', @o))", conn, tx))
                    { c.Parameters.AddWithValue("@n", newRel); c.Parameters.AddWithValue("@o", oldRel); rows += c.ExecuteNonQuery(); }
                    using (var c = new MySqlCommand("UPDATE branding_logos SET logo_path = @n, version = version + 1 WHERE logo_path = @o", conn, tx))
                    { c.Parameters.AddWithValue("@n", newRel); c.Parameters.AddWithValue("@o", oldRel); rows += c.ExecuteNonQuery(); }
                    tx.Commit();
                }
                catch { tx.Rollback(); throw; }
            }
            return rows;
        }

        // ------------------------------------------------------------ finalize / rollback
        private object Finalize(HttpContext ctx)
        {
            if (!string.Equals(ctx.Request.QueryString["confirm"], "yes", StringComparison.Ordinal))
                throw new ArgumentException("Confirmation required: this permanently deletes the original images.");
            var m = LoadManifest(Sanitize(ctx.Request.QueryString["batch"]));
            int deleted = 0, kept = 0;
            foreach (var e in m.Entries.Where(x => x.Status == "converted"))
            {
                if (ImageService.TryDeleteIfUnreferenced(e.OldPath)) deleted++; else kept++;
                e.Status = "finalized";
            }
            SaveManifest(m);
            return new { originalsDeleted = deleted, originalsKept = kept, report = Report(m, 0, 0) };
        }

        private object Rollback(HttpContext ctx)
        {
            var m = LoadManifest(Sanitize(ctx.Request.QueryString["batch"]));
            int reverted = 0;
            using (var conn = Open())
                foreach (var e in m.Entries.Where(x => x.Status == "converted"))
                {
                    if (!File.Exists(Abs(e.OldPath))) continue;       // original gone (finalized elsewhere): cannot revert this one
                    RepointAll(conn, e.NewPath, e.OldPath, e.TildeStyle);
                    ImageService.TryDeleteIfUnreferenced(e.NewPath);
                    e.Status = "rolledback"; reverted++;
                }
            SaveManifest(m);
            BrandingService.Invalidate();
            return new { reverted = reverted, report = Report(m, 0, 0) };
        }

        // ------------------------------------------------------------ report + manifest
        private static object Report(Manifest m, int processed, int remaining)
        {
            var conv = m.Entries.Where(e => e.Status == "converted" || e.Status == "finalized").ToList();
            long oldB = conv.Sum(e => e.OldBytes), newB = conv.Sum(e => e.NewBytes);
            return new
            {
                batch = m.BatchId,
                processedThisCall = processed, remaining = remaining,
                totalDetected = m.Entries.Count,
                converted = conv.Count,
                failed = m.Entries.Count(e => e.Status == "failed"),
                skipped = m.Entries.Count(e => e.Status == "skipped"),
                rolledBack = m.Entries.Count(e => e.Status == "rolledback"),
                originalBytes = oldB, newBytes = newB, savedBytes = oldB - newB,
                savedPercent = oldB > 0 ? Math.Round(100.0 * (oldB - newB) / oldB, 1) : 0.0,
                dbRowsUpdated = conv.Sum(e => e.RowsUpdated),
                problems = m.Entries.Where(e => e.Status == "failed" || e.Status == "skipped").Take(25)
                            .Select(e => new { path = e.OldPath, status = e.Status, reason = e.Error })
            };
        }

        private static string Sanitize(string s)
        {
            s = s ?? "";
            return new string(s.Where(ch => char.IsLetterOrDigit(ch) || ch == '-').ToArray());
        }

        private static string ManifestPath(string batch)
        {
            string dir = HostingEnvironment.MapPath("~/App_Data/image-migration");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, batch + ".json");
        }

        private static Manifest NewManifest()
        {
            return new Manifest { BatchId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"), Created = DateTime.UtcNow.ToString("o"), Entries = new List<Entry>() };
        }

        private static Manifest LoadManifest(string batch)
        {
            if (string.IsNullOrEmpty(batch)) throw new ArgumentException("A batch id is required.");
            string p = ManifestPath(batch);
            if (!File.Exists(p)) throw new ArgumentException("Batch not found.");
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Manifest>(File.ReadAllText(p));
        }

        private static void SaveManifest(Manifest m)
        {
            File.WriteAllText(ManifestPath(m.BatchId), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(m));
        }

        private static MySqlConnection Open()
        {
            var conn = new MySqlConnection(ConfigurationManager.ConnectionStrings["LmsDb"].ConnectionString);
            conn.Open(); return conn;
        }

        private static bool IsCallerAdmin()
        {
            try
            {
                if (string.IsNullOrEmpty(spmst_lms_development.sessionHelper.UserID)) return false;
                string role = spmst_lms_development.sessionHelper.GetRoleDisplayName() ?? "";
                return role.Equals("admin", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static void Write(HttpContext ctx, object payload)
        {
            ctx.Response.Write(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(payload));
        }
    }
}
