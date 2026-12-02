-- =====================================================================
-- Phase 2 - Image folder standardization (SPAMAST LMS)
-- Run on the LOCAL development database first. No schema change; data only.
--
-- Target layout (app-relative paths stored in the DB):
--   Assets/Images/Profiles/{Students|Faculty|Staff}/...   students/faculty/staff.profile_path
--   Assets/Images/Logo/{School|Library|System|Institutes|Programs}/...   branding_logos.logo_path
--   Assets/Images/Logo/Defaults/...                        bundled fallback logos (shipped with the app)
--   Assets/Images/BookCovers/...                           library_resources.cover_path
--   Assets/Covers/default-cover.jpg                        bundled default cover (unchanged)
--
-- ORDER OF OPERATIONS
--   1. Back up the database (mysqldump) and copy the site folder.
--   2. Deploy the new build (it ships the files under Assets/Images/Logo/Defaults).
--   3. Run PART A (this script) - repoints the bundled-logo rows.
--   4. Sign in as Admin > Library Settings > Branding > Image migration:
--        Scan -> Migrate (converts to WebP + moves uploads into Assets/Images/...) -> check the site
--        -> Finalize (deletes originals) or Rollback.
--      The tool rewrites students/faculty/staff.profile_path, branding_logos.logo_path and
--      library_resources.cover_path itself, per file, inside a transaction.
--   5. Run PART B (verification queries) - everything should return 0 rows.
-- =====================================================================

-- ---------------------------------------------------------------- PART A
START TRANSACTION;

-- Bundled logos moved from Assets/Logo/ to Assets/Images/Logo/Defaults/
UPDATE branding_logos
   SET logo_path = REPLACE(logo_path, 'Assets/Logo/', 'Assets/Images/Logo/Defaults/'),
       version   = version + 1
 WHERE logo_path LIKE 'Assets/Logo/%';

UPDATE organization_logos
   SET logo_path = REPLACE(logo_path, 'Assets/Logo/', 'Assets/Images/Logo/Defaults/')
 WHERE logo_path LIKE 'Assets/Logo/%';

COMMIT;

-- ---------------------------------------------------------------- PART B (verification, read-only)
-- Rows still pointing at the old bundled-logo folder (expect 0):
SELECT 'branding_logos' AS tbl, logo_id AS id, logo_path AS path FROM branding_logos      WHERE logo_path LIKE 'Assets/Logo/%'
UNION ALL
SELECT 'organization_logos',    logo_id,       logo_path        FROM organization_logos   WHERE logo_path LIKE 'Assets/Logo/%';

-- Uploads still in the OLD folders after the migration tool has run (expect 0 once finished):
SELECT 'students' AS tbl, student_id AS id, profile_path AS path FROM students WHERE profile_path REGEXP '^(~/)?Assets/Profile/'
UNION ALL SELECT 'faculty',  faculty_id,  profile_path FROM faculty WHERE profile_path REGEXP '^(~/)?Assets/Profile/'
UNION ALL SELECT 'staff',    staff_id,    profile_path FROM staff   WHERE profile_path REGEXP '^(~/)?Assets/Profile/'
UNION ALL SELECT 'branding_logos', logo_id, logo_path FROM branding_logos WHERE logo_path LIKE 'Assets/Branding/%'
UNION ALL SELECT 'library_resources', resource_id, cover_path FROM library_resources
          WHERE cover_path IS NOT NULL AND cover_path REGEXP '^(~/)?Assets/Covers/' AND cover_path NOT LIKE '%default-cover%';

-- Profile paths stored in the wrong role folder (expect 0):
SELECT 'students' AS tbl, student_id AS id, profile_path AS path FROM students WHERE profile_path LIKE '%Assets/Images/Profiles/%' AND profile_path NOT LIKE '%Assets/Images/Profiles/Students/%'
UNION ALL SELECT 'faculty', faculty_id, profile_path FROM faculty WHERE profile_path LIKE '%Assets/Images/Profiles/%' AND profile_path NOT LIKE '%Assets/Images/Profiles/Faculty/%'
UNION ALL SELECT 'staff',   staff_id,   profile_path FROM staff   WHERE profile_path LIKE '%Assets/Images/Profiles/%' AND profile_path NOT LIKE '%Assets/Images/Profiles/Staff/%';

-- ---------------------------------------------------------------- ROLLBACK (PART A only)
-- UPDATE branding_logos     SET logo_path = REPLACE(logo_path,'Assets/Images/Logo/Defaults/','Assets/Logo/'), version = version + 1 WHERE logo_path LIKE 'Assets/Images/Logo/Defaults/%';
-- UPDATE organization_logos SET logo_path = REPLACE(logo_path,'Assets/Images/Logo/Defaults/','Assets/Logo/')                       WHERE logo_path LIKE 'Assets/Images/Logo/Defaults/%';
-- (and move the files back to Assets/Logo/). The migration tool has its own per-batch Rollback.
