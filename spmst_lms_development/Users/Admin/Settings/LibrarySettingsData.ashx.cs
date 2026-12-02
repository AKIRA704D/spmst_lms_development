using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Web;
using System.Web.Script.Serialization;
using System.Web.SessionState;
using MySql.Data.MySqlClient;
using spmst_lms_development.Assets.Helper;

namespace spmst_lms_development.Users.Admin.Settings
{
    public class LibrarySettingsData : IHttpHandler, IRequiresSessionState
    {
        public bool IsReusable { get { return false; } }

        private static readonly string[] TermsAllowedExtensions = { ".pdf" };
        private static readonly string[] ImageAllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp" };

        public void ProcessRequest(HttpContext context)
        {
            context.Response.ContentType = "application/json";
            context.Response.Cache.SetCacheability(HttpCacheability.NoCache);

            string action = (context.Request.QueryString["action"] ?? "").Trim().ToLowerInvariant();

            if (!IsCallerAdmin())
            {
                WriteJson(context, new { success = false, message = "You must be signed in as an administrator to do this." });
                return;
            }

            try
            {
                object result;

                switch (action)
                {
                    // Contact
                    case "getcontact": result = GetContact(); break;
                    case "savecontact": result = SaveContact(context); break;

                    // About
                    case "getabout": result = GetAbout(); break;
                    case "saveabout": result = SaveAbout(context); break;

                    // Services
                    case "listservices": result = ListServices(); break;
                    case "saveservice": result = SaveService(context); break;
                    case "deleteservice": result = DeleteService(context); break;

                    // Terms
                    case "listterms": result = ListTerms(); break;
                    case "uploadterms": result = UploadTerms(context); break;
                    case "setactiveterms": result = SetActiveTerms(context); break;
                    case "deleteterms": result = DeleteTerms(context); break;

                    // Branding (Logo)
                    case "getbranding": result = GetBranding(); break;
                    case "uploadlogo": result = UploadLogo(context); break;
                    case "resetlogo": result = ResetLogo(); break;

                    // Branding v2 (five logo categories)
                    case "listlogos": result = ListLogos(); break;
                    case "listentities": result = ListEntities(); break;
                    case "savelogo": result = SaveLogo(context); break;
                    case "deletelogo": result = DeleteLogo(context); break;

                    default:
                        WriteJson(context, new { success = false, message = "Unknown action." });
                        return;
                }

                WriteJson(context, new { success = true, data = result });
            }
            catch (Exception ex)
            {
                WriteJson(context, new { success = false, message = "Server error: " + ex.Message });
            }
        }

        // ==========================================================================
        // BRANDING (Uses organization_logos and existing LogoHelper)
        // ==========================================================================

        private object GetBranding()
        {
            string currentLogoPath = LogoHelper.GetHeaderLogo("School");
            // Strip the leading "~/" if present so it matches frontend expectations
            currentLogoPath = currentLogoPath.TrimStart('~', '/');
            return new { logoPath = currentLogoPath };
        }

        private object UploadLogo(HttpContext context)
        {
            if (context.Request.Files.Count == 0) throw new ArgumentException("No file uploaded.");
            HttpPostedFile file = context.Request.Files[0];

            // Centralized pipeline: validates (size, real signature, decode), resizes, encodes to WebP.
            ImageResult img = ImageService.Process(file, ImageCategory.Logo, "school", "school");
            if (!img.Success) throw new ArgumentException(img.Error);

            string oldPath = null;
            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    using (var sel = new MySqlCommand("SELECT logo_path FROM branding_logos WHERE logo_category = 'School' AND is_active = 1 LIMIT 1 FOR UPDATE", conn, tx))
                    {
                        var o = sel.ExecuteScalar();
                        if (o != null && o != DBNull.Value) oldPath = o.ToString();
                    }
                    int rows;
                    using (var cmd = new MySqlCommand(@"UPDATE branding_logos SET logo_path = @path, version = version + 1
                                                        WHERE logo_category = 'School' AND is_active = 1", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@path", img.RelativePath);
                        rows = cmd.ExecuteNonQuery();
                    }
                    if (rows == 0)
                    {
                        using (var ins = new MySqlCommand(@"INSERT INTO branding_logos (logo_category, logo_name, logo_path, is_default)
                                                            VALUES ('School', 'SPAMAST', @path, 1)", conn, tx))
                        {
                            ins.Parameters.AddWithValue("@path", img.RelativePath);
                            ins.ExecuteNonQuery();
                        }
                    }
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    ImageService.TryDeleteIfUnreferenced(img.RelativePath); // never leave an orphan file
                    throw;
                }
            }

            BrandingService.Invalidate();
            if (!string.IsNullOrEmpty(oldPath) && oldPath != img.RelativePath)
                ImageService.TryDeleteIfUnreferenced(oldPath);   // only after the DB points at the new file
            return GetBranding();
        }

        private object ResetLogo()
        {
            string oldPath = null;
            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                using (var sel = new MySqlCommand("SELECT logo_path FROM branding_logos WHERE logo_category = 'School' AND is_active = 1 LIMIT 1 FOR UPDATE", conn, tx))
                {
                    var o = sel.ExecuteScalar();
                    if (o != null && o != DBNull.Value) oldPath = o.ToString();
                }
                using (var cmd = new MySqlCommand(@"UPDATE branding_logos SET logo_path = @path, version = version + 1
                                                    WHERE logo_category = 'School' AND is_active = 1", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@path", BrandingService.DefaultSchool);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            BrandingService.Invalidate();
            if (!string.IsNullOrEmpty(oldPath)) ImageService.TryDeleteIfUnreferenced(oldPath);
            return GetBranding();
        }

        // ==========================================================================
        // BRANDING V2 : School / Department / System / Institute / Program logos
        // ==========================================================================

        private static readonly string[] LogoCategories = { "School", "Department", "System", "Institute", "Program" };

        private object ListLogos()
        {
            var rows = new List<object>();
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT b.logo_id, b.logo_category, b.logo_name, b.logo_path, b.is_active, b.is_default, b.version,
                       b.department_id, b.institute_id, b.program_id,
                       COALESCE(d.department_name, i.institute_name, p.program_name) AS entity_name,
                       b.updated_at
                FROM branding_logos b
                LEFT JOIN departments d ON d.department_id = b.department_id
                LEFT JOIN institutes  i ON i.institute_id  = b.institute_id
                LEFT JOIN programs    p ON p.program_id    = b.program_id
                ORDER BY FIELD(b.logo_category,'School','System','Department','Institute','Program'),
                         b.is_default DESC, entity_name, b.logo_name", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    string path = Convert.ToString(r["logo_path"]);
                    rows.Add(new
                    {
                        logoId = Convert.ToInt32(r["logo_id"]),
                        category = Convert.ToString(r["logo_category"]),
                        name = Convert.ToString(r["logo_name"]),
                        path = path,
                        url = "/" + path.TrimStart('/') + "?v=" + Convert.ToInt32(r["version"]),
                        fileOk = BrandingService.IsUsable(path),
                        isActive = Convert.ToInt32(r["is_active"]) == 1,
                        isDefault = Convert.ToInt32(r["is_default"]) == 1,
                        departmentId = r["department_id"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["department_id"]),
                        instituteId = r["institute_id"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["institute_id"]),
                        programId = r["program_id"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["program_id"]),
                        entityName = r["entity_name"] == DBNull.Value ? "" : Convert.ToString(r["entity_name"])
                    });
                }
            }
            return rows;
        }

        private object ListEntities()
        {
            var deps = new List<object>(); var insts = new List<object>(); var progs = new List<object>();
            using (var conn = OpenConnection())
            {
                using (var c = new MySqlCommand("SELECT department_id, department_name FROM departments WHERE is_active = 1 ORDER BY department_name", conn))
                using (var r = c.ExecuteReader()) while (r.Read()) deps.Add(new { id = Convert.ToInt32(r[0]), name = Convert.ToString(r[1]) });
                using (var c = new MySqlCommand("SELECT institute_id, institute_name FROM institutes WHERE is_active = 1 ORDER BY institute_name", conn))
                using (var r = c.ExecuteReader()) while (r.Read()) insts.Add(new { id = Convert.ToInt32(r[0]), name = Convert.ToString(r[1]) });
                using (var c = new MySqlCommand("SELECT program_id, program_name, institute_id FROM programs WHERE is_active = 1 ORDER BY program_name", conn))
                using (var r = c.ExecuteReader()) while (r.Read()) progs.Add(new { id = Convert.ToInt32(r[0]), name = Convert.ToString(r[1]), instituteId = r[2] == DBNull.Value ? (int?)null : Convert.ToInt32(r[2]) });
            }
            return new { departments = deps, institutes = insts, programs = progs };
        }

        /// <summary>Find an entity id by exact name, or create it (inside the caller's transaction).</summary>
        private static int GetOrCreateEntity(MySqlConnection conn, MySqlTransaction tx, string table, string idCol, string nameCol, string name, int? parentInstituteId)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > 100) throw new ArgumentException("Enter a name (max 100 characters).");
            using (var sel = new MySqlCommand("SELECT " + idCol + " FROM " + table + " WHERE " + nameCol + " = @n LIMIT 1", conn, tx))
            {
                sel.Parameters.AddWithValue("@n", name);
                var o = sel.ExecuteScalar();
                if (o != null && o != DBNull.Value) return Convert.ToInt32(o);
            }
            string sql = table == "programs"
                ? "INSERT INTO programs (program_name, institute_id) VALUES (@n, @inst)"
                : "INSERT INTO " + table + " (" + nameCol + ") VALUES (@n)";
            using (var ins = new MySqlCommand(sql, conn, tx))
            {
                ins.Parameters.AddWithValue("@n", name);
                if (table == "programs") ins.Parameters.AddWithValue("@inst", (object)parentInstituteId ?? DBNull.Value);
                ins.ExecuteNonQuery();
                return (int)ins.LastInsertedId;
            }
        }

        private object SaveLogo(HttpContext context)
        {
            var f = context.Request.Form;
            int logoId; int.TryParse(f["logoId"], out logoId);
            string category = (f["category"] ?? "").Trim();
            if (Array.IndexOf(LogoCategories, category) < 0) throw new ArgumentException("Choose a valid logo category.");
            string logoName = (f["logoName"] ?? "").Trim();
            if (logoName.Length == 0 || logoName.Length > 150) throw new ArgumentException("Logo name is required (max 150 characters).");
            bool isActive = !string.Equals(f["isActive"], "false", StringComparison.OrdinalIgnoreCase);
            bool isDefault = string.Equals(f["isDefault"], "true", StringComparison.OrdinalIgnoreCase);
            if (category == "School" || category == "System") isDefault = true;
            if (!isActive && isDefault && (category == "School" || category == "System"))
                throw new ArgumentException("The " + category + " logo must stay active. Replace it instead.");
            int entityId; int.TryParse(f["entityId"], out entityId);
            string newEntityName = (f["newEntityName"] ?? "").Trim();
            int parentInst; int? parentInstituteId = int.TryParse(f["parentInstituteId"], out parentInst) && parentInst > 0 ? parentInst : (int?)null;

            HttpPostedFile file = context.Request.Files.Count > 0 ? context.Request.Files["file"] ?? context.Request.Files[0] : null;
            bool hasFile = file != null && file.ContentLength > 0;
            if (logoId == 0 && !hasFile) throw new ArgumentException("Please choose a logo image.");

            string folderKey = category == "School" ? "school" : category == "System" ? "system" :
                               category == "Department" ? "departments" : category == "Institute" ? "institutes" : "programs";
            ImageResult img = null;
            if (hasFile)
            {
                img = ImageService.Process(file, ImageCategory.Logo, folderKey, category);
                if (!img.Success) throw new ArgumentException(img.Error);
            }

            string oldPath = null; int savedId = logoId;
            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    int? depId = null, instId = null, progId = null;
                    if (category == "Department" || category == "Institute" || category == "Program")
                    {
                        string table = category == "Department" ? "departments" : category == "Institute" ? "institutes" : "programs";
                        string idCol = category == "Department" ? "department_id" : category == "Institute" ? "institute_id" : "program_id";
                        string nameCol = category == "Department" ? "department_name" : category == "Institute" ? "institute_name" : "program_name";
                        int resolved;
                        if (entityId > 0)
                        {
                            using (var chk = new MySqlCommand("SELECT COUNT(*) FROM " + table + " WHERE " + idCol + " = @id", conn, tx))
                            {
                                chk.Parameters.AddWithValue("@id", entityId);
                                if (Convert.ToInt32(chk.ExecuteScalar()) == 0) throw new ArgumentException("The selected " + category.ToLowerInvariant() + " no longer exists.");
                            }
                            resolved = entityId;
                        }
                        else resolved = GetOrCreateEntity(conn, tx, table, idCol, nameCol, newEntityName, parentInstituteId);
                        if (category == "Department") depId = resolved; else if (category == "Institute") instId = resolved; else progId = resolved;
                    }

                    // One ACTIVE logo per slot (the DB enforces it too; this gives a friendly message)
                    if (isActive)
                    {
                        string slotWhere = category == "School" ? "logo_category = 'School'" :
                                           category == "System" ? "logo_category = 'System'" :
                                           category == "Department" ? "department_id = @eid" :
                                           category == "Institute" ? "institute_id = @eid" : "program_id = @eid";
                        using (var dup = new MySqlCommand("SELECT COUNT(*) FROM branding_logos WHERE is_active = 1 AND " + slotWhere + " AND logo_id <> @self", conn, tx))
                        {
                            dup.Parameters.AddWithValue("@self", logoId);
                            dup.Parameters.AddWithValue("@eid", (object)(depId ?? instId ?? progId) ?? DBNull.Value);
                            if (Convert.ToInt32(dup.ExecuteScalar()) > 0)
                                throw new ArgumentException(category == "School" || category == "System"
                                    ? "An active " + category + " logo already exists. Edit it to replace the image."
                                    : "This " + category.ToLowerInvariant() + " already has an active logo. Edit it instead.");
                        }
                    }

                    // Only one default per category
                    if (isActive && isDefault && category == "Department")
                    {
                        using (var clr = new MySqlCommand("UPDATE branding_logos SET is_default = 0 WHERE logo_category = 'Department' AND logo_id <> @self", conn, tx))
                        {
                            clr.Parameters.AddWithValue("@self", logoId);
                            clr.ExecuteNonQuery();
                        }
                    }
                    if (category == "Institute" || category == "Program") isDefault = false;

                    if (logoId > 0)
                    {
                        using (var sel = new MySqlCommand("SELECT logo_path FROM branding_logos WHERE logo_id = @id FOR UPDATE", conn, tx))
                        {
                            sel.Parameters.AddWithValue("@id", logoId);
                            var o = sel.ExecuteScalar();
                            if (o == null) throw new ArgumentException("That logo no longer exists.");
                            oldPath = Convert.ToString(o);
                        }
                        using (var up = new MySqlCommand(@"UPDATE branding_logos
                              SET logo_category = @cat, logo_name = @name, logo_path = @path,
                                  department_id = @dep, institute_id = @inst, program_id = @prog,
                                  is_active = @act, is_default = @def, version = version + @bump
                              WHERE logo_id = @id", conn, tx))
                        {
                            up.Parameters.AddWithValue("@cat", category);
                            up.Parameters.AddWithValue("@name", logoName);
                            up.Parameters.AddWithValue("@path", hasFile ? img.RelativePath : oldPath);
                            up.Parameters.AddWithValue("@dep", (object)depId ?? DBNull.Value);
                            up.Parameters.AddWithValue("@inst", (object)instId ?? DBNull.Value);
                            up.Parameters.AddWithValue("@prog", (object)progId ?? DBNull.Value);
                            up.Parameters.AddWithValue("@act", isActive ? 1 : 0);
                            up.Parameters.AddWithValue("@def", isDefault ? 1 : 0);
                            up.Parameters.AddWithValue("@bump", 1);
                            up.Parameters.AddWithValue("@id", logoId);
                            up.ExecuteNonQuery();
                        }
                    }
                    else
                    {
                        using (var ins = new MySqlCommand(@"INSERT INTO branding_logos
                              (logo_category, logo_name, logo_path, department_id, institute_id, program_id, is_active, is_default)
                              VALUES (@cat, @name, @path, @dep, @inst, @prog, @act, @def)", conn, tx))
                        {
                            ins.Parameters.AddWithValue("@cat", category);
                            ins.Parameters.AddWithValue("@name", logoName);
                            ins.Parameters.AddWithValue("@path", img.RelativePath);
                            ins.Parameters.AddWithValue("@dep", (object)depId ?? DBNull.Value);
                            ins.Parameters.AddWithValue("@inst", (object)instId ?? DBNull.Value);
                            ins.Parameters.AddWithValue("@prog", (object)progId ?? DBNull.Value);
                            ins.Parameters.AddWithValue("@act", isActive ? 1 : 0);
                            ins.Parameters.AddWithValue("@def", isDefault ? 1 : 0);
                            ins.ExecuteNonQuery();
                            savedId = (int)ins.LastInsertedId;
                        }
                    }
                    tx.Commit();
                }
                catch (MySqlException ex)
                {
                    tx.Rollback();
                    if (img != null) ImageService.TryDeleteIfUnreferenced(img.RelativePath);
                    if (ex.Number == 1062) throw new ArgumentException("A logo is already assigned to that slot.");
                    throw;
                }
                catch
                {
                    tx.Rollback();
                    if (img != null) ImageService.TryDeleteIfUnreferenced(img.RelativePath); // no orphan file
                    throw;
                }
            }

            BrandingService.Invalidate();
            if (hasFile && !string.IsNullOrEmpty(oldPath) && oldPath != img.RelativePath)
                ImageService.TryDeleteIfUnreferenced(oldPath);   // only after the DB points at the new file
            return new { logoId = savedId, warning = img != null ? img.Warning : null,
                         savedBytes = img != null ? img.OriginalBytes - img.NewBytes : 0L };
        }

        private object DeleteLogo(HttpContext context)
        {
            int logoId;
            if (!int.TryParse(context.Request.Form["logoId"], out logoId)) throw new ArgumentException("A valid logoId is required.");
            string path = null;
            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                using (var sel = new MySqlCommand("SELECT logo_path FROM branding_logos WHERE logo_id = @id FOR UPDATE", conn, tx))
                {
                    sel.Parameters.AddWithValue("@id", logoId);
                    var o = sel.ExecuteScalar();
                    if (o == null) throw new ArgumentException("That logo no longer exists.");
                    path = Convert.ToString(o);
                }
                using (var del = new MySqlCommand("DELETE FROM branding_logos WHERE logo_id = @id", conn, tx))
                {
                    del.Parameters.AddWithValue("@id", logoId);
                    del.ExecuteNonQuery();
                }
                tx.Commit();
            }
            BrandingService.Invalidate();
            ImageService.TryDeleteIfUnreferenced(path);   // skips shared files and bundled defaults
            return new { deleted = true };
        }

        // ==========================================================================
        // EXISTING METHODS (Contact, About, Services, Terms)
        // ==========================================================================

        private object GetContact()
        {
            const string sql = @"SELECT contact_id, address, phone, email, hours_weekdays, hours_saturday, hours_sunday, facebook_url, map_embed_url, updated_at
                                  FROM library_contact_info ORDER BY contact_id DESC LIMIT 1";
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    return new
                    {
                        contactId = ReadInt(reader, "contact_id"),
                        address = ReadString(reader, "address"),
                        phone = ReadString(reader, "phone"),
                        email = ReadString(reader, "email"),
                        hoursWeekdays = ReadString(reader, "hours_weekdays"),
                        hoursSaturday = ReadString(reader, "hours_saturday"),
                        hoursSunday = ReadString(reader, "hours_sunday"),
                        facebookUrl = ReadString(reader, "facebook_url"),
                        mapEmbedUrl = ReadString(reader, "map_embed_url"),
                        updatedAt = ReadDate(reader, "updated_at")
                    };
                }
            }
            return null;
        }

        private object SaveContact(HttpContext context)
        {
            var f = context.Request.Form;
            string adminId = CurrentUserId();
            int? existingId = GetSingleRowId("library_contact_info", "contact_id");

            using (var conn = OpenConnection())
            {
                MySqlCommand cmd;
                if (existingId.HasValue)
                {
                    cmd = new MySqlCommand(@"UPDATE library_contact_info SET
                        address=@address, phone=@phone, email=@email,
                        hours_weekdays=@hw, hours_saturday=@hs, hours_sunday=@hsu,
                        facebook_url=@fb, map_embed_url=@map, updated_by=@by
                        WHERE contact_id=@id", conn);
                    cmd.Parameters.AddWithValue("@id", existingId.Value);
                }
                else
                {
                    cmd = new MySqlCommand(@"INSERT INTO library_contact_info
                        (address, phone, email, hours_weekdays, hours_saturday, hours_sunday, facebook_url, map_embed_url, updated_by)
                        VALUES (@address, @phone, @email, @hw, @hs, @hsu, @fb, @map, @by)", conn);
                }

                cmd.Parameters.AddWithValue("@address", f["address"] ?? "");
                cmd.Parameters.AddWithValue("@phone", f["phone"] ?? "");
                cmd.Parameters.AddWithValue("@email", f["email"] ?? "");
                cmd.Parameters.AddWithValue("@hw", f["hoursWeekdays"] ?? "");
                cmd.Parameters.AddWithValue("@hs", f["hoursSaturday"] ?? "");
                cmd.Parameters.AddWithValue("@hsu", f["hoursSunday"] ?? "");
                cmd.Parameters.AddWithValue("@fb", f["facebookUrl"] ?? "");
                cmd.Parameters.AddWithValue("@map", f["mapEmbedUrl"] ?? "");
                cmd.Parameters.AddWithValue("@by", (object)adminId ?? DBNull.Value);

                using (cmd) cmd.ExecuteNonQuery();
            }
            return GetContact();
        }

        private object GetAbout()
        {
            const string sql = @"SELECT about_id, heading, body, stat1_label, stat1_value, stat2_label, stat2_value, stat3_label, stat3_value, updated_at
                                  FROM library_about_us ORDER BY about_id DESC LIMIT 1";
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    return new
                    {
                        aboutId = ReadInt(reader, "about_id"),
                        heading = ReadString(reader, "heading"),
                        body = ReadString(reader, "body"),
                        stat1Label = ReadString(reader, "stat1_label"),
                        stat1Value = ReadString(reader, "stat1_value"),
                        stat2Label = ReadString(reader, "stat2_label"),
                        stat2Value = ReadString(reader, "stat2_value"),
                        stat3Label = ReadString(reader, "stat3_label"),
                        stat3Value = ReadString(reader, "stat3_value"),
                        updatedAt = ReadDate(reader, "updated_at")
                    };
                }
            }
            return null;
        }

        private object SaveAbout(HttpContext context)
        {
            var f = context.Request.Form;
            string adminId = CurrentUserId();
            int? existingId = GetSingleRowId("library_about_us", "about_id");

            using (var conn = OpenConnection())
            {
                MySqlCommand cmd;
                if (existingId.HasValue)
                {
                    cmd = new MySqlCommand(@"UPDATE library_about_us SET
                        heading=@heading, body=@body,
                        stat1_label=@s1l, stat1_value=@s1v,
                        stat2_label=@s2l, stat2_value=@s2v,
                        stat3_label=@s3l, stat3_value=@s3v,
                        updated_by=@by WHERE about_id=@id", conn);
                    cmd.Parameters.AddWithValue("@id", existingId.Value);
                }
                else
                {
                    cmd = new MySqlCommand(@"INSERT INTO library_about_us
                        (heading, body, stat1_label, stat1_value, stat2_label, stat2_value, stat3_label, stat3_value, updated_by)
                        VALUES (@heading, @body, @s1l, @s1v, @s2l, @s2v, @s3l, @s3v, @by)", conn);
                }

                cmd.Parameters.AddWithValue("@heading", f["heading"] ?? "");
                cmd.Parameters.AddWithValue("@body", f["body"] ?? "");
                cmd.Parameters.AddWithValue("@s1l", f["stat1Label"] ?? "");
                cmd.Parameters.AddWithValue("@s1v", f["stat1Value"] ?? "");
                cmd.Parameters.AddWithValue("@s2l", f["stat2Label"] ?? "");
                cmd.Parameters.AddWithValue("@s2v", f["stat2Value"] ?? "");
                cmd.Parameters.AddWithValue("@s3l", f["stat3Label"] ?? "");
                cmd.Parameters.AddWithValue("@s3v", f["stat3Value"] ?? "");
                cmd.Parameters.AddWithValue("@by", (object)adminId ?? DBNull.Value);

                using (cmd) cmd.ExecuteNonQuery();
            }
            return GetAbout();
        }

        private object ListServices()
        {
            const string sql = @"SELECT service_id, icon_class, title, description, sort_order, is_active
                                  FROM library_services ORDER BY sort_order ASC, service_id ASC";
            var list = new List<object>();
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    list.Add(new
                    {
                        serviceId = ReadInt(reader, "service_id"),
                        iconClass = ReadString(reader, "icon_class"),
                        title = ReadString(reader, "title"),
                        description = ReadString(reader, "description"),
                        sortOrder = ReadInt(reader, "sort_order"),
                        isActive = ReadBool(reader, "is_active")
                    });
                }
            }
            return list;
        }

        private object SaveService(HttpContext context)
        {
            var f = context.Request.Form;
            int serviceId;
            bool isUpdate = int.TryParse(f["serviceId"], out serviceId) && serviceId > 0;
            bool isActive = string.Equals(f["isActive"], "true", StringComparison.OrdinalIgnoreCase) || f["isActive"] == "on" || f["isActive"] == "1";
            int sortOrder;
            if (!int.TryParse(f["sortOrder"], out sortOrder)) sortOrder = 0;

            string title = (f["title"] ?? "").Trim();
            if (string.IsNullOrEmpty(title)) throw new ArgumentException("Service title is required.");

            using (var conn = OpenConnection())
            {
                MySqlCommand cmd;
                if (isUpdate)
                {
                    cmd = new MySqlCommand(@"UPDATE library_services SET
                        icon_class=@icon, title=@title, description=@desc, sort_order=@sort, is_active=@active
                        WHERE service_id=@id", conn);
                    cmd.Parameters.AddWithValue("@id", serviceId);
                }
                else
                {
                    cmd = new MySqlCommand(@"INSERT INTO library_services
                        (icon_class, title, description, sort_order, is_active)
                        VALUES (@icon, @title, @desc, @sort, @active)", conn);
                }

                cmd.Parameters.AddWithValue("@icon", string.IsNullOrWhiteSpace(f["iconClass"]) ? "fa-book" : f["iconClass"].Trim());
                cmd.Parameters.AddWithValue("@title", title);
                cmd.Parameters.AddWithValue("@desc", f["description"] ?? "");
                cmd.Parameters.AddWithValue("@sort", sortOrder);
                cmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);

                using (cmd) cmd.ExecuteNonQuery();
            }
            return ListServices();
        }

        private object DeleteService(HttpContext context)
        {
            int serviceId;
            if (!int.TryParse(context.Request.Form["serviceId"], out serviceId)) throw new ArgumentException("A valid serviceId is required.");

            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand("DELETE FROM library_services WHERE service_id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", serviceId);
                cmd.ExecuteNonQuery();
            }
            return ListServices();
        }

        private object ListTerms()
        {
            const string sql = @"SELECT terms_id, title, version_label, file_path, is_active, uploaded_at
                                  FROM library_terms ORDER BY uploaded_at DESC";
            var list = new List<object>();
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    list.Add(new
                    {
                        termsId = ReadInt(reader, "terms_id"),
                        title = ReadString(reader, "title"),
                        versionLabel = ReadString(reader, "version_label"),
                        filePath = ReadString(reader, "file_path").Replace('\\', '/'),
                        isActive = ReadBool(reader, "is_active"),
                        uploadedAt = ReadDate(reader, "uploaded_at")
                    });
                }
            }
            return list;
        }

        private object UploadTerms(HttpContext context)
        {
            if (context.Request.Files.Count == 0) throw new ArgumentException("No file was uploaded.");
            HttpPostedFile file = context.Request.Files["file"] ?? context.Request.Files[0];
            if (file == null || file.ContentLength <= 0) throw new ArgumentException("The uploaded file is empty.");

            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            bool extOk = false;
            foreach (var allowed in TermsAllowedExtensions) if (ext == allowed) extOk = true;
            if (!extOk) throw new ArgumentException("Only PDF files are allowed.");

            string title = context.Request.Form["title"];
            if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(file.FileName);
            string versionLabel = context.Request.Form["versionLabel"] ?? "";
            bool setActive = string.Equals(context.Request.Form["isActive"], "true", StringComparison.OrdinalIgnoreCase)
                              || context.Request.Form["isActive"] == "on" || context.Request.Form["isActive"] == "1";

            string folderPhysical = context.Server.MapPath("~/Assets/Terms/");
            if (!Directory.Exists(folderPhysical)) Directory.CreateDirectory(folderPhysical);

            string safeName = SanitizeFileName(Path.GetFileNameWithoutExtension(file.FileName));
            string storedFileName = DateTime.Now.ToString("yyyyMMddHHmmss") + "_" + safeName + ".pdf";
            string physicalPath = Path.Combine(folderPhysical, storedFileName);
            file.SaveAs(physicalPath);

            string relativePath = "Assets/Terms/" + storedFileName;

            using (var conn = OpenConnection())
            {
                if (setActive)
                {
                    using (var deact = new MySqlCommand("UPDATE library_terms SET is_active = 0", conn))
                        deact.ExecuteNonQuery();
                }

                using (var cmd = new MySqlCommand(@"INSERT INTO library_terms
                    (title, version_label, file_path, is_active, uploaded_by)
                    VALUES (@title, @ver, @path, @active, @by)", conn))
                {
                    cmd.Parameters.AddWithValue("@title", title.Trim());
                    cmd.Parameters.AddWithValue("@ver", versionLabel.Trim());
                    cmd.Parameters.AddWithValue("@path", relativePath);
                    cmd.Parameters.AddWithValue("@active", setActive ? 1 : 0);
                    cmd.Parameters.AddWithValue("@by", (object)CurrentUserId() ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            return ListTerms();
        }

        private object SetActiveTerms(HttpContext context)
        {
            int termsId;
            if (!int.TryParse(context.Request.Form["termsId"], out termsId)) throw new ArgumentException("A valid termsId is required.");

            using (var conn = OpenConnection())
            {
                using (var deact = new MySqlCommand("UPDATE library_terms SET is_active = 0", conn))
                    deact.ExecuteNonQuery();

                using (var act = new MySqlCommand("UPDATE library_terms SET is_active = 1 WHERE terms_id = @id", conn))
                {
                    act.Parameters.AddWithValue("@id", termsId);
                    act.ExecuteNonQuery();
                }
            }
            return ListTerms();
        }

        private object DeleteTerms(HttpContext context)
        {
            int termsId;
            if (!int.TryParse(context.Request.Form["termsId"], out termsId)) throw new ArgumentException("A valid termsId is required.");

            string filePath = null;
            using (var conn = OpenConnection())
            {
                using (var sel = new MySqlCommand("SELECT file_path FROM library_terms WHERE terms_id=@id", conn))
                {
                    sel.Parameters.AddWithValue("@id", termsId);
                    var result = sel.ExecuteScalar();
                    if (result != null) filePath = result.ToString();
                }

                using (var del = new MySqlCommand("DELETE FROM library_terms WHERE terms_id=@id", conn))
                {
                    del.Parameters.AddWithValue("@id", termsId);
                    del.ExecuteNonQuery();
                }
            }

            if (!string.IsNullOrWhiteSpace(filePath))
            {
                try
                {
                    string physical = context.Server.MapPath("~/" + filePath.TrimStart('/'));
                    if (File.Exists(physical)) File.Delete(physical);
                }
                catch { }
            }
            return ListTerms();
        }

        // ==========================================================================
        // HELPERS
        // ==========================================================================

        private static bool IsCallerAdmin()
        {
            try
            {
                string userId = spmst_lms_development.sessionHelper.UserID;
                if (string.IsNullOrEmpty(userId)) return false;
                string role = spmst_lms_development.sessionHelper.GetRoleDisplayName() ?? "";
                return role.Equals("admin", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static string CurrentUserId()
        {
            try { return spmst_lms_development.sessionHelper.UserID; }
            catch { return null; }
        }

        private static int? GetSingleRowId(string table, string idColumn)
        {
            using (var conn = OpenConnection())
            using (var cmd = new MySqlCommand("SELECT " + idColumn + " FROM " + table + " ORDER BY " + idColumn + " DESC LIMIT 1", conn))
            {
                var result = cmd.ExecuteScalar();
                return result == null ? (int?)null : Convert.ToInt32(result);
            }
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace(' ', '-');
            return name.Length > 60 ? name.Substring(0, 60) : name;
        }

        private static MySqlConnection OpenConnection()
        {
            var connStringSetting = ConfigurationManager.ConnectionStrings["LmsDb"];
            if (connStringSetting == null) throw new ConfigurationErrorsException("No connection string named 'LmsDb' was found.");
            var conn = new MySqlConnection(connStringSetting.ConnectionString);
            conn.Open();
            return conn;
        }

        private static string ReadString(System.Data.Common.DbDataReader reader, string col)
        {
            int idx = reader.GetOrdinal(col);
            return reader.IsDBNull(idx) ? string.Empty : reader.GetValue(idx).ToString();
        }

        private static int ReadInt(System.Data.Common.DbDataReader reader, string col)
        {
            int idx = reader.GetOrdinal(col);
            return reader.IsDBNull(idx) ? 0 : Convert.ToInt32(reader.GetValue(idx));
        }

        private static bool ReadBool(System.Data.Common.DbDataReader reader, string col)
        {
            int idx = reader.GetOrdinal(col);
            return !reader.IsDBNull(idx) && Convert.ToInt32(reader.GetValue(idx)) == 1;
        }

        private static string ReadDate(System.Data.Common.DbDataReader reader, string col)
        {
            int idx = reader.GetOrdinal(col);
            return reader.IsDBNull(idx) ? "" : Convert.ToDateTime(reader.GetValue(idx)).ToString("MMMM d, yyyy 'at' h:mm tt");
        }

        private static void WriteJson(HttpContext context, object payload)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            context.Response.Write(serializer.Serialize(payload));
        }
    }
}