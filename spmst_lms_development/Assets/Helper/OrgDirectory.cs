using System;
using System.Configuration;
using MySql.Data.MySqlClient;

namespace spmst_lms_development.Assets.Helper
{
    /// <summary>
    /// Keeps students.institute_id / program_id, faculty.institute_id and staff.department_id in step with the
    /// text columns the forms and CSV import still write. Call after any save that can change institute, course
    /// or office_department. Idempotent and cheap (indexed, guarded updates). New names are added to the lookup tables.
    /// </summary>
    public static class OrgDirectory
    {
        private const string C = " COLLATE utf8mb4_unicode_ci";

        public static void SyncBorrowerIds()
        {
            try
            {
                var cs = ConfigurationManager.ConnectionStrings["LmsDb"].ConnectionString;
                using (var conn = new MySqlConnection(cs))
                {
                    conn.Open();
                    string[] sql =
                    {
                        "INSERT IGNORE INTO institutes (institute_name) SELECT DISTINCT TRIM(institute) FROM students WHERE institute IS NOT NULL AND TRIM(institute) <> '' " +
                        "UNION SELECT DISTINCT TRIM(institute) FROM faculty WHERE institute IS NOT NULL AND TRIM(institute) <> ''",

                        "INSERT IGNORE INTO programs (program_name, institute_id) SELECT TRIM(s.course), MIN(i.institute_id) FROM students s " +
                        "LEFT JOIN institutes i ON i.institute_name = TRIM(s.institute)" + C + " WHERE s.course IS NOT NULL AND TRIM(s.course) <> '' GROUP BY TRIM(s.course)",

                        "INSERT IGNORE INTO departments (department_name) SELECT DISTINCT TRIM(office_department) FROM staff WHERE office_department IS NOT NULL AND TRIM(office_department) <> ''",

                        "UPDATE students s JOIN institutes i ON i.institute_name = TRIM(s.institute)" + C + " SET s.institute_id = i.institute_id WHERE s.institute_id IS NULL OR s.institute_id <> i.institute_id",
                        "UPDATE students s JOIN programs p ON p.program_name = TRIM(s.course)" + C + " SET s.program_id = p.program_id WHERE s.program_id IS NULL OR s.program_id <> p.program_id",
                        "UPDATE faculty f JOIN institutes i ON i.institute_name = TRIM(f.institute)" + C + " SET f.institute_id = i.institute_id WHERE f.institute_id IS NULL OR f.institute_id <> i.institute_id",
                        "UPDATE staff st JOIN departments d ON d.department_name = TRIM(st.office_department)" + C + " SET st.department_id = d.department_id WHERE st.department_id IS NULL OR st.department_id <> d.department_id",

                        "UPDATE students SET institute_id = NULL WHERE (institute IS NULL OR TRIM(institute) = '') AND institute_id IS NOT NULL",
                        "UPDATE students SET program_id = NULL WHERE (course IS NULL OR TRIM(course) = '') AND program_id IS NOT NULL",
                        "UPDATE faculty SET institute_id = NULL WHERE (institute IS NULL OR TRIM(institute) = '') AND institute_id IS NOT NULL",
                        "UPDATE staff SET department_id = NULL WHERE (office_department IS NULL OR TRIM(office_department) = '') AND department_id IS NOT NULL"
                    };
                    foreach (var q in sql)
                        using (var cmd = new MySqlCommand(q, conn)) { cmd.CommandTimeout = 60; cmd.ExecuteNonQuery(); }
                }
                BrandingService.Invalidate();   // new institute/program/department may now have no logo -> fallbacks
            }
            catch { /* never block a user save because the directory sync failed; the next save retries */ }
        }
    }
}
