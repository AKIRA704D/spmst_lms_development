using System;

namespace spmst_lms_development.Assets.Helper
{
    /// <summary>
    /// Single source of truth for where images live. Every upload/display helper uses these
    /// keys and prefixes; no other class should hard-code an image folder.
    ///
    /// Assets/Images/Profiles/{Students|Faculty|Staff}
    /// Assets/Images/Logo/{School|Library|System|Institutes|Programs}
    /// Assets/Images/Logo/Defaults      (bundled fallback logos, never deleted by code)
    /// Assets/Images/BookCovers
    /// Assets/Covers/default-cover.jpg  (bundled default book cover)
    /// </summary>
    public static class ImageFolders
    {
        public const string DefaultCover = "Assets/Covers/default-cover.jpg";
        public const string LogoDefaults = "Assets/Images/Logo/Defaults";

        public const string ProfileStudents = "profile-students";
        public const string ProfileFaculty  = "profile-faculty";
        public const string ProfileStaff    = "profile-staff";
        public const string LogoSchool      = "school";
        public const string LogoLibrary     = "library";
        public const string LogoSystem      = "system";
        public const string LogoInstitutes  = "institutes";
        public const string LogoPrograms    = "programs";
        public const string BookCovers      = "bookcovers";

        /// <summary>Folder key -> app-relative folder. Keys are the ONLY values callers may pass.</summary>
        public static string Resolve(string key)
        {
            switch (key)
            {
                case ProfileStudents: return "Assets/Images/Profiles/Students";
                case ProfileFaculty:  return "Assets/Images/Profiles/Faculty";
                case ProfileStaff:    return "Assets/Images/Profiles/Staff";
                case LogoSchool:      return "Assets/Images/Logo/School";
                case LogoLibrary:
                case "departments":   return "Assets/Images/Logo/Library";   // "Department" logos are the library/department logos
                case LogoSystem:      return "Assets/Images/Logo/System";
                case LogoInstitutes:  return "Assets/Images/Logo/Institutes";
                case LogoPrograms:    return "Assets/Images/Logo/Programs";
                case BookCovers:      return "Assets/Images/BookCovers";
                default: throw new ArgumentException("Unknown image folder key.");
            }
        }

        /// <summary>student|faculty|staff (anything else = staff) -> profile folder key.</summary>
        public static string ProfileKeyForRole(string role)
        {
            string r = (role ?? "").Trim().ToLowerInvariant();
            if (r == "student" || r == "students") return ProfileStudents;
            if (r == "faculty") return ProfileFaculty;
            return ProfileStaff;
        }

        /// <summary>"~/a\b" or "/a/b" -> "a/b". Returns "" for null/blank.</summary>
        public static string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            return raw.Trim().Replace('\\', '/').TrimStart('~', '/');
        }

        /// <summary>Bundled files that code must never delete or migrate.</summary>
        public static bool IsBundledDefault(string rel)
        {
            rel = Normalize(rel);
            return rel.StartsWith(LogoDefaults + "/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Assets/Logo/", StringComparison.OrdinalIgnoreCase)   // legacy location of the same bundled files
                || rel.StartsWith("Assets/Covers/default", StringComparison.OrdinalIgnoreCase)
                || rel.Equals("Assets/Profile/default-cover.png", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True for the new managed tree (excluding bundled defaults).</summary>
        public static bool IsInNewTree(string rel)
        {
            rel = Normalize(rel);
            return rel.StartsWith("Assets/Images/", StringComparison.OrdinalIgnoreCase) && !IsBundledDefault(rel);
        }

        /// <summary>Old upload locations that the migration tool moves into the new tree.</summary>
        public static bool IsLegacyManaged(string rel)
        {
            rel = Normalize(rel);
            if (IsBundledDefault(rel)) return false;
            return rel.StartsWith("Assets/Profile/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Assets/Branding/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Assets/Other/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Assets/Covers/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Files the application itself created and may delete when unreferenced.</summary>
        public static bool IsDeletable(string rel)
        {
            return IsInNewTree(rel) || IsLegacyManaged(rel);
        }

        /// <summary>Legacy path -> folder key for the migration (profile role is supplied by the caller).</summary>
        public static string KeyForLegacyPath(string rel, string profileKey)
        {
            rel = Normalize(rel);
            if (rel.StartsWith("Assets/Branding/School/", StringComparison.OrdinalIgnoreCase))      return LogoSchool;
            if (rel.StartsWith("Assets/Branding/System/", StringComparison.OrdinalIgnoreCase))      return LogoSystem;
            if (rel.StartsWith("Assets/Branding/Departments/", StringComparison.OrdinalIgnoreCase)) return LogoLibrary;
            if (rel.StartsWith("Assets/Branding/Institutes/", StringComparison.OrdinalIgnoreCase))  return LogoInstitutes;
            if (rel.StartsWith("Assets/Branding/Programs/", StringComparison.OrdinalIgnoreCase))    return LogoPrograms;
            if (rel.StartsWith("Assets/Branding/", StringComparison.OrdinalIgnoreCase))             return LogoSchool;
            if (rel.StartsWith("Assets/Covers/", StringComparison.OrdinalIgnoreCase))               return BookCovers;
            return profileKey ?? ProfileStaff;
        }
    }
}
