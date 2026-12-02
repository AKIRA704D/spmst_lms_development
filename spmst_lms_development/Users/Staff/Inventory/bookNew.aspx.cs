using System;
using System.Configuration;
using MySql.Data.MySqlClient;
using System.Web.UI;
using System.Web.UI.WebControls;
using System.Text.RegularExpressions;
using System.Net;
using System.IO;
using System.Web.Script.Serialization;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Web;

namespace spmst_lms_development.Users.Staff.Inventory
{
    public partial class bookNew : System.Web.UI.Page
    {
        // --------------------------------------------------------------------
        // Connection + constants
        // --------------------------------------------------------------------
        private readonly string _connStr = ConfigurationManager.ConnectionStrings["LmsDb"].ConnectionString;
        private const string DefaultCoverRelative = "Assets/Covers/default-cover.jpg";

        // Static lock — used once per AppDomain when bootstrapping the Campuses lookup.
        private static readonly object CampusLock = new object();

        // ====================================================================
        // PAGE LIFECYCLE
        // ====================================================================

        protected void Page_Load(object sender, EventArgs e)
        {
            TryHandleLookupRequest();       // JSON endpoint for ISBN/ISSN lookups; ends the response itself
            EnsureCampusesTable();          // idempotent — creates + seeds the lookup
            if (!IsPostBack)
            {
                LoadDynamicDropdowns();
                SetDefaultValues();
            }
        }

        protected void Page_PreRender(object sender, EventArgs e)
        {
            // Book cover preview: a real cover when one is shown, otherwise the school logo (never a
            // broken image and never an empty frame). Assigned here because <%= %> is not evaluated
            // inside server-control attributes.
            if (imgCover == null) return;

            string logo = SchoolLogoUrl();
            bool showingLogo = IsPlaceholderCover(imgCover.ImageUrl);
            if (showingLogo) imgCover.ImageUrl = logo;
            else if (string.Equals(imgCover.ImageUrl, logo, StringComparison.OrdinalIgnoreCase)) showingLogo = true;

            imgCover.CssClass = showingLogo ? "cover-image is-logo" : "cover-image";
            imgCover.AlternateText = showingLogo ? "School logo (no book cover available)" : "Book cover";
            imgCover.Attributes["data-logo"] = logo;
            imgCover.Attributes["referrerpolicy"] = "no-referrer";
            imgCover.Attributes["onerror"] =
                "this.onerror=null;this.src=this.getAttribute('data-logo');this.classList.add('is-logo');this.alt='School logo (no book cover available)';";
        }

        // ====================================================================
        // CAMPUS LOOKUP BOOTSTRAP
        // ====================================================================

        private void EnsureCampusesTable()
        {
            if (Application["CampusesReady"] != null) return;
            lock (CampusLock)
            {
                if (Application["CampusesReady"] != null) return;
                try
                {
                    using (var conn = new MySqlConnection(_connStr))
                    {
                        conn.Open();

                        const string createSql = @"
                            CREATE TABLE IF NOT EXISTS Campuses (
                                campus_id   INT AUTO_INCREMENT PRIMARY KEY,
                                campus_name VARCHAR(100) NOT NULL,
                                created_at  TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                                UNIQUE KEY uk_campus_name (campus_name)
                            ) ENGINE=InnoDB";
                        using (var cmd = new MySqlCommand(createSql, conn)) cmd.ExecuteNonQuery();

                        // One-time migration — preserve campuses already on Item_Copies.
                        const string seedSql = @"
                            INSERT IGNORE INTO Campuses (campus_name)
                            SELECT DISTINCT campus FROM Item_Copies
                            WHERE campus IS NOT NULL AND campus <> ''";
                        using (var cmd = new MySqlCommand(seedSql, conn)) cmd.ExecuteNonQuery();

                        Application["CampusesReady"] = true;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("EnsureCampusesTable error: " + ex.Message);
                }
            }
        }

        // ====================================================================
        // DROPDOWN LOADING
        // ====================================================================

        private void SetDefaultValues()
        {
            if (ddlCampus.Items.Count > 1 && string.IsNullOrEmpty(ddlCampus.SelectedValue))
            {
                var preferred = ddlCampus.Items.FindByValue("Malita Campus");
                if (preferred != null)
                {
                    ddlCampus.ClearSelection();
                    preferred.Selected = true;
                }
                else
                {
                    ddlCampus.SelectedIndex = 1;   // first real option after "Choose option..."
                }
            }
            if (string.IsNullOrEmpty(txtSpecificLocation.Text))
                txtSpecificLocation.Text = "Circulation Desk";
        }

        private void LoadDynamicDropdowns()
        {
            using (MySqlConnection conn = new MySqlConnection(_connStr))
            {
                conn.Open();

                string querySec = "SELECT DISTINCT section FROM Library_Resources WHERE section IS NOT NULL AND section <> '' ORDER BY section";
                FillDropdown(ddlSection, querySec, conn);

                string queryBind = "SELECT DISTINCT binding_type FROM Item_Copies WHERE binding_type IS NOT NULL AND binding_type <> '' ORDER BY binding_type";
                FillDropdown(ddlBinding, queryBind, conn);

                // Campus: UNION of Item_Copies.campus and Campuses.campus_name so that
                // previously-saved book records stay compatible even if a campus was
                // never promoted to the lookup table.
                string queryCampus = @"
                    SELECT name FROM (
                        SELECT campus AS name FROM Item_Copies
                         WHERE campus IS NOT NULL AND campus <> ''
                        UNION
                        SELECT campus_name AS name FROM Campuses
                         WHERE campus_name IS NOT NULL AND campus_name <> ''
                    ) AS c
                    ORDER BY name";
                try
                {
                    FillDropdown(ddlCampus, queryCampus, conn);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Campus UNION error, using Item_Copies only: " + ex.Message);
                    string queryCampusFallback =
                        "SELECT DISTINCT campus FROM Item_Copies WHERE campus IS NOT NULL AND campus <> '' ORDER BY campus";
                    FillDropdown(ddlCampus, queryCampusFallback, conn);
                }
            }
        }

        private void FillDropdown(DropDownList ddl, string query, MySqlConnection conn)
        {
            ddl.Items.Clear();
            ddl.Items.Add(new ListItem("Choose option...", ""));
            using (MySqlCommand cmd = new MySqlCommand(query, conn))
            using (MySqlDataReader dr = cmd.ExecuteReader())
            {
                while (dr.Read())
                {
                    string val = dr[0].ToString();
                    ddl.Items.Add(new ListItem(val, val));
                }
            }
        }

        // ====================================================================
        // CAMPUS HELPERS
        // ====================================================================

        // Returns the first existing campus name (case/whitespace-insensitive) or "".
        private string FindExistingCampus(string name, MySqlConnection conn)
        {
            const string sql = @"
                SELECT name FROM (
                    SELECT campus_name AS name FROM Campuses
                     WHERE LOWER(TRIM(campus_name)) = LOWER(TRIM(@name))
                    UNION
                    SELECT campus AS name FROM Item_Copies
                     WHERE campus IS NOT NULL AND LOWER(TRIM(campus)) = LOWER(TRIM(@name))
                ) AS x
                LIMIT 1";
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@name", name);
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value ? "" : result.ToString();
            }
        }

        private void RebindCampusDropdown()
        {
            using (var conn = new MySqlConnection(_connStr))
            {
                conn.Open();
                string query = @"
                    SELECT name FROM (
                        SELECT campus AS name FROM Item_Copies
                         WHERE campus IS NOT NULL AND campus <> ''
                        UNION
                        SELECT campus_name AS name FROM Campuses
                         WHERE campus_name IS NOT NULL AND campus_name <> ''
                    ) AS c
                    ORDER BY name";
                FillDropdown(ddlCampus, query, conn);
            }
        }

        private void SelectCampusValue(string value)
        {
            if (string.IsNullOrEmpty(value) || ddlCampus.Items.Count == 0) return;
            var item = ddlCampus.Items.FindByValue(value);
            if (item != null)
            {
                ddlCampus.ClearSelection();
                item.Selected = true;
            }
        }

        // ====================================================================
        // CAMPUS ADD-NEW HANDLER
        // ====================================================================

        protected void BtnAddCampus_Click(object sender, EventArgs e)
        {
            string newCampus = (txtNewCampus.Text ?? "").Trim();

            if (string.IsNullOrEmpty(newCampus))
            {
                ShowSweetAlert("Input Required", "Please enter a campus name.", "warning");
                txtNewCampus.Focus();
                return;
            }
            if (newCampus.Length > 100)
            {
                ShowSweetAlert("Invalid Input", "Campus name must not exceed 100 characters.", "warning");
                txtNewCampus.Focus();
                return;
            }

            try
            {
                using (var conn = new MySqlConnection(_connStr))
                {
                    conn.Open();

                    string existingName = FindExistingCampus(newCampus, conn);
                    if (!string.IsNullOrEmpty(existingName))
                    {
                        // Promote to lookup so it survives a future Item_Copies cleanup.
                        const string promoteSql = "INSERT IGNORE INTO Campuses (campus_name) VALUES (@name)";
                        using (var promote = new MySqlCommand(promoteSql, conn))
                        {
                            promote.Parameters.AddWithValue("@name", existingName);
                            promote.ExecuteNonQuery();
                        }

                        RebindCampusDropdown();
                        SelectCampusValue(existingName);
                        txtNewCampus.Text = "";

                        ShowSweetAlert("Campus Already Exists",
                            $"'{existingName}' is already in the list. It has been selected for you.",
                            "info");
                        return;
                    }

                    const string insertSql = "INSERT INTO Campuses (campus_name) VALUES (@name)";
                    using (var cmd = new MySqlCommand(insertSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@name", newCampus);
                        cmd.ExecuteNonQuery();
                    }

                    RebindCampusDropdown();
                    SelectCampusValue(newCampus);
                    txtNewCampus.Text = "";

                    ShowSweetAlert("Success", $"Campus '{newCampus}' has been added and selected.", "success");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("BtnAddCampus_Click error: " + ex.Message);
                ShowSweetAlert("Error", "The campus could not be added. Please try again.", "error");
            }
        }

        // ====================================================================
        // SAFE DICTIONARY ACCESS
        // ====================================================================

        private string SafeGetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null) return "";
            object val;
            if (!dict.TryGetValue(key, out val) || val == null || val == DBNull.Value)
                return "";
            return val.ToString();
        }

        private string CleanIdentifier(string identifier)
        {
            return string.IsNullOrEmpty(identifier) ? "" : Regex.Replace(identifier.Trim(), @"[-\s]", "");
        }

        // ====================================================================
        // CHECK BUTTON HANDLER
        // ====================================================================

        protected void CheckExistingResource(object sender, EventArgs e)
        {
            string rawIsbn = txtISBN.Text.Trim();
            string rawIssn = txtISSN.Text.Trim();
            string cleanIsbn = CleanIdentifier(rawIsbn);
            string cleanIssn = CleanIdentifier(rawIssn);
            string title = txtTitle.Text.Trim();
            string author = txtAuthors.Text.Trim();

            ViewState["CleanISBN"] = cleanIsbn;
            ViewState["CleanISSN"] = cleanIssn;

            if (string.IsNullOrEmpty(cleanIsbn) && string.IsNullOrEmpty(cleanIssn) && string.IsNullOrEmpty(title))
            {
                ShowSweetAlert("No Identifier", "Please enter ISBN, ISSN, or Book Title to check.", "warning");
                return;
            }

            try
            {
                using (MySqlConnection conn = new MySqlConnection(_connStr))
                {
                    conn.Open();

                    // SELECT every column PopulateFormFromDictionary may read.
                    string query = @"SELECT resource_id, item_type, isbn, issn, call_number, dewey_decimal,
                                            genre, title, author, section, publisher, place_of_publication,
                                            series, edition, pub_year, copyright_year, pages_numeric,
                                            height_cm, width_cm, accompanying_material, description, cover_path
                                     FROM Library_Resources
                                     WHERE (isbn = @isbnRaw OR isbn = @isbnClean)
                                        OR (issn = @issnRaw OR issn = @issnClean)
                                        OR (title = @title AND (@author = '' OR author = @author))
                                     LIMIT 5";
                    var cmd = new MySqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@isbnRaw", rawIsbn);
                    cmd.Parameters.AddWithValue("@isbnClean", cleanIsbn);
                    cmd.Parameters.AddWithValue("@issnRaw", rawIssn);
                    cmd.Parameters.AddWithValue("@issnClean", cleanIssn);
                    cmd.Parameters.AddWithValue("@title", title);
                    cmd.Parameters.AddWithValue("@author", author);

                    var matches = new List<Dictionary<string, object>>();
                    using (var dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            var match = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                            for (int i = 0; i < dr.FieldCount; i++)
                                match[dr.GetName(i)] = dr.GetValue(i);
                            matches.Add(match);
                        }
                    }

                    if (matches.Count > 0)
                    {
                        var exactIsbnMatch = matches.FirstOrDefault(m =>
                            !string.IsNullOrEmpty(cleanIsbn) &&
                            (SafeGetString(m, "isbn") == rawIsbn || SafeGetString(m, "isbn") == cleanIsbn));

                        var exactIssnMatch = matches.FirstOrDefault(m =>
                            !string.IsNullOrEmpty(cleanIssn) &&
                            (SafeGetString(m, "issn") == rawIssn || SafeGetString(m, "issn") == cleanIssn));

                        var exactTitleAuthorMatch = matches.FirstOrDefault(m =>
                            SafeGetString(m, "title") == title &&
                            (string.IsNullOrEmpty(author) || SafeGetString(m, "author") == author));

                        var differentEditionMatches = matches.Where(m =>
                            SafeGetString(m, "title") == title &&
                            SafeGetString(m, "author") == author &&
                            SafeGetString(m, "isbn") != cleanIsbn &&
                            !string.IsNullOrEmpty(cleanIsbn)).ToList();

                        if (exactIsbnMatch != null || exactIssnMatch != null)
                        {
                            var matchRecord = exactIsbnMatch ?? exactIssnMatch;
                            PopulateFormFromDictionary(matchRecord);
                            ShowSweetAlert("Record Found",
                                $"An existing record was found with the same {(exactIsbnMatch != null ? "ISBN" : "ISSN")}. " +
                                "You can update the details or add a new copy.", "info");
                            return;
                        }
                        else if (differentEditionMatches.Count > 0)
                        {
                            var existingMatch = differentEditionMatches.First();
                            string existingIsbn = SafeGetString(existingMatch, "isbn");
                            string existingEdition = SafeGetString(existingMatch, "edition");
                            string existingPublisher = SafeGetString(existingMatch, "publisher");
                            string existingYear = SafeGetString(existingMatch, "pub_year");

                            string message = $"<b>⚠️ DIFFERENT EDITION/FORMAT DETECTED</b><br/><br/>" +
                                             $"A book with the same title and author already exists but with a different ISBN.<br/><br/>" +
                                             $"<b>📚 EXISTING RECORD:</b><br/>" +
                                             $"• ISBN: {(string.IsNullOrEmpty(existingIsbn) ? "N/A" : existingIsbn)}<br/>" +
                                             $"• Edition: {(string.IsNullOrEmpty(existingEdition) ? "Unknown Edition" : existingEdition)}<br/>" +
                                             $"• Publisher: {(string.IsNullOrEmpty(existingPublisher) ? "Unknown Publisher" : existingPublisher)}<br/>" +
                                             $"• Year: {(string.IsNullOrEmpty(existingYear) ? "Unknown Year" : existingYear)}<br/><br/>" +
                                             $"<b>📖 YOUR INPUT:</b><br/>• ISBN: {(string.IsNullOrEmpty(cleanIsbn) ? "Not provided" : cleanIsbn)}<br/><br/>" +
                                             $"<b>❓ WHAT WOULD YOU LIKE TO DO?</b><br/>" +
                                             $"• <b>Add as New Resource</b> - Create a separate record<br/>" +
                                             $"• <b>Update Existing</b> - Replace the existing record<br/>" +
                                             $"• <b>Cancel</b> - Review your input";

                            object ridVal;
                            if (existingMatch.TryGetValue("resource_id", out ridVal) && ridVal != null && ridVal != DBNull.Value)
                            {
                                Session["ExistingResourceId"] = Convert.ToInt32(ridVal);
                                Session["IsDifferentEdition"] = true;
                            }
                            ShowSweetAlertWithThreeOptions("Different Edition Detected", message, "question",
                                "Add as New Resource", "Update Existing", "Cancel");
                            return;
                        }
                        else if (exactTitleAuthorMatch == null && matches.Any(m => SafeGetString(m, "title") == title))
                        {
                            var titleMatch = matches.First(m => SafeGetString(m, "title") == title);
                            string existingAuthor = SafeGetString(titleMatch, "author");
                            string existingIsbn = SafeGetString(titleMatch, "isbn");
                            string message = $"<b>⚠️ TITLE CONFLICT DETECTED</b><br/><br/>" +
                                             $"A book with the same title but different author exists.<br/><br/>" +
                                             $"<b>EXISTING:</b> {title}<br/>" +
                                             $"Author: {(string.IsNullOrEmpty(existingAuthor) ? "Unknown Author" : existingAuthor)}, " +
                                             $"ISBN: {(string.IsNullOrEmpty(existingIsbn) ? "N/A" : existingIsbn)}<br/>" +
                                             $"<b>YOUR INPUT:</b> Author: {(string.IsNullOrEmpty(author) ? "Not provided" : author)}<br/><br/>" +
                                             $"Please choose an action:";

                            object ridVal2;
                            if (titleMatch.TryGetValue("resource_id", out ridVal2) && ridVal2 != null && ridVal2 != DBNull.Value)
                                Session["ExistingResourceId"] = Convert.ToInt32(ridVal2);

                            ShowSweetAlertWithThreeOptions("Title Conflict", message, "warning",
                                "Add as New Book", "Use Existing Record", "Cancel");
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("CheckExistingResource DB error: " + ex);
                ShowSweetAlert("Lookup Error",
                    "We could not check the local catalog right now. External lookup will still be attempted.", "warning");
            }

            // Nothing in the local catalogue: let the page's async lookup fill the form (no further postback).
            string lookupKind = "";
            bool issnButton = sender is Control && ((Control)sender).ID == "btnCheckISSN";
            if (issnButton && !string.IsNullOrEmpty(cleanIssn)) lookupKind = "issn";
            else if (!string.IsNullOrEmpty(cleanIsbn)) lookupKind = "isbn";
            else if (!string.IsNullOrEmpty(cleanIssn)) lookupKind = "issn";

            if (lookupKind.Length == 0)
            {
                ShowSweetAlert("No Existing Record", "No existing record found for that title. Enter an ISBN or ISSN to retrieve the details automatically, or continue manually.", "info");
                return;
            }
            ClientScript.RegisterStartupScript(GetType(), "lmsRunLookup",
                "document.addEventListener('DOMContentLoaded',function(){if(window.LmsBookLookup){window.LmsBookLookup.run('" + lookupKind + "',true);}});", true);
        }

        // ====================================================================
        // FORM POPULATION
        // ====================================================================

        private void PopulateFormFromDictionary(Dictionary<string, object> record)
        {
            if (record == null) return;

            txtItemType.Text = SafeGetString(record, "item_type");
            txtGenre.Text = SafeGetString(record, "genre");
            txtCallNumber.Text = SafeGetString(record, "call_number");
            txtDewey.Text = SafeGetString(record, "dewey_decimal");
            txtTitle.Text = SafeGetString(record, "title");
            txtAuthors.Text = SafeGetString(record, "author");
            txtPublisher.Text = SafeGetString(record, "publisher");
            txtPlace.Text = SafeGetString(record, "place_of_publication");
            txtSeries.Text = SafeGetString(record, "series");
            txtEdition.Text = SafeGetString(record, "edition");
            txtPubYear.Text = SafeGetString(record, "pub_year");
            txtCopyright.Text = SafeGetString(record, "copyright_year");
            txtPages.Text = SafeGetString(record, "pages_numeric");
            txtHeight.Text = SafeGetString(record, "height_cm");
            txtWidth.Text = SafeGetString(record, "width_cm");
            txtMaterial.Text = SafeGetString(record, "accompanying_material");
            txtDescription.Text = SafeGetString(record, "description");

            string recIsbn = SafeGetString(record, "isbn");
            string recIssn = SafeGetString(record, "issn");
            if (!string.IsNullOrEmpty(recIsbn)) txtISBN.Text = recIsbn;
            if (!string.IsNullOrEmpty(recIssn)) txtISSN.Text = recIssn;

            string coverPath = SafeGetString(record, "cover_path");
            if (!string.IsNullOrEmpty(coverPath))
            {
                string clean = coverPath.Replace("~/", "").TrimStart('/');
                ViewState["FetchedCoverPath"] = clean;                 // keeps the stored path on save (unchanged behaviour)
                imgCover.ImageUrl = CoverPreviewFor(clean);            // preview: real cover or school logo
            }
            else
            {
                ViewState["FetchedCoverPath"] = null;
                imgCover.ImageUrl = SchoolLogoUrl();
            }

            txtAccession.Text = "";
            txtAccession.Focus();
        }

        // ====================================================================
        // ISBN / ISSN METADATA LOOKUP ENDPOINT
        // Served by this page itself (GET + "X-Lms-Lookup: 1" header) so that no new
        // handler file or project entry is needed. Returns JSON, never HTML.
        // ====================================================================

        private const string LookupHeaderName = "X-Lms-Lookup";

        /// <summary>Called first in Page_Load. Returns normally for ordinary page requests.</summary>
        private void TryHandleLookupRequest()
        {
            if (!string.Equals(Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase)) return;
            if (Request.Headers[LookupHeaderName] != "1") return;

            int httpStatus = 200;
            Dictionary<string, object> payload;
            try
            {
                if (!sessionHelper.IsLoggedIn())
                {
                    httpStatus = 401;
                    payload = new Dictionary<string, object> { { "status", "auth" }, { "message", "Your session has expired. Please sign in again." } };
                }
                else if (sessionHelper.UserRole != sessionHelper.RoleAdmin && sessionHelper.UserRole != sessionHelper.RoleStaffC)
                {
                    httpStatus = 403;
                    payload = new Dictionary<string, object> { { "status", "auth" }, { "message", "You do not have permission to use this feature." } };
                }
                else
                {
                    payload = BuildLookupPayload(Request.QueryString["kind"], Request.QueryString["id"]);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Metadata lookup failed: " + ex);
                payload = new Dictionary<string, object> { { "status", "unavailable" }, { "message", "The lookup failed unexpectedly." } };
            }

            Response.Clear();
            Response.TrySkipIisCustomErrors = true;
            Response.StatusCode = httpStatus;
            Response.ContentType = "application/json";
            Response.ContentEncoding = Encoding.UTF8;
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            var ser = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
            Response.Write(ser.Serialize(payload));
            Response.End();     // stops the page lifecycle (and the master page) here
        }

        private Dictionary<string, object> BuildLookupPayload(string kindRaw, string idRaw)
        {
            string kind = (kindRaw ?? "").Trim().ToLowerInvariant();
            string id, message;
            string code = BookMeta.Validate(kind, idRaw, out id, out message);
            if (code != "ok")
                return new Dictionary<string, object> { { "status", code }, { "kind", kind }, { "message", message } };

            // 1) Already in the local catalogue? Then the existing record (Check button) is the source of truth.
            string existingTitle = FindLocalTitle(kind, id);
            if (existingTitle != null)
                return new Dictionary<string, object>
                {
                    { "status", "exists" }, { "kind", kind }, { "id", id }, { "existingTitle", existingTitle }
                };

            // 2) Cached result from a recent lookup (spares the external APIs).
            var cache = HttpRuntime.Cache;
            string metaKey = BookMeta.MetaCacheKey(kind, id);
            var cached = cache[metaKey] as Dictionary<string, object>;
            if (cached != null) return cached;

            // 3) External lookup.
            string googleKey = (ConfigurationManager.AppSettings["GoogleBooksApiKey"] ?? "").Trim();
            string mailto = (ConfigurationManager.AppSettings["MetadataContactEmail"] ?? "").Trim();
            BookMeta.LookupOutcome o = BookMeta.Lookup(kind, id, HttpGet, googleKey, mailto);

            var payload = new Dictionary<string, object>
            {
                { "status", o.Status }, { "kind", kind }, { "id", id },
                { "fields", o.Fields }, { "fieldSources", o.FieldSources },
                { "sources", o.Sources }, { "unavailableSources", o.UnavailableSources },
                { "missing", o.Missing }, { "notes", o.Notes }, { "rateLimited", o.RateLimited }
            };
            if (o.CoverUrl.Length > 0)
                payload["cover"] = new Dictionary<string, object> { { "url", o.CoverUrl }, { "source", o.CoverSource } };

            if (o.CoverUrl.Length > 0)
                cache.Insert(BookMeta.CoverCacheKey(kind, id), o.CoverUrl, null,
                    DateTime.UtcNow.AddHours(1), System.Web.Caching.Cache.NoSlidingExpiration);

            // Never cache outages; keep "not found" briefly in case a catalogue is updated.
            if (o.Status == "found" || o.Status == "partial")
                cache.Insert(metaKey, payload, null, DateTime.UtcNow.AddMinutes(30), System.Web.Caching.Cache.NoSlidingExpiration);
            else if (o.Status == "notfound" && o.UnavailableSources.Count == 0)
                cache.Insert(metaKey, payload, null, DateTime.UtcNow.AddMinutes(2), System.Web.Caching.Cache.NoSlidingExpiration);

            return payload;
        }

        /// <summary>Returns the title of a catalogued resource with the same ISBN (either form) / ISSN, or null.</summary>
        private string FindLocalTitle(string kind, string id)
        {
            try
            {
                using (var conn = new MySqlConnection(_connStr))
                {
                    conn.Open();
                    string sql;
                    var values = new List<string>();
                    if (kind == "isbn")
                    {
                        values = BookMeta.IsbnVariants(id);
                        sql = "SELECT title FROM Library_Resources WHERE UPPER(REPLACE(REPLACE(isbn,'-',''),' ','')) IN (@a,@b) LIMIT 1";
                    }
                    else
                    {
                        values.Add(id);
                        sql = "SELECT title FROM Library_Resources WHERE UPPER(REPLACE(REPLACE(issn,'-',''),' ','')) IN (@a,@b) LIMIT 1";
                    }
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@a", values[0]);
                        cmd.Parameters.AddWithValue("@b", values.Count > 1 ? values[1] : values[0]);
                        object r = cmd.ExecuteScalar();
                        if (r == null || r == DBNull.Value) return null;
                        string t = Convert.ToString(r);
                        return string.IsNullOrWhiteSpace(t) ? "(untitled)" : t;
                    }
                }
            }
            catch (Exception ex)
            {
                // A database hiccup must not block the lookup; the Save step re-checks duplicates anyway.
                System.Diagnostics.Debug.WriteLine("FindLocalTitle error: " + ex.Message);
                return null;
            }
        }

        /// <summary>HTTP GET used by the metadata engine. UTF-8, bounded timeout, status -> outcome.</summary>
        private static BookMeta.FetchResult HttpGet(string url, string accept)
        {
            try
            {
                using (WebClient client = new spmst_lms_development.Assets.Helper.TimeoutWebClient(BookMeta.ProviderTimeoutMs))
                {
                    client.Encoding = Encoding.UTF8;     // fallback when the response declares no charset
                    client.Headers[HttpRequestHeader.UserAgent] = BookMeta.UserAgent;
                    client.Headers[HttpRequestHeader.Accept] = accept;
                    string body = client.DownloadString(url);
                    return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.Ok, body);
                }
            }
            catch (WebException wex)
            {
                var resp = wex.Response as HttpWebResponse;
                if (resp != null)
                {
                    int code = (int)resp.StatusCode;
                    if (code == 429) return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.RateLimited, "");
                    if (code == 404 || code == 410) return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.NotFound, "");
                    if (code >= 400 && code < 500 && code != 408) return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.NotFound, "");
                }
                return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.Unavailable, "");
            }
            catch (Exception)
            {
                return BookMeta.FetchResult.Of(BookMeta.FetchOutcome.Unavailable, "");
            }
        }

        // ====================================================================
        // COVER PREVIEW HELPERS (school logo is a display fallback only)
        // ====================================================================

        private string SchoolLogoUrl()
        {
            try
            {
                string u = spmst_lms_development.Assets.Helper.BrandingService.SchoolUrl;
                if (!string.IsNullOrEmpty(u)) return u;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Logo lookup failed: " + ex.Message); }
            return ResolveUrl("~/" + spmst_lms_development.Assets.Helper.BrandingService.DefaultSchool);
        }

        private static bool IsPlaceholderCover(string url)
        {
            return string.IsNullOrWhiteSpace(url) || url.IndexOf("default-cover", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Cover for a saved record: the real image if it exists on disk, otherwise the school logo.</summary>
        private string CoverPreviewFor(string cleanRelativePath)
        {
            if (!string.IsNullOrEmpty(cleanRelativePath) && !IsPlaceholderCover(cleanRelativePath))
            {
                string resolved = spmst_lms_development.Assets.Helper.BookCoverHelper.ResolveRelative(cleanRelativePath);
                if (!IsPlaceholderCover(resolved)) return "~/" + resolved.Replace("~/", "").TrimStart('/');
            }
            return SchoolLogoUrl();
        }

        /// <summary>Cover found by the last ISBN/ISSN lookup for the identifier now in the form (downloaded only at save time).</summary>
        private string TryGetLookupCover(string isbn, string issn)
        {
            try
            {
                string kind = "", id = "", msg;
                string cleanIsbn;
                if (BookMeta.Validate("isbn", isbn, out cleanIsbn, out msg) == "ok") { kind = "isbn"; id = cleanIsbn; }
                else
                {
                    string cleanIssn;
                    if (BookMeta.Validate("issn", issn, out cleanIssn, out msg) == "ok") { kind = "issn"; id = cleanIssn; }
                }
                if (kind.Length == 0) return "";
                string url = HttpRuntime.Cache[BookMeta.CoverCacheKey(kind, id)] as string;
                if (!BookMeta.IsAllowedCoverUrl(url)) return "";
                string saved = DownloadAndSaveCover(url, isbn, issn);
                return string.Equals(saved, DefaultCoverRelative, StringComparison.OrdinalIgnoreCase) ? "" : saved;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("TryGetLookupCover error: " + ex.Message);
                return "";
            }
        }

        // <BookMetaBegin>
        // ====================================================================
        // BOOK METADATA ENGINE (ISBN / ISSN)  -- pure logic, no HttpContext / no DB
        // Providers are queried in parallel; every record is verified against the
        // identifier that was typed before any of its values are used.
        // ====================================================================
        public static class BookMeta
        {
            public const int ProviderTimeoutMs = 6000;
            public const int OverallTimeoutMs = 9500;
            public const string UserAgent = "SPAMAST-LMS/1.0 (library catalog; metadata lookup)";

            public const string SrcGoogle = "Google Books";
            public const string SrcOpenLib = "Open Library";
            public const string SrcLoc = "Library of Congress";
            public const string SrcCrossref = "Crossref";
            public const string SrcDoaj = "DOAJ";

            public enum FetchOutcome { Ok, NotFound, Unavailable, RateLimited }

            public sealed class FetchResult
            {
                public FetchOutcome Outcome;
                public string Body = "";
                public static FetchResult Of(FetchOutcome outcome, string body)
                {
                    return new FetchResult { Outcome = outcome, Body = body ?? "" };
                }
            }

            public delegate FetchResult Fetcher(string url, string accept);

            public sealed class SourceMeta
            {
                public string Source = "";
                public bool Reachable;      // the service answered (record found OR definitively not found)
                public bool RateLimited;
                public bool Matched;        // a record that matches the typed identifier was found
                public string CoverUrl = "";
                public Dictionary<string, string> F = new Dictionary<string, string>(StringComparer.Ordinal);

                public void Set(string key, string value)
                {
                    string v = Finish(key, value);
                    if (v.Length == 0 || F.ContainsKey(key)) return;
                    F[key] = v;
                }
            }

            public sealed class LookupOutcome
            {
                public string Status = "notfound";   // found | partial | notfound | unavailable
                public bool RateLimited;
                public Dictionary<string, string> Fields = new Dictionary<string, string>();
                public Dictionary<string, string> FieldSources = new Dictionary<string, string>();
                public List<string> Sources = new List<string>();
                public List<string> UnavailableSources = new List<string>();
                public List<string> Missing = new List<string>();
                public List<string> Notes = new List<string>();
                public string CoverUrl = "";
                public string CoverSource = "";
            }

            public static readonly string[] FieldKeys =
            {
                "title", "authors", "volume", "issue", "series", "publisher", "place", "edition", "pubYear",
                "copyright", "pages", "height", "width", "material", "description", "genre", "itemType",
                "callNumber", "dewey"
            };

            private static readonly Dictionary<string, int> MaxLen = new Dictionary<string, int>
            {
                {"title", 255}, {"authors", 255}, {"volume", 50}, {"issue", 50}, {"series", 255}, {"publisher", 255},
                {"place", 255}, {"edition", 100}, {"material", 255}, {"genre", 255}, {"itemType", 50},
                {"callNumber", 100}, {"dewey", 30}, {"description", 4000}
            };

            // ----------------------------------------------------------------
            // Field priority (earlier = more trusted for that field)
            // ----------------------------------------------------------------
            private static readonly string[] BookSources = { SrcGoogle, SrcOpenLib, SrcLoc, SrcCrossref };

            private static readonly Dictionary<string, string[]> IsbnPriority = new Dictionary<string, string[]>
            {
                {"title", BookSources}, {"authors", BookSources},
                {"volume", new[] {SrcLoc, SrcOpenLib, SrcCrossref}},
                {"issue", new[] {SrcCrossref}},
                {"series", new[] {SrcLoc, SrcOpenLib, SrcCrossref}},
                {"publisher", BookSources},
                {"place", new[] {SrcLoc, SrcOpenLib, SrcCrossref}},
                {"edition", new[] {SrcLoc, SrcOpenLib, SrcCrossref}},
                {"pubYear", new[] {SrcGoogle, SrcLoc, SrcOpenLib, SrcCrossref}},
                {"copyright", new[] {SrcLoc}},
                {"pages", new[] {SrcGoogle, SrcOpenLib, SrcLoc}},
                {"height", new[] {SrcGoogle, SrcLoc}},
                {"width", new[] {SrcGoogle}},
                {"material", new[] {SrcLoc}},
                {"description", new[] {SrcGoogle, SrcOpenLib, SrcCrossref}},
                {"genre", new[] {SrcGoogle, SrcOpenLib, SrcCrossref}},
                {"itemType", new[] {SrcCrossref, SrcGoogle, SrcOpenLib}},
                {"callNumber", new[] {SrcLoc, SrcOpenLib}},
                {"dewey", new[] {SrcLoc, SrcOpenLib}}
            };

            private static readonly Dictionary<string, string[]> IssnPriority = new Dictionary<string, string[]>
            {
                {"title", new[] {SrcCrossref, SrcDoaj, SrcLoc}},
                {"publisher", new[] {SrcCrossref, SrcDoaj, SrcLoc}},
                {"place", new[] {SrcLoc}},
                {"genre", new[] {SrcCrossref, SrcDoaj}},
                {"itemType", new[] {SrcCrossref, SrcDoaj}},
                {"callNumber", new[] {SrcLoc}},
                {"dewey", new[] {SrcLoc}}
            };

            // ----------------------------------------------------------------
            // IDENTIFIERS
            // ----------------------------------------------------------------

            /// <summary>Strips "ISBN"/"ISSN" prefixes, spaces and hyphens; keeps digits and X.</summary>
            public static string CleanId(string raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return "";
                string s = Regex.Replace(raw.Trim(), @"^(?:isbn(?:-?1[03])?|e?-?issn|p-?issn)\s*[:#]?\s*", "", RegexOptions.IgnoreCase);
                var sb = new StringBuilder();
                foreach (char c in s)
                    if ((c >= '0' && c <= '9') || c == 'X' || c == 'x') sb.Append(char.ToUpperInvariant(c));
                return sb.ToString();
            }

            public static bool IsValidIsbn10(string s)
            {
                if (s == null || !Regex.IsMatch(s, @"^\d{9}[\dX]$")) return false;
                int sum = 0;
                for (int i = 0; i < 10; i++)
                {
                    int d = s[i] == 'X' ? 10 : s[i] - '0';
                    sum += d * (10 - i);
                }
                return sum % 11 == 0;
            }

            public static bool IsValidIsbn13(string s)
            {
                if (s == null || !Regex.IsMatch(s, @"^97[89]\d{10}$")) return false;
                int sum = 0;
                for (int i = 0; i < 12; i++) sum += (s[i] - '0') * (i % 2 == 0 ? 1 : 3);
                return (10 - sum % 10) % 10 == s[12] - '0';
            }

            public static bool IsValidIssn(string s)
            {
                if (s == null || !Regex.IsMatch(s, @"^\d{7}[\dX]$")) return false;
                int sum = 0;
                for (int i = 0; i < 7; i++) sum += (s[i] - '0') * (8 - i);
                int check = (11 - sum % 11) % 11;
                char expected = check == 10 ? 'X' : (char)('0' + check);
                return s[7] == expected;
            }

            public static string Isbn10To13(string isbn10)
            {
                if (!IsValidIsbn10(isbn10)) return "";
                string core = "978" + isbn10.Substring(0, 9);
                int sum = 0;
                for (int i = 0; i < 12; i++) sum += (core[i] - '0') * (i % 2 == 0 ? 1 : 3);
                return core + (char)('0' + (10 - sum % 10) % 10);
            }

            public static string Isbn13To10(string isbn13)
            {
                if (!IsValidIsbn13(isbn13) || !isbn13.StartsWith("978", StringComparison.Ordinal)) return "";
                string core = isbn13.Substring(3, 9);
                int sum = 0;
                for (int i = 0; i < 9; i++) sum += (core[i] - '0') * (10 - i);
                int check = (11 - sum % 11) % 11;
                return core + (check == 10 ? 'X' : (char)('0' + check));
            }

            /// <summary>All equivalent forms of a valid ISBN (the entered form first).</summary>
            public static List<string> IsbnVariants(string isbn)
            {
                var list = new List<string>();
                if (string.IsNullOrEmpty(isbn)) return list;
                list.Add(isbn);
                string other = isbn.Length == 10 ? Isbn10To13(isbn) : Isbn13To10(isbn);
                if (!string.IsNullOrEmpty(other)) list.Add(other);
                return list;
            }

            public static string HyphenateIssn(string issn)
            {
                return issn != null && issn.Length == 8 ? issn.Substring(0, 4) + "-" + issn.Substring(4) : issn ?? "";
            }

            /// <summary>
            /// Validates the typed identifier for the given kind ("isbn" | "issn").
            /// code: ok | invalid | wrongfield. An ISSN is never treated as an ISBN or vice-versa.
            /// </summary>
            public static string Validate(string kind, string raw, out string normalized, out string message)
            {
                normalized = CleanId(raw);
                message = "";
                if (kind != "isbn" && kind != "issn") { message = "Unknown identifier type."; return "invalid"; }
                if (normalized.Length == 0) { message = "Enter an " + kind.ToUpperInvariant() + "."; return "invalid"; }

                if (kind == "isbn")
                {
                    if (normalized.Length == 10) { if (IsValidIsbn10(normalized)) return "ok"; message = "Invalid ISBN-10: the check digit does not match. Please re-check the number."; return "invalid"; }
                    if (normalized.Length == 13) { if (IsValidIsbn13(normalized)) return "ok"; message = "Invalid ISBN-13: the check digit does not match. Please re-check the number."; return "invalid"; }
                    if (normalized.Length == 8 && IsValidIssn(normalized)) { message = "That looks like an ISSN, not an ISBN. Please enter it in the ISSN field."; return "wrongfield"; }
                    message = "An ISBN must have 10 or 13 digits.";
                    return "invalid";
                }

                if (normalized.Length == 8) { if (IsValidIssn(normalized)) return "ok"; message = "Invalid ISSN: the check digit does not match. Please re-check the number."; return "invalid"; }
                if ((normalized.Length == 10 && IsValidIsbn10(normalized)) || (normalized.Length == 13 && IsValidIsbn13(normalized)))
                { message = "That looks like an ISBN, not an ISSN. Please enter it in the ISBN field."; return "wrongfield"; }
                message = "An ISSN must have 8 characters (e.g. 1234-5678).";
                return "invalid";
            }

            // ----------------------------------------------------------------
            // TEXT CLEANING + FIELD VALIDATION
            // ----------------------------------------------------------------

            public static string Clean(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                s = Regex.Replace(s, "<[^>]*>", " ");
                s = WebUtility.HtmlDecode(s);
                s = Regex.Replace(s, @"[\u0000-\u001F\u007F]+", " ");
                s = Regex.Replace(s, @"\s+", " ").Trim();
                return s;
            }

            public static string CleanMultiline(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                s = Regex.Replace(s, @"<\s*br\s*/?\s*>|</\s*p\s*>|</\s*li\s*>|</\s*div\s*>", "\n", RegexOptions.IgnoreCase);
                s = Regex.Replace(s, "<[^>]*>", " ");
                s = WebUtility.HtmlDecode(s);
                s = Regex.Replace(s, @"[\u0000-\u0009\u000B-\u001F\u007F]+", " ");
                s = Regex.Replace(s, @"[ \t]+", " ");
                s = Regex.Replace(s, @"\s*\n\s*", "\n").Trim();
                return s;
            }

            private static string TrimPunct(string s)
            {
                if (s == null) return "";
                return s.Trim().TrimEnd(' ', '/', ':', ';', ',').Trim();
            }

            public static string YearOf(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                Match m = Regex.Match(s, @"(?<!\d)(1[0-9]{3}|20[0-9]{2})(?!\d)");
                if (!m.Success) return "";
                int y;
                if (!int.TryParse(m.Value, NumberStyles.None, CultureInfo.InvariantCulture, out y)) return "";
                return y <= DateTime.UtcNow.Year + 1 ? m.Value : "";
            }

            public static string SanitizeDewey(string raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return "";
                string s = raw.Trim().Replace("/", "").Replace("'", "").Replace(" ", "").Trim('[', ']', '(', ')');
                Match m = Regex.Match(s, @"^(\d{3}(?:\.\d{1,12})?)$");
                return m.Success ? m.Value : "";
            }

            public static string SanitizeCallNumber(string raw)
            {
                string s = Clean(raw);
                if (s.Length == 0) return "";
                return Regex.IsMatch(s, @"^[A-Z]{1,3}\s?\d{1,4}(\.\d+)?") ? s : "";
            }

            public static string PagesFromText(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                Match m = Regex.Match(s, @"(?<![\d.])(\d{1,5})\s*(?:pp?\b|pages\b)", RegexOptions.IgnoreCase);
                return m.Success ? m.Groups[1].Value : "";
            }

            public static string HeightCmFromText(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                Match m = Regex.Match(s, @"(\d{1,3}(?:\.\d+)?)\s*cm\b", RegexOptions.IgnoreCase);
                return m.Success ? m.Groups[1].Value : "";
            }

            private static string Finish(string key, string value)
            {
                string v = key == "description" ? CleanMultiline(value) : Clean(value);
                if (v.Length == 0) return "";
                switch (key)
                {
                    case "pubYear":
                    case "copyright":
                        return YearOf(v);
                    case "pages":
                        {
                            Match m = Regex.Match(v, @"^\d{1,5}$");
                            int n;
                            return m.Success && int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0 ? n.ToString(CultureInfo.InvariantCulture) : "";
                        }
                    case "height":
                    case "width":
                        {
                            decimal d;
                            string num = Regex.Match(v, @"\d+(?:\.\d+)?").Value;
                            if (!decimal.TryParse(num, NumberStyles.Number, CultureInfo.InvariantCulture, out d) || d <= 0 || d > 200) return "";
                            return d.ToString("0.##", CultureInfo.InvariantCulture);
                        }
                    case "dewey":
                        return SanitizeDewey(v);
                    case "callNumber":
                        return Truncate(key, SanitizeCallNumber(v));
                    case "authors":
                        return v.Length <= 255 ? v : CutAtComma(v, 255);
                    case "volume":
                    case "issue":
                        return Truncate(key, v);
                    default:
                        return Truncate(key, TrimPunct(v));
                }
            }

            private static string Truncate(string key, string v)
            {
                int max;
                if (!MaxLen.TryGetValue(key, out max)) max = 255;
                if (v.Length <= max) return v;
                return v.Substring(0, max).TrimEnd();
            }

            private static string CutAtComma(string v, int max)
            {
                if (v.Length <= max) return v;
                int cut = v.LastIndexOf(", ", max, StringComparison.Ordinal);
                return cut > 0 ? v.Substring(0, cut) : v.Substring(0, max);
            }

            public static string JoinAuthors(IEnumerable<string> names)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var list = new List<string>();
                foreach (string raw in names)
                {
                    string n = Clean(raw);
                    if (n.Length > 0 && seen.Add(n)) list.Add(n);
                }
                return string.Join(", ", list);
            }

            /// <summary>"Rowling, J. K., 1965-" -> "J. K. Rowling" (used for catalogued personal names only).</summary>
            public static string InvertName(string raw)
            {
                string n = Clean(raw);
                n = Regex.Replace(n, @",?\s*\(?\d{4}\s*-\s*(\d{4})?\)?\.?$", "");
                n = n.Trim().TrimEnd(',', ';', ' ');
                int c = n.IndexOf(',');
                if (c > 0 && n.IndexOf(',', c + 1) < 0)
                {
                    string last = n.Substring(0, c).Trim();
                    string first = n.Substring(c + 1).Trim();
                    if (first.Length > 0 && last.Length > 0) n = first + " " + last;
                }
                return n;
            }

            /// <summary>"Lecture notes in CS ; v. 12" -> series "Lecture notes in CS", volume "Vol. 12". Other numbering stays in the series text.</summary>
            public static void ParseSeries(string statement, out string series, out string volume)
            {
                series = ""; volume = "";
                string s = Clean(statement).TrimEnd(' ', ';', ':', ',', '/').Trim();
                if (s.Length == 0) return;
                int semi = s.LastIndexOf(';');
                if (semi > 0)
                {
                    string head = s.Substring(0, semi).Trim();
                    string tail = s.Substring(semi + 1).Trim();
                    Match m = Regex.Match(tail, @"^(?:v\.?|vol\.?|volume)\s*(\d+[A-Za-z]?(?:\s*-\s*\d+)?)$", RegexOptions.IgnoreCase);
                    if (head.Length > 0 && m.Success)
                    {
                        series = head;
                        volume = "Vol. " + m.Groups[1].Value.Replace(" ", "");
                        return;
                    }
                }
                series = s;
            }

            public static bool IsAllowedCoverUrl(string url)
            {
                Uri u;
                if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
                if (u.Scheme != Uri.UriSchemeHttps) return false;
                string h = u.Host.ToLowerInvariant();
                return h == "books.google.com" || h == "covers.openlibrary.org" || h == "archive.org" ||
                       h.EndsWith(".archive.org", StringComparison.Ordinal) || h.EndsWith(".googleusercontent.com", StringComparison.Ordinal) ||
                       h == "books.googleusercontent.com";
            }

            private static string NormalizeCoverUrl(string url)
            {
                if (string.IsNullOrWhiteSpace(url)) return "";
                string u = url.Trim();
                if (u.StartsWith("//", StringComparison.Ordinal)) u = "https:" + u;
                if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u.Substring(7);
                u = u.Replace("&edge=curl", "").Replace("&amp;", "&");
                return IsAllowedCoverUrl(u) ? u : "";
            }

            // ----------------------------------------------------------------
            // TINY JSON HELPERS (JavaScriptSerializer.DeserializeObject graph)
            // ----------------------------------------------------------------
            private static object ParseJson(string json)
            {
                try
                {
                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 8 * 1024 * 1024;
                    return ser.DeserializeObject(json);
                }
                catch (Exception) { return null; }
            }

            private static object Get(object o, string key)
            {
                var d = o as Dictionary<string, object>;
                object v;
                return d != null && d.TryGetValue(key, out v) ? v : null;
            }

            private static object Path(object o, params string[] keys)
            {
                foreach (string k in keys) { o = Get(o, k); if (o == null) return null; }
                return o;
            }

            private static List<object> L(object o)
            {
                var res = new List<object>();
                if (o == null || o is string || o is Dictionary<string, object>) return res;
                var en = o as System.Collections.IEnumerable;
                if (en == null) return res;
                foreach (object x in en) res.Add(x);
                return res;
            }

            private static string S(object o)
            {
                if (o == null) return "";
                string s = o as string;
                if (s != null) return s;
                var f = o as IFormattable;
                return f != null ? f.ToString(null, CultureInfo.InvariantCulture) : Convert.ToString(o, CultureInfo.InvariantCulture) ?? "";
            }

            private static string FirstString(object listOrString)
            {
                string s = listOrString as string;
                if (s != null) return s;
                foreach (object x in L(listOrString)) { string v = S(x); if (!string.IsNullOrWhiteSpace(v)) return v; }
                return "";
            }

            private static string DescriptionOf(object d)
            {
                string s = d as string;
                if (s != null) return s;
                return S(Get(d, "value"));
            }

            private static string FirstNStrings(IEnumerable<object> items, int n)
            {
                var names = new List<string>();
                foreach (object o in items)
                {
                    string v = Clean(S(o));
                    if (v.Length > 0 && !names.Contains(v, StringComparer.OrdinalIgnoreCase)) names.Add(v);
                    if (names.Count >= n) break;
                }
                return string.Join(", ", names);
            }

            private static FetchResult GetSafe(Fetcher fetch, string url, string accept)
            {
                try { return fetch(url, accept) ?? FetchResult.Of(FetchOutcome.Unavailable, ""); }
                catch (Exception) { return FetchResult.Of(FetchOutcome.Unavailable, ""); }
            }

            /// <summary>Records reachability; returns true when a body is available to parse.</summary>
            private static bool Begin(SourceMeta sm, FetchResult fr)
            {
                if (fr.Outcome == FetchOutcome.Ok) { sm.Reachable = true; return true; }
                if (fr.Outcome == FetchOutcome.NotFound) { sm.Reachable = true; return false; }
                if (fr.Outcome == FetchOutcome.RateLimited) sm.RateLimited = true;
                return false;
            }

            private static string DatePartsYear(object dateObj)
            {
                object parts = Get(dateObj, "date-parts");
                foreach (object row in L(parts))
                    foreach (object first in L(row)) { string y = YearOf(S(first)); if (y.Length > 0) return y; else break; }
                return "";
            }

            private static bool IdMatches(string candidate, List<string> variants)
            {
                string c = CleanId(candidate);
                return c.Length > 0 && variants.Contains(c);
            }

            private static bool AnyIdMatches(IEnumerable<object> candidates, List<string> variants)
            {
                foreach (object o in candidates) if (IdMatches(S(o), variants)) return true;
                return false;
            }

            // ----------------------------------------------------------------
            // PROVIDER: GOOGLE BOOKS  (ISBN)
            // ----------------------------------------------------------------
            public static SourceMeta Google(string isbn, Fetcher fetch, string apiKey)
            {
                var sm = new SourceMeta { Source = SrcGoogle };
                var variants = IsbnVariants(isbn);
                string url = "https://www.googleapis.com/books/v1/volumes?q=isbn:" + isbn + "&maxResults=5" +
                             (string.IsNullOrEmpty(apiKey) ? "" : "&key=" + Uri.EscapeDataString(apiKey));
                FetchResult fr = GetSafe(fetch, url, "application/json");
                if (!Begin(sm, fr)) return sm;
                object root = ParseJson(fr.Body);
                if (root == null) { sm.Reachable = false; return sm; }

                foreach (object item in L(Get(root, "items")))
                {
                    object vi = Get(item, "volumeInfo");
                    if (vi == null) continue;
                    // Only a volume that carries the typed ISBN (either form) may be used.
                    var ids = new List<string>();
                    foreach (object id in L(Get(vi, "industryIdentifiers")))
                    {
                        string t = S(Get(id, "type"));
                        if (t == "ISBN_10" || t == "ISBN_13") ids.Add(S(Get(id, "identifier")));
                    }
                    if (!AnyIdMatches(ids.Cast<object>(), variants)) continue;

                    string title = Clean(S(Get(vi, "title")));
                    string sub = Clean(S(Get(vi, "subtitle")));
                    if (title.Length == 0) continue;
                    sm.Set("title", sub.Length > 0 ? title + ": " + sub : title);

                    var authors = new List<string>();
                    foreach (object a in L(Get(vi, "authors"))) authors.Add(S(a));
                    sm.Set("authors", JoinAuthors(authors));
                    sm.Set("publisher", S(Get(vi, "publisher")));
                    sm.Set("pubYear", YearOf(S(Get(vi, "publishedDate"))));
                    sm.Set("description", S(Get(vi, "description")));
                    sm.Set("pages", S(Get(vi, "pageCount")));
                    sm.Set("genre", FirstNStrings(L(Get(vi, "categories")), 3));

                    string pt = S(Get(vi, "printType")).ToUpperInvariant();
                    if (pt == "BOOK") sm.Set("itemType", "Book");
                    else if (pt == "MAGAZINE") sm.Set("itemType", "Magazine");

                    // Dimensions are only used when they are explicitly in centimetres.
                    string h = S(Path(vi, "dimensions", "height"));
                    string w = S(Path(vi, "dimensions", "width"));
                    if (h.IndexOf("cm", StringComparison.OrdinalIgnoreCase) >= 0) sm.Set("height", HeightCmFromText(h));
                    if (w.IndexOf("cm", StringComparison.OrdinalIgnoreCase) >= 0) sm.Set("width", HeightCmFromText(w));

                    object links = Get(vi, "imageLinks");
                    foreach (string size in new[] { "extraLarge", "large", "medium", "small", "thumbnail", "smallThumbnail" })
                    {
                        string c = NormalizeCoverUrl(S(Get(links, size)));
                        if (c.Length > 0) { sm.CoverUrl = c; break; }
                    }
                    sm.Matched = true;
                    break;
                }
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: OPEN LIBRARY - "data" API (authors, places, classifications, cover)
            // ----------------------------------------------------------------
            public static SourceMeta OpenLibraryData(string isbn, Fetcher fetch)
            {
                var sm = new SourceMeta { Source = SrcOpenLib };
                var variants = IsbnVariants(isbn);
                FetchResult fr = GetSafe(fetch, "https://openlibrary.org/api/books?bibkeys=ISBN:" + isbn + "&format=json&jscmd=data", "application/json");
                if (!Begin(sm, fr)) return sm;
                object root = ParseJson(fr.Body);
                if (root == null) { sm.Reachable = false; return sm; }
                object e = Get(root, "ISBN:" + isbn);
                if (e == null) return sm;

                // If the record lists ISBNs, the typed one must be among them.
                var listed = new List<object>();
                listed.AddRange(L(Path(e, "identifiers", "isbn_10")));
                listed.AddRange(L(Path(e, "identifiers", "isbn_13")));
                if (listed.Count > 0 && !AnyIdMatches(listed, variants)) return sm;

                string title = Clean(S(Get(e, "title")));
                if (title.Length == 0) return sm;
                string sub = Clean(S(Get(e, "subtitle")));
                sm.Set("title", sub.Length > 0 ? title + ": " + sub : title);

                var authors = new List<string>();
                foreach (object a in L(Get(e, "authors"))) authors.Add(S(Get(a, "name")));
                sm.Set("authors", JoinAuthors(authors));

                foreach (object p in L(Get(e, "publishers"))) { sm.Set("publisher", S(Get(p, "name"))); if (sm.F.ContainsKey("publisher")) break; }
                foreach (object p in L(Get(e, "publish_places"))) { sm.Set("place", S(Get(p, "name"))); if (sm.F.ContainsKey("place")) break; }
                sm.Set("pubYear", YearOf(S(Get(e, "publish_date"))));
                sm.Set("pages", S(Get(e, "number_of_pages")));
                if (!sm.F.ContainsKey("pages")) sm.Set("pages", PagesFromText(S(Get(e, "pagination"))));
                sm.Set("description", DescriptionOf(Get(e, "description")));

                foreach (string d in L(Path(e, "classifications", "dewey_decimal_class")).Select(S)) { sm.Set("dewey", d); if (sm.F.ContainsKey("dewey")) break; }
                foreach (string c in L(Path(e, "classifications", "lc_classifications")).Select(S)) { sm.Set("callNumber", c); if (sm.F.ContainsKey("callNumber")) break; }

                var subj = new List<object>();
                foreach (object s in L(Get(e, "subjects"))) subj.Add(Get(s, "name"));
                sm.Set("genre", FirstNStrings(subj, 3));
                sm.Set("itemType", "Book");

                object cover = Get(e, "cover");
                foreach (string size in new[] { "large", "medium", "small" })
                {
                    string c = NormalizeCoverUrl(S(Get(cover, size)));
                    if (c.Length > 0) { sm.CoverUrl = c; break; }
                }
                sm.Matched = sm.F.Count > 0;
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: OPEN LIBRARY - edition record (series, edition name, LCC/DDC)
            // ----------------------------------------------------------------
            public static SourceMeta OpenLibraryEdition(string isbn, Fetcher fetch)
            {
                var sm = new SourceMeta { Source = SrcOpenLib };
                var variants = IsbnVariants(isbn);
                FetchResult fr = GetSafe(fetch, "https://openlibrary.org/isbn/" + isbn + ".json", "application/json");
                if (!Begin(sm, fr)) return sm;
                object e = ParseJson(fr.Body);
                if (e == null) { sm.Reachable = false; return sm; }
                if (!(e is Dictionary<string, object>)) return sm;

                var listed = new List<object>();
                listed.AddRange(L(Get(e, "isbn_10")));
                listed.AddRange(L(Get(e, "isbn_13")));
                if (listed.Count > 0 && !AnyIdMatches(listed, variants)) return sm;

                string title = Clean(S(Get(e, "title")));
                if (title.Length == 0) return sm;
                string sub = Clean(S(Get(e, "subtitle")));
                sm.Set("title", sub.Length > 0 ? title + ": " + sub : title);

                foreach (object s in L(Get(e, "series")))
                {
                    string series, volume;
                    ParseSeries(S(s), out series, out volume);
                    if (series.Length > 0) { sm.Set("series", series); sm.Set("volume", volume); break; }
                }
                sm.Set("edition", S(Get(e, "edition_name")));
                foreach (object p in L(Get(e, "publishers"))) { sm.Set("publisher", S(p)); if (sm.F.ContainsKey("publisher")) break; }
                foreach (object p in L(Get(e, "publish_places"))) { sm.Set("place", S(p)); if (sm.F.ContainsKey("place")) break; }
                sm.Set("pubYear", YearOf(S(Get(e, "publish_date"))));
                sm.Set("pages", S(Get(e, "number_of_pages")));
                if (!sm.F.ContainsKey("pages")) sm.Set("pages", PagesFromText(S(Get(e, "pagination"))));
                sm.Set("description", DescriptionOf(Get(e, "description")));
                foreach (string d in L(Get(e, "dewey_decimal_class")).Select(S)) { sm.Set("dewey", d); if (sm.F.ContainsKey("dewey")) break; }
                foreach (string c in L(Get(e, "lc_classifications")).Select(S)) { sm.Set("callNumber", c); if (sm.F.ContainsKey("callNumber")) break; }
                foreach (string d in L(Path(e, "classifications", "dewey_decimal_class")).Select(S)) { sm.Set("dewey", d); if (sm.F.ContainsKey("dewey")) break; }
                foreach (string c in L(Path(e, "classifications", "lc_classifications")).Select(S)) { sm.Set("callNumber", c); if (sm.F.ContainsKey("callNumber")) break; }
                foreach (object cid in L(Get(e, "covers")))
                {
                    long id;
                    if (long.TryParse(S(cid), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && id > 0)
                    { sm.CoverUrl = "https://covers.openlibrary.org/b/id/" + id.ToString(CultureInfo.InvariantCulture) + "-L.jpg"; break; }
                }
                sm.Matched = sm.F.Count > 0;
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: LIBRARY OF CONGRESS (SRU, MODS)  -- cataloguing-grade data
            // ----------------------------------------------------------------
            public static SourceMeta LibraryOfCongress(string kind, string id, Fetcher fetch)
            {
                var sm = new SourceMeta { Source = SrcLoc };
                bool serial = kind == "issn";
                var variants = serial ? new List<string> { id } : IsbnVariants(id);
                string cql = serial ? "bath.issn=" + HyphenateIssn(id)
                                    : string.Join(" or ", variants.Select(v => "bath.isbn=" + v));
                string url = "https://lx2.loc.gov/sru/lcdb?version=1.1&operation=searchRetrieve&maximumRecords=1&recordSchema=mods&query=" + Uri.EscapeDataString(cql);
                FetchResult fr = GetSafe(fetch, url, "application/xml");
                if (!Begin(sm, fr)) return sm;

                XDocument doc;
                try
                {
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                    using (var sr = new System.IO.StringReader(fr.Body))
                    using (XmlReader xr = XmlReader.Create(sr, settings)) doc = XDocument.Load(xr);
                }
                catch (Exception) { sm.Reachable = false; return sm; }

                XElement mods = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == "mods");
                if (mods == null) return sm;   // numberOfRecords = 0 or a diagnostic

                Func<XElement, string, IEnumerable<XElement>> kids = (p, n) => p.Elements().Where(x => x.Name.LocalName == n);
                Func<XElement, string, string, bool> attr = (x, a, v) => string.Equals((string)x.Attribute(a), v, StringComparison.OrdinalIgnoreCase);

                // The record must carry the typed identifier.
                var idents = kids(mods, "identifier").Where(x => attr(x, "type", serial ? "issn" : "isbn")).Select(x => (object)x.Value).ToList();
                if (idents.Count > 0 && !AnyIdMatches(idents, variants)) return sm;

                // Title: first plain titleInfo.
                XElement ti = kids(mods, "titleInfo").FirstOrDefault(x => x.Attribute("type") == null);
                if (ti == null) return sm;
                string nonSort = kids(ti, "nonSort").Select(x => x.Value).FirstOrDefault() ?? "";
                string t = kids(ti, "title").Select(x => x.Value).FirstOrDefault() ?? "";
                string st = kids(ti, "subTitle").Select(x => x.Value).FirstOrDefault() ?? "";
                string full = Clean((nonSort + " " + t).Trim());
                if (full.Length == 0) return sm;
                sm.Set("title", TrimPunct(st).Length > 0 ? TrimPunct(full) + ": " + TrimPunct(st) : TrimPunct(full));

                if (!serial)
                {
                    var names = new List<string>();
                    foreach (XElement n in kids(mods, "name"))
                    {
                        string role = kids(n, "role").SelectMany(r => kids(r, "roleTerm")).Select(r => r.Value.ToLowerInvariant()).FirstOrDefault() ?? "";
                        if (role.Length > 0 && role != "author" && role != "creator" && role != "editor" && role != "compiler" && role != "aut" && role != "cre" && role != "edt" && role != "com") continue;
                        string part = kids(n, "namePart").Where(x => x.Attribute("type") == null).Select(x => x.Value).FirstOrDefault();
                        if (string.IsNullOrWhiteSpace(part)) continue;
                        names.Add(attr(n, "type", "personal") ? InvertName(part) : Clean(part));
                    }
                    sm.Set("authors", JoinAuthors(names));
                }

                foreach (XElement oi in kids(mods, "originInfo"))
                {
                    sm.Set("publisher", kids(oi, "publisher").Select(x => x.Value).FirstOrDefault());
                    string place = kids(oi, "place").SelectMany(p => kids(p, "placeTerm")).Where(x => attr(x, "type", "text")).Select(x => x.Value).FirstOrDefault() ?? "";
                    place = place.Replace("[", "").Replace("]", "");
                    if (place.IndexOf("not identified", StringComparison.OrdinalIgnoreCase) < 0) sm.Set("place", place);
                    if (!serial)
                    {
                        sm.Set("edition", kids(oi, "edition").Select(x => x.Value).FirstOrDefault());
                        sm.Set("pubYear", YearOf(kids(oi, "dateIssued").Select(x => x.Value).FirstOrDefault()));
                        sm.Set("copyright", YearOf(kids(oi, "copyrightDate").Select(x => x.Value).FirstOrDefault()));
                    }
                }

                if (!serial)
                {
                    string extent = kids(mods, "physicalDescription").SelectMany(p => kids(p, "extent")).Select(x => x.Value).FirstOrDefault() ?? "";
                    sm.Set("pages", PagesFromText(extent));
                    sm.Set("height", HeightCmFromText(extent));
                    Match mat = Regex.Match(extent, @"\bcm\.?\s*\+\s*(.+)$", RegexOptions.IgnoreCase);
                    if (mat.Success) sm.Set("material", mat.Groups[1].Value);

                    foreach (XElement ri in kids(mods, "relatedItem").Where(x => attr(x, "type", "series")))
                    {
                        string st1 = kids(ri, "titleInfo").SelectMany(x => kids(x, "title")).Select(x => x.Value).FirstOrDefault() ?? "";
                        string part = kids(ri, "titleInfo").SelectMany(x => kids(x, "partNumber")).Select(x => x.Value).FirstOrDefault() ?? "";
                        string series, volume;
                        ParseSeries(part.Length > 0 ? st1.TrimEnd(' ', ';') + " ; " + part : st1, out series, out volume);
                        if (series.Length > 0) { sm.Set("series", series); sm.Set("volume", volume); break; }
                    }
                }

                // Classification straight from the catalogue record - never generated.
                foreach (XElement c in kids(mods, "classification"))
                {
                    if (attr(c, "authority", "lcc")) sm.Set("callNumber", c.Value);
                    else if (attr(c, "authority", "ddc")) sm.Set("dewey", c.Value);
                }
                sm.Matched = sm.F.Count > 0;
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: CROSSREF - books by ISBN (book-level records only; chapters are ignored)
            // ----------------------------------------------------------------
            private static readonly HashSet<string> BookTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "book", "monograph", "edited-book", "reference-book", "book-set", "proceedings", "book-series" };

            public static string MapCrossrefType(string type)
            {
                switch ((type ?? "").ToLowerInvariant())
                {
                    case "book": case "monograph": case "edited-book": case "reference-book": case "book-set": return "Book";
                    case "proceedings": return "Proceedings";
                    case "report": return "Report";
                    case "dissertation": return "Thesis";
                    case "journal": return "Journal";
                    default: return "";
                }
            }

            public static SourceMeta CrossrefBook(string isbn, Fetcher fetch, string mailto)
            {
                var sm = new SourceMeta { Source = SrcCrossref };
                var variants = IsbnVariants(isbn);
                string url = "https://api.crossref.org/works?rows=20&filter=isbn:" + isbn + (string.IsNullOrEmpty(mailto) ? "" : "&mailto=" + Uri.EscapeDataString(mailto));
                FetchResult fr = GetSafe(fetch, url, "application/json");
                if (!Begin(sm, fr)) return sm;
                object root = ParseJson(fr.Body);
                if (root == null) { sm.Reachable = false; return sm; }

                foreach (object it in L(Path(root, "message", "items")))
                {
                    if (!BookTypes.Contains(S(Get(it, "type")))) continue;           // skip chapters / parts
                    if (!AnyIdMatches(L(Get(it, "ISBN")), variants)) continue;       // ISBN must match (URL form is cleaned)
                    string title = Clean(FirstString(Get(it, "title")));
                    if (title.Length == 0) continue;
                    string sub = Clean(FirstString(Get(it, "subtitle")));
                    sm.Set("title", sub.Length > 0 ? title + ": " + sub : title);

                    var people = new List<string>();
                    foreach (object a in L(Get(it, "author")))
                    {
                        string n = (S(Get(a, "given")) + " " + S(Get(a, "family"))).Trim();
                        people.Add(n.Length > 0 ? n : S(Get(a, "name")));
                    }
                    if (people.Count == 0)
                        foreach (object a in L(Get(it, "editor")))
                        {
                            string n = (S(Get(a, "given")) + " " + S(Get(a, "family"))).Trim();
                            people.Add(n.Length > 0 ? n : S(Get(a, "name")));
                        }
                    sm.Set("authors", JoinAuthors(people));
                    sm.Set("publisher", S(Get(it, "publisher")));
                    sm.Set("place", S(Get(it, "publisher-location")));
                    string y = DatePartsYear(Get(it, "published-print"));
                    if (y.Length == 0) y = DatePartsYear(Get(it, "issued"));
                    sm.Set("pubYear", y);
                    sm.Set("volume", S(Get(it, "volume")));
                    sm.Set("issue", S(Get(it, "issue")));
                    string ed = S(Get(it, "edition-number"));
                    if (ed.Length > 0) sm.Set("edition", ed);
                    sm.Set("series", Clean(FirstString(Get(it, "container-title"))));
                    sm.Set("description", S(Get(it, "abstract")));
                    sm.Set("itemType", MapCrossrefType(S(Get(it, "type"))));
                    sm.Matched = true;
                    break;
                }
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: CROSSREF - journal title record by ISSN (title / publisher / subjects only)
            // ----------------------------------------------------------------
            public static SourceMeta CrossrefJournal(string issn, Fetcher fetch, string mailto)
            {
                var sm = new SourceMeta { Source = SrcCrossref };
                string url = "https://api.crossref.org/journals/" + HyphenateIssn(issn) + (string.IsNullOrEmpty(mailto) ? "" : "?mailto=" + Uri.EscapeDataString(mailto));
                FetchResult fr = GetSafe(fetch, url, "application/json");
                if (!Begin(sm, fr)) return sm;
                object root = ParseJson(fr.Body);
                if (root == null) { sm.Reachable = false; return sm; }
                object msg = Get(root, "message");
                if (msg == null) return sm;
                if (!AnyIdMatches(L(Get(msg, "ISSN")), new List<string> { issn })) return sm;
                string title = Clean(S(Get(msg, "title")));
                if (title.Length == 0) return sm;
                sm.Set("title", title);
                sm.Set("publisher", S(Get(msg, "publisher")));
                var subjects = new List<object>();
                foreach (object s in L(Get(msg, "subjects"))) subjects.Add(Get(s, "name"));
                sm.Set("genre", FirstNStrings(subjects, 3));
                sm.Set("itemType", "Journal");
                sm.Matched = true;
                return sm;
            }

            // ----------------------------------------------------------------
            // PROVIDER: DOAJ - open-access journals by ISSN
            // ----------------------------------------------------------------
            public static SourceMeta Doaj(string issn, Fetcher fetch)
            {
                var sm = new SourceMeta { Source = SrcDoaj };
                FetchResult fr = GetSafe(fetch, "https://doaj.org/api/search/journals/issn:" + HyphenateIssn(issn), "application/json");
                if (!Begin(sm, fr)) return sm;
                object root = ParseJson(fr.Body);
                if (root == null) { sm.Reachable = false; return sm; }
                foreach (object r in L(Get(root, "results")))
                {
                    object bib = Get(r, "bibjson");
                    var ids = new List<object> { Get(bib, "pissn"), Get(bib, "eissn") };
                    foreach (object idn in L(Get(bib, "identifier"))) ids.Add(Get(idn, "id"));
                    if (!AnyIdMatches(ids, new List<string> { issn })) continue;
                    string title = Clean(S(Get(bib, "title")));
                    if (title.Length == 0) continue;
                    sm.Set("title", title);
                    object pub = Get(bib, "publisher");
                    sm.Set("publisher", pub is string ? (string)pub : S(Get(pub, "name")));
                    var subj = new List<object>();
                    foreach (object s in L(Get(bib, "subject"))) subj.Add(Get(s, "term"));
                    sm.Set("genre", FirstNStrings(subj, 3));
                    sm.Set("itemType", "Journal");
                    sm.Matched = true;
                    break;
                }
                return sm;
            }

            // ----------------------------------------------------------------
            // ORCHESTRATION + MERGE
            // ----------------------------------------------------------------
            private static string[] TitleTokens(string s)
            {
                return Regex.Matches((s ?? "").ToLowerInvariant(), @"[\p{L}\p{N}]{3,}").Cast<Match>().Select(m => m.Value).Distinct().ToArray();
            }

            /// <summary>kind = isbn|issn, id = validated normalized identifier.</summary>
            public static LookupOutcome Lookup(string kind, string id, Fetcher fetch, string googleKey, string mailto)
            {
                var jobs = new List<KeyValuePair<string, Func<SourceMeta>>>();
                if (kind == "isbn")
                {
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcGoogle, () => Google(id, fetch, googleKey)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcOpenLib + " (data)", () => OpenLibraryData(id, fetch)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcOpenLib + " (edition)", () => OpenLibraryEdition(id, fetch)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcLoc, () => LibraryOfCongress("isbn", id, fetch)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcCrossref, () => CrossrefBook(id, fetch, mailto)));
                }
                else
                {
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcCrossref, () => CrossrefJournal(id, fetch, mailto)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcDoaj, () => Doaj(id, fetch)));
                    jobs.Add(new KeyValuePair<string, Func<SourceMeta>>(SrcLoc, () => LibraryOfCongress("issn", id, fetch)));
                }

                var tasks = new List<Task<SourceMeta>>();
                foreach (var job in jobs)
                {
                    string name = job.Key; Func<SourceMeta> fn = job.Value;
                    tasks.Add(Task.Run(() =>
                    {
                        try { return fn(); }
                        catch (Exception) { return new SourceMeta { Source = name.Replace(" (data)", "").Replace(" (edition)", "") }; }
                    }));
                }
                try { Task.WaitAll(tasks.ToArray(), OverallTimeoutMs); } catch (Exception) { }

                var results = new List<SourceMeta>();
                var outcome = new LookupOutcome();
                for (int i = 0; i < tasks.Count; i++)
                {
                    string baseName = jobs[i].Key.Replace(" (data)", "").Replace(" (edition)", "");
                    SourceMeta sm = tasks[i].Status == TaskStatus.RanToCompletion ? tasks[i].Result : new SourceMeta { Source = baseName };
                    results.Add(sm);
                    if (sm.RateLimited) outcome.RateLimited = true;
                }

                // A service counts as "unavailable" only if none of its requests got an answer.
                foreach (string src in results.Select(r => r.Source).Distinct())
                    if (!results.Any(r => r.Source == src && r.Reachable)) outcome.UnavailableSources.Add(src);

                // Merge: one value per field, taken from the most trusted source that has it.
                var priority = kind == "isbn" ? IsbnPriority : IssnPriority;
                Func<string, IEnumerable<SourceMeta>> matched = src => results.Where(r => r.Source == src && r.Matched);

                foreach (string key in FieldKeys)
                {
                    string[] order;
                    if (!priority.TryGetValue(key, out order)) continue;
                    foreach (string src in order)
                    {
                        string val = null;
                        foreach (SourceMeta sm in matched(src))
                            if (sm.F.TryGetValue(key, out val) && val.Length > 0) break; else val = null;
                        if (!string.IsNullOrEmpty(val))
                        {
                            outcome.Fields[key] = val;
                            outcome.FieldSources[key] = src;
                            break;
                        }
                    }
                }

                // Volume belongs to the same cataloguing statement as the series it came with.
                string seriesSrc;
                if (outcome.FieldSources.TryGetValue("series", out seriesSrc) && outcome.FieldSources.ContainsKey("volume") && outcome.FieldSources["volume"] != seriesSrc)
                {
                    string v = null;
                    foreach (SourceMeta sm in matched(seriesSrc)) if (sm.F.TryGetValue("volume", out v)) break;
                    if (!string.IsNullOrEmpty(v)) { outcome.Fields["volume"] = v; outcome.FieldSources["volume"] = seriesSrc; }
                    else { outcome.Fields.Remove("volume"); outcome.FieldSources.Remove("volume"); }
                }

                foreach (string src in results.Where(r => r.Matched).Select(r => r.Source).Distinct()) outcome.Sources.Add(src);

                // Cover: Open Library first (larger images), then Google Books.
                foreach (string src in new[] { SrcOpenLib, SrcGoogle })
                {
                    SourceMeta c = results.FirstOrDefault(r => r.Source == src && r.Matched && r.CoverUrl.Length > 0);
                    if (c != null) { outcome.CoverUrl = c.CoverUrl; outcome.CoverSource = src; break; }
                }

                // Sources must agree on what the item is.
                var titled = results.Where(r => r.Matched && r.F.ContainsKey("title")).GroupBy(r => r.Source).Select(g => g.First()).ToList();
                for (int a = 0; a < titled.Count; a++)
                    for (int b = a + 1; b < titled.Count; b++)
                    {
                        string[] ta = TitleTokens(titled[a].F["title"]), tb = TitleTokens(titled[b].F["title"]);
                        if (ta.Length > 0 && tb.Length > 0 && !ta.Intersect(tb).Any())
                        {
                            string note = "The sources disagree on the title (" + titled[a].Source + " vs " + titled[b].Source + "). Please verify it.";
                            if (!outcome.Notes.Contains(note)) outcome.Notes.Add(note);
                        }
                    }

                if (kind == "issn" && outcome.Fields.Count > 0)
                    outcome.Notes.Add("Volume and issue numbers belong to each individual issue, so they are not filled from an ISSN. Enter them manually.");

                bool any = outcome.Fields.Count > 0;
                string[] core = kind == "isbn" ? new[] { "title", "authors", "publisher", "pubYear" } : new[] { "title", "publisher" };
                if (any)
                {
                    outcome.Status = core.All(k => outcome.Fields.ContainsKey(k)) ? "found" : "partial";
                    string[] watch = kind == "isbn"
                        ? new[] { "title", "authors", "publisher", "place", "pubYear", "pages", "callNumber", "dewey" }
                        : new[] { "title", "publisher", "callNumber", "dewey" };
                    foreach (string k in watch) if (!outcome.Fields.ContainsKey(k)) outcome.Missing.Add(k);
                }
                else
                {
                    bool anyReachable = results.Any(r => r.Reachable);
                    outcome.Status = anyReachable ? "notfound" : "unavailable";
                }
                return outcome;
            }

            public static string CoverCacheKey(string kind, string id) { return "lms:booknew:cover:" + kind + ":" + id; }
            public static string MetaCacheKey(string kind, string id) { return "lms:booknew:meta:" + kind + ":" + id; }
        }
        // <BookMetaEnd>


        // ====================================================================
        // COVER DOWNLOAD — always returns a DB-safe relative path
        // ====================================================================

        private string DownloadAndSaveCover(string url, string isbn, string issn)
        {
            if (string.IsNullOrWhiteSpace(url)) return DefaultCoverRelative;
            if (!BookMeta.IsAllowedCoverUrl(url)) return DefaultCoverRelative;   // only known cover hosts over HTTPS

            try
            {
                string identifier = !string.IsNullOrWhiteSpace(isbn) ? isbn.Trim() : (issn ?? "").Trim();
                if (string.IsNullOrEmpty(identifier)) return DefaultCoverRelative;

                // Already saved for this ISBN/ISSN? Reuse it (covers are shared by identifier).
                string existing = spmst_lms_development.Assets.Helper.BookCoverHelper.FindExisting(identifier);
                if (existing != null) return existing;

                byte[] data;
                string httpsUrl = url.Replace("http://", "https://");
                using (WebClient client = new spmst_lms_development.Assets.Helper.TimeoutWebClient())
                {
                    client.Headers.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
                    data = client.DownloadData(httpsUrl);
                }

                // Real-signature check, resize and WebP conversion happen in ImageService; HTML error pages,
                // corrupt or oversized downloads are rejected there and the default cover is returned.
                return spmst_lms_development.Assets.Helper.BookCoverHelper.Save(data, isbn, issn);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Cover download error: {ex.Message}");
                return DefaultCoverRelative;
            }
        }

        // ====================================================================
        // SAVE
        // ====================================================================

        protected void BtnSave_Click(object sender, EventArgs e)
        {
            string accession = txtAccession.Text.Trim().ToUpper();
            txtAccession.Text = accession;
            string binding = !string.IsNullOrEmpty(txtNewBinding.Text) ? txtNewBinding.Text.Trim() : ddlBinding.SelectedValue;
            string condition = ddlCondition.SelectedValue;

            // Match Binding Type behaviour: a freshly-typed value takes precedence.
            string campus = !string.IsNullOrEmpty(txtNewCampus.Text.Trim())
                ? txtNewCampus.Text.Trim()
                : ddlCampus.SelectedValue;

            string specificLocation = string.IsNullOrEmpty(txtSpecificLocation.Text.Trim()) ? "Circulation Desk" : txtSpecificLocation.Text.Trim();
            string remarks = txtRemarks.Text.Trim();
            string isbn = txtISBN.Text.Trim();
            string issn = txtISSN.Text.Trim();
            string title = txtTitle.Text.Trim();

            bool isDifferentEdition = Session["IsDifferentEdition"] != null && (bool)Session["IsDifferentEdition"];
            bool forceUpdate = hfForceUpdate.Value == "true";

            if (isDifferentEdition && !forceUpdate)
            {
                Session["IsDifferentEdition"] = null;
                Session["ExistingResourceId"] = null;
            }

            if (string.IsNullOrWhiteSpace(accession))
            {
                ShowSweetAlert("Input Required", "Accession Number is required.", "warning");
                txtAccession.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(binding) || binding == "Choose option...")
            {
                ShowSweetAlert("Input Required", "Please select or enter a Binding Type.", "warning");
                return;
            }
            if (string.IsNullOrWhiteSpace(condition) || condition == "Choose option...")
            {
                ShowSweetAlert("Input Required", "Please select a Condition.", "warning");
                return;
            }
            if (string.IsNullOrWhiteSpace(campus))
            {
                ShowSweetAlert("Input Required",
                    "Please select an existing Campus or add a new one using the Add button.", "warning");
                return;
            }

            try
            {
                using (var conn = new MySqlConnection(_connStr))
                {
                    conn.Open();
                    string checkAccSql = "SELECT COUNT(*) FROM Item_Copies WHERE accession_number = @acc";
                    using (MySqlCommand checkAccCmd = new MySqlCommand(checkAccSql, conn))
                    {
                        checkAccCmd.Parameters.AddWithValue("@acc", accession);
                        if (Convert.ToInt32(checkAccCmd.ExecuteScalar()) > 0)
                        {
                            ShowSweetAlert("Duplicate Accession", $"'{accession}' already assigned.", "error");
                            txtAccession.Text = "";
                            txtAccession.Focus();
                            return;
                        }
                    }

                    if (!forceUpdate && !isDifferentEdition &&
                        (!string.IsNullOrEmpty(isbn) || !string.IsNullOrEmpty(issn) || !string.IsNullOrEmpty(title)))
                    {
                        string checkConflictSql = @"SELECT isbn, issn, title FROM Library_Resources
                                                   WHERE (isbn = @isbn AND @isbn <> '')
                                                      OR (issn = @issn AND @issn <> '')
                                                      OR title = @title LIMIT 1";
                        using (var cmdConflict = new MySqlCommand(checkConflictSql, conn))
                        {
                            cmdConflict.Parameters.AddWithValue("@isbn", isbn);
                            cmdConflict.Parameters.AddWithValue("@issn", issn);
                            cmdConflict.Parameters.AddWithValue("@title", title);
                            using (var dr = cmdConflict.ExecuteReader())
                            {
                                if (dr.Read())
                                {
                                    string dbIsbn = dr["isbn"]?.ToString() ?? "";
                                    string dbIssn = dr["issn"]?.ToString() ?? "";
                                    string dbTitle = dr["title"]?.ToString() ?? "";
                                    bool idMatches = (isbn != "" && isbn == dbIsbn) || (issn != "" && issn == dbIssn);
                                    bool titleMatches = title.Equals(dbTitle, StringComparison.OrdinalIgnoreCase);
                                    if (idMatches != titleMatches)
                                    {
                                        string matchDetails = $"<b>MATCH FOUND IN DATABASE</b><br/>YOUR INPUT: Title={title}, ID={(string.IsNullOrEmpty(isbn) ? issn : isbn)}<br/>" +
                                                              $"RECORD FOUND: Title={dbTitle}, ID={(string.IsNullOrEmpty(dbIsbn) ? dbIssn : dbIsbn)}<br/>WHAT WOULD YOU LIKE TO DO?";
                                        ShowSweetAlert("Resource Mismatch", matchDetails, "info", true);
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }

                hfForceUpdate.Value = "false";

                // Use the already-downloaded relative path.
                string savedCoverPath = DefaultCoverRelative;
                if (ViewState["FetchedCoverPath"] != null)
                {
                    string p = ViewState["FetchedCoverPath"].ToString();
                    if (!string.IsNullOrEmpty(p))
                        savedCoverPath = p.Replace("~/", "").TrimStart('/');
                }
                else
                {
                    // Cover found by the ISBN/ISSN lookup for the identifier now in the form.
                    // The school logo is a preview fallback only and is never stored as a cover.
                    string lookupCover = TryGetLookupCover(isbn, issn);
                    if (!string.IsNullOrEmpty(lookupCover)) savedCoverPath = lookupCover;
                }

                string finalDescription = !string.IsNullOrEmpty(txtDescription.Text.Trim())
                    ? txtDescription.Text.Trim() : "No description available.";

                using (var conn = new MySqlConnection(_connStr))
                {
                    conn.Open();
                    using (var trans = conn.BeginTransaction())
                    {
                        try
                        {
                            int? existingId = null;
                            if (forceUpdate && Session["ExistingResourceId"] != null)
                            {
                                existingId = (int)Session["ExistingResourceId"];
                                Session["ExistingResourceId"] = null;
                                Session["IsDifferentEdition"] = null;
                            }
                            else if (!isDifferentEdition)
                            {
                                existingId = FindExistingResourceId(isbn, issn, title, conn, trans);
                            }

                            int targetResourceId;
                            if (existingId.HasValue)
                            {
                                targetResourceId = existingId.Value;
                                const string sqlUpdate = @"UPDATE Library_Resources
                                   SET item_type=@item, isbn=@isbn, issn=@issn, call_number=@call, dewey_decimal=@dewey, genre=@genre,
                                       title=@title, author=@author, section=@sec, publisher=@pub, place_of_publication=@place,
                                       series=@series, edition=@edi, pub_year=@py, copyright_year=@cy, pages_numeric=@pg,
                                       height_cm=@h, width_cm=@w, accompanying_material=@acc_mat, description=@desc, cover_path=@cover
                                   WHERE resource_id=@rid";
                                using (var cmdUpd = new MySqlCommand(sqlUpdate, conn, trans))
                                {
                                    AddResourceParameters(cmdUpd);
                                    cmdUpd.Parameters.AddWithValue("@rid", targetResourceId);
                                    cmdUpd.Parameters.AddWithValue("@desc", finalDescription);
                                    cmdUpd.Parameters.AddWithValue("@cover", savedCoverPath);
                                    cmdUpd.ExecuteNonQuery();
                                }
                            }
                            else
                            {
                                const string sqlIns = @"INSERT INTO Library_Resources
                                      (item_type, isbn, issn, call_number, dewey_decimal, genre, title, author, section, publisher,
                                       place_of_publication, series, edition, pub_year, copyright_year, pages_numeric, height_cm,
                                       width_cm, accompanying_material, description, cover_path)
                                      VALUES (@item, @isbn, @issn, @call, @dewey, @genre, @title, @author, @sec, @pub, @place,
                                              @series, @edi, @py, @cy, @pg, @h, @w, @acc_mat, @desc, @cover);
                                      SELECT LAST_INSERT_ID();";
                                using (var cmdIns = new MySqlCommand(sqlIns, conn, trans))
                                {
                                    AddResourceParameters(cmdIns);
                                    cmdIns.Parameters.AddWithValue("@desc", finalDescription);
                                    cmdIns.Parameters.AddWithValue("@cover", savedCoverPath);
                                    targetResourceId = Convert.ToInt32(cmdIns.ExecuteScalar());
                                }
                            }

                            const string sqlCopy = @"INSERT INTO Item_Copies
                                    (accession_number, resource_id, volume_no, issue_no, binding_type, campus, specific_location, status_condition, remarks)
                                    VALUES (@acc, @rid, @vol, @issue, @bind, @campus, @location, @cond, @remarks)";
                            using (var cmdCopy = new MySqlCommand(sqlCopy, conn, trans))
                            {
                                cmdCopy.Parameters.AddWithValue("@acc", accession);
                                cmdCopy.Parameters.AddWithValue("@rid", targetResourceId);
                                cmdCopy.Parameters.AddWithValue("@vol", txtVolume.Text.Trim());
                                cmdCopy.Parameters.AddWithValue("@issue", txtIssue.Text.Trim());
                                cmdCopy.Parameters.AddWithValue("@bind", binding);
                                cmdCopy.Parameters.AddWithValue("@campus", campus);
                                cmdCopy.Parameters.AddWithValue("@location", specificLocation);
                                cmdCopy.Parameters.AddWithValue("@cond", condition);
                                cmdCopy.Parameters.AddWithValue("@remarks", remarks);
                                cmdCopy.ExecuteNonQuery();
                            }

                            trans.Commit();
                            Session["IsDifferentEdition"] = null;
                            Session["ExistingResourceId"] = null;

                            ClearFormFields();
                            ClientScript.RegisterStartupScript(GetType(), "saveSuccess",
                                "Swal.fire({ icon: 'success', title: 'Success', text: 'The book record has been saved successfully!', confirmButtonColor: '#14532d' });", true);
                        }
                        catch (Exception ex)
                        {
                            trans.Rollback();
                            System.Diagnostics.Debug.WriteLine("Save error: " + ex);
                            ShowSweetAlert("Database Error", "The record could not be saved. Please try again.", "error");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("BtnSave outer error: " + ex);
                ShowSweetAlert("Error", "An unexpected error occurred while saving the record.", "error");
            }
        }

        private int? FindExistingResourceId(string isbn, string issn, string title, MySqlConnection conn, MySqlTransaction trans)
        {
            string query = "SELECT resource_id FROM Library_Resources WHERE (isbn = @isbn AND @isbn <> '') OR (issn = @issn AND @issn <> '') OR title = @title LIMIT 1";
            using (var cmd = new MySqlCommand(query, conn, trans))
            {
                cmd.Parameters.AddWithValue("@isbn", isbn);
                cmd.Parameters.AddWithValue("@issn", issn);
                cmd.Parameters.AddWithValue("@title", title);
                object result = cmd.ExecuteScalar();
                return result != null ? (int?)Convert.ToInt32(result) : null;
            }
        }

        private void AddResourceParameters(MySqlCommand cmd)
        {
            int? pubYear = string.IsNullOrEmpty(txtPubYear.Text.Trim()) ? (int?)null : Convert.ToInt32(txtPubYear.Text.Trim());
            int? copyrightYear = string.IsNullOrEmpty(txtCopyright.Text.Trim()) ? (int?)null : Convert.ToInt32(txtCopyright.Text.Trim());
            decimal? height = string.IsNullOrEmpty(txtHeight.Text.Trim()) ? (decimal?)null : Convert.ToDecimal(txtHeight.Text.Trim());
            decimal? width = string.IsNullOrEmpty(txtWidth.Text.Trim()) ? (decimal?)null : Convert.ToDecimal(txtWidth.Text.Trim());

            cmd.Parameters.AddWithValue("@item", txtItemType.Text.Trim());
            cmd.Parameters.AddWithValue("@isbn", txtISBN.Text.Trim());
            cmd.Parameters.AddWithValue("@issn", txtISSN.Text.Trim());
            cmd.Parameters.AddWithValue("@call", txtCallNumber.Text.Trim());
            cmd.Parameters.AddWithValue("@dewey", txtDewey.Text.Trim());
            cmd.Parameters.AddWithValue("@genre", txtGenre.Text.Trim());
            cmd.Parameters.AddWithValue("@title", txtTitle.Text.Trim());
            cmd.Parameters.AddWithValue("@author", txtAuthors.Text.Trim());
            cmd.Parameters.AddWithValue("@sec", !string.IsNullOrEmpty(txtNewSection.Text) ? txtNewSection.Text.Trim() : (ddlSection.SelectedValue ?? ""));
            cmd.Parameters.AddWithValue("@pub", txtPublisher.Text.Trim());
            cmd.Parameters.AddWithValue("@place", txtPlace.Text.Trim());
            cmd.Parameters.AddWithValue("@series", txtSeries.Text.Trim());
            cmd.Parameters.AddWithValue("@edi", txtEdition.Text.Trim());
            cmd.Parameters.AddWithValue("@py", pubYear ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@cy", copyrightYear ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@pg", txtPages.Text.Trim());
            cmd.Parameters.AddWithValue("@h", height ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@w", width ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@acc_mat", txtMaterial.Text.Trim());
        }

        protected void BtnExit_Click(object sender, EventArgs e)
        {
            Response.Redirect("bookInventory.aspx");
        }

        // ====================================================================
        // CLEAR FORM
        // ====================================================================

        private void ClearFormFields()
        {
            txtAccession.Text = ""; txtItemType.Text = ""; txtGenre.Text = ""; txtCallNumber.Text = "";
            txtDewey.Text = ""; txtISBN.Text = ""; txtISSN.Text = ""; txtTitle.Text = "";
            txtAuthors.Text = ""; txtVolume.Text = ""; txtIssue.Text = ""; txtSeries.Text = "";
            txtNewSection.Text = ""; txtPublisher.Text = ""; txtPlace.Text = ""; txtEdition.Text = "";
            txtPubYear.Text = ""; txtCopyright.Text = ""; txtPages.Text = ""; txtHeight.Text = "";
            txtWidth.Text = ""; txtMaterial.Text = ""; txtDescription.Text = ""; txtNewBinding.Text = "";
            txtSpecificLocation.Text = ""; txtRemarks.Text = "";
            txtNewCampus.Text = "";

            if (ddlSection.Items.Count > 0) ddlSection.SelectedIndex = 0;
            if (ddlBinding.Items.Count > 0) ddlBinding.SelectedIndex = 0;
            if (ddlCondition.Items.Count > 0) ddlCondition.SelectedIndex = 0;

            // Campus default — safe even if "Malita Campus" isn't present
            SelectCampusValue("Malita Campus");
            if (string.IsNullOrEmpty(ddlCampus.SelectedValue) && ddlCampus.Items.Count > 0)
                ddlCampus.SelectedIndex = 0;

            hfForceUpdate.Value = "false";
            ViewState["FetchedCoverPath"] = null;
            imgCover.ImageUrl = SchoolLogoUrl();
        }

        // ====================================================================
        // SWEETALERT HELPERS
        // ====================================================================

        private void ShowSweetAlert(string title, string message, string icon, bool isMismatch = false)
        {
            string cleanTitle = (title ?? "").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", " ");
            string cleanMsg = (message ?? "").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n");
            string script = $"showSweetAlert('{cleanTitle}', '{cleanMsg}', '{icon}', {(isMismatch ? "true" : "false")});";
            ClientScript.RegisterStartupScript(GetType(), Guid.NewGuid().ToString(), script, true);
        }

        private void ShowSweetAlertWithThreeOptions(string title, string message, string icon,
            string option1Text, string option2Text, string option3Text)
        {
            string cleanTitle = (title ?? "").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", " ");
            string cleanMessage = (message ?? "").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n");
            string script = $@"
                Swal.fire({{
                    title: '{cleanTitle}',
                    html: '{cleanMessage}',
                    icon: '{icon}',
                    showDenyButton: true,
                    showCancelButton: true,
                    confirmButtonText: '{option1Text}',
                    denyButtonText: '{option2Text}',
                    cancelButtonText: '{option3Text}',
                    confirmButtonColor: '#14532d',
                    denyButtonColor: '#d4a017',
                    cancelButtonColor: '#d33'
                }}).then((result) => {{
                    if (result.isConfirmed) {{
                        document.getElementById('{hfForceUpdate.ClientID}').value = 'false';
                        document.getElementById('{btnSave.ClientID}').click();
                    }} else if (result.isDenied) {{
                        document.getElementById('{hfForceUpdate.ClientID}').value = 'true';
                        document.getElementById('{btnSave.ClientID}').click();
                    }}
                }});
            ";
            ClientScript.RegisterStartupScript(GetType(), Guid.NewGuid().ToString(), script, true);
        }
    }
}