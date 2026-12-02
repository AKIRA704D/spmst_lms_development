<%@ Page Title="" Language="C#" MasterPageFile="~/Users/MasterPage/admin.master" AutoEventWireup="true" CodeBehind="LibraryBrandingSettings.aspx.cs" Inherits="spmst_lms_development.Users.Admin.Settings.LibraryBrandingSettings" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <link href="<%= ResolveUrl("~/Assets/Themes/library-settings.css") %>" rel="stylesheet" />
    <link href="<%= ResolveUrl("~/Assets/Themes/library-branding-settings.css") %>" rel="stylesheet" />
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="MainContent" runat="server">
    <div class="ls-child-header" style="justify-content: space-between;">
        <div>
            <a href="LibrarySettings.aspx" class="ls-back-btn"><i class="fa-solid fa-arrow-left"></i> Back to Settings</a>
            <h2 class="ls-child-title">System Branding</h2>
            <p class="ls-child-subtitle">Manage the School, Department, System, Institute and Program logos shown across the system.</p>
        </div>
        <div>
            <button type="button" class="ls-dash-btn" id="btnAddLogo"><i class="fa-solid fa-plus me-2"></i>Add Logo</button>
        </div>
    </div>

    <div class="ls-card">
        <div class="lb-filter" id="lbFilter">
            <button type="button" class="active" data-cat="">All</button>
            <button type="button" data-cat="School">School</button>
            <button type="button" data-cat="Department">Departments</button>
            <button type="button" data-cat="System">System</button>
            <button type="button" data-cat="Institute">Institutes</button>
            <button type="button" data-cat="Program">Programs</button>
        </div>
        <div style="overflow-x:auto;">
            <table class="ls-table">
                <thead>
                    <tr><th style="width:84px;">Logo</th><th>Name</th><th>Category</th><th>Assigned To</th><th style="width:110px;">Status</th><th style="width:90px;"></th></tr>
                </thead>
                <tbody id="logoTableBody">
                    <tr><td colspan="6" class="text-center p-4 text-muted"><i class="fa-solid fa-spinner fa-spin"></i> Loading...</td></tr>
                </tbody>
            </table>
        </div>
        <div id="brandingNote" class="ls-save-note mt-3"></div>
    </div>

    <div class="ls-card mt-4">
        <h5 class="mb-1">Image Optimization (WebP)</h5>
        <p class="text-muted small mb-3">Converts existing profile pictures and logos to WebP to save storage. Originals are kept until you finalize, and every step can be rolled back. Back up the site and database first.</p>
        <div class="d-flex flex-wrap gap-2 mb-3">
            <button type="button" class="btn btn-outline-secondary btn-sm" id="btnMigScan"><i class="fa-solid fa-magnifying-glass me-2"></i>Scan (no changes)</button>
            <button type="button" class="ls-dash-btn" id="btnMigRun"><i class="fa-solid fa-wand-magic-sparkles me-2"></i>Convert existing images</button>
            <button type="button" class="btn btn-outline-success btn-sm" id="btnMigFinalize" disabled><i class="fa-solid fa-broom me-2"></i>Finalize (delete originals)</button>
            <button type="button" class="btn btn-outline-danger btn-sm" id="btnMigRollback" disabled><i class="fa-solid fa-rotate-left me-2"></i>Roll back</button>
        </div>
        <pre id="migOutput" class="lb-mig-output">Run a scan to see what would be converted.</pre>
    </div>

    <!-- Logo Modal -->
    <div class="modal fade" id="logoModal" tabindex="-1">
        <div class="modal-dialog modal-dialog-scrollable">
            <div class="modal-content ls-form">
                <div class="modal-header">
                    <h5 class="modal-title" id="logoModalTitle">Add Logo</h5>
                    <button type="button" class="btn-close" data-bs-dismiss="modal"></button>
                </div>
                <div class="modal-body">
                    <input type="hidden" id="lgId" />
                    <div class="lb-preview"><img id="lgPreview" class="lmsa-brand-img" alt="Logo preview" src="" /><span id="lgPreviewEmpty">No image selected</span></div>
                    <div class="text-center mb-3">
                        <input type="file" id="lgFile" accept=".png,.jpg,.jpeg,.webp,.gif,.bmp" style="display:none;" />
                        <button type="button" class="btn btn-outline-secondary btn-sm" id="btnPickFile"><i class="fa-solid fa-folder-open me-2"></i>Browse Image</button>
                        <div class="form-text">PNG, JPG, WebP, GIF or BMP, up to 5 MB. Converted to WebP automatically; transparency is kept.</div>
                    </div>
                    <div class="row g-3">
                        <div class="col-6">
                            <label>Category</label>
                            <select class="form-select" id="lgCategory">
                                <option value="School">School</option>
                                <option value="Department">Department</option>
                                <option value="System">System</option>
                                <option value="Institute">Institute</option>
                                <option value="Program">Program</option>
                            </select>
                        </div>
                        <div class="col-6"><label>Display Name</label><input type="text" class="form-control" id="lgName" maxlength="150" /></div>

                        <div class="col-12" id="rowEntity" style="display:none;">
                            <label id="lgEntityLabel">Assigned To</label>
                            <select class="form-select" id="lgEntity"></select>
                        </div>
                        <div class="col-12" id="rowNewEntity" style="display:none;">
                            <label>New name</label>
                            <input type="text" class="form-control" id="lgNewEntity" maxlength="100" />
                        </div>
                        <div class="col-12" id="rowParent" style="display:none;">
                            <label>Institute of this program (optional)</label>
                            <select class="form-select" id="lgParent"></select>
                        </div>

                        <div class="col-6">
                            <div class="form-check"><input class="form-check-input" type="checkbox" id="lgActive" checked /><label class="form-check-label" for="lgActive">Active</label></div>
                        </div>
                        <div class="col-6" id="rowDefault" style="display:none;">
                            <div class="form-check"><input class="form-check-input" type="checkbox" id="lgDefault" /><label class="form-check-label" for="lgDefault">Default (School Library)</label></div>
                        </div>
                    </div>
                    <div id="lgError" class="text-danger small mt-3" style="display:none;"></div>
                </div>
                <div class="modal-footer border-0 pt-0">
                    <button type="button" class="btn btn-light" data-bs-dismiss="modal">Cancel</button>
                    <button type="button" class="ls-dash-btn" id="btnSaveLogo">Save Logo</button>
                </div>
            </div>
        </div>
    </div>

    <script src="<%= ResolveUrl("~/Assets/Script/library-settings-common.js") %>"></script>
    <script>
var logoModal, logos = [], entities = { departments: [], institutes: [], programs: [] }, filterCat = '';
var MAX_BYTES = 5 * 1024 * 1024;
var FALLBACK = '<%= ResolveUrl(spmst_lms_development.Assets.Helper.BrandingService.DefaultSchool.Insert(0, "~/")) %>';

function el(id) { return document.getElementById(id); }

function loadAll() {
    Promise.all([LsApi.get('listlogos'), LsApi.get('listentities')]).then(function (r) {
        logos = (r[0].success && r[0].data) ? r[0].data : [];
        if (r[1].success && r[1].data) entities = r[1].data;
        renderTable();
    });
}

function renderTable() {
    var rows = logos.filter(function (l) { return !filterCat || l.category === filterCat; });
    var body = el('logoTableBody');
    if (rows.length === 0) { body.innerHTML = '<tr><td colspan="6" class="text-center p-4 text-muted">No logos in this category yet.</td></tr>'; return; }
    body.innerHTML = rows.map(function (l) {
        var idx = logos.indexOf(l);
        var assigned = (l.category === 'School' || l.category === 'System') ? '<span class="text-muted">Whole system</span>' : LsUI.escape(l.entityName);
        return '<tr>' +
            '<td><div class="lb-thumb"><img class="lmsa-brand-img" src="' + LsUI.escape(l.url) + '" alt="' + LsUI.escape(l.name) + '" onerror="this.onerror=null;this.src=\'' + FALLBACK + '\'" /></div></td>' +
            '<td class="fw-semibold">' + LsUI.escape(l.name) + (l.isDefault ? ' <span class="ls-badge on">Default</span>' : '') + (l.fileOk ? '' : ' <span class="ls-badge off" title="Image file is missing; a fallback is shown">Missing file</span>') + '</td>' +
            '<td><span class="lb-cat lb-cat-' + l.category.toLowerCase() + '">' + l.category + '</span></td>' +
            '<td>' + assigned + '</td>' +
            '<td><span class="ls-badge ' + (l.isActive ? 'on' : 'off') + '">' + (l.isActive ? 'Active' : 'Inactive') + '</span></td>' +
            '<td><div class="ls-row-actions">' +
            '<button type="button" title="Edit / replace" onclick="editLogo(' + idx + ')"><i class="fa-solid fa-pen"></i></button>' +
            '<button type="button" class="danger" title="Delete" onclick="deleteLogo(' + idx + ')"><i class="fa-solid fa-trash"></i></button>' +
            '</div></td></tr>';
    }).join('');
}

function fillOptions(sel, list, includeNew, placeholder) {
    var html = '<option value="">' + placeholder + '</option>';
    list.forEach(function (e) { html += '<option value="' + e.id + '">' + LsUI.escape(e.name) + '</option>'; });
    if (includeNew) html += '<option value="new">+ Create new...</option>';
    sel.innerHTML = html;
}

function syncCategoryUi(selectedEntityId) {
    var cat = el('lgCategory').value;
    var needsEntity = (cat === 'Department' || cat === 'Institute' || cat === 'Program');
    el('rowEntity').style.display = needsEntity ? '' : 'none';
    el('rowDefault').style.display = (cat === 'Department') ? '' : 'none';
    el('rowParent').style.display = 'none'; el('rowNewEntity').style.display = 'none';
    if (needsEntity) {
        var list = cat === 'Department' ? entities.departments : cat === 'Institute' ? entities.institutes : entities.programs;
        el('lgEntityLabel').textContent = cat === 'Department' ? 'Department' : cat === 'Institute' ? 'Institute' : 'Program';
        fillOptions(el('lgEntity'), list, true, 'Select...');
        if (selectedEntityId) el('lgEntity').value = String(selectedEntityId);
    }
    syncNewEntity();
}

function syncNewEntity() {
    var cat = el('lgCategory').value, isNew = el('lgEntity').value === 'new';
    el('rowNewEntity').style.display = isNew ? '' : 'none';
    el('rowParent').style.display = (isNew && cat === 'Program') ? '' : 'none';
    if (isNew && cat === 'Program') fillOptions(el('lgParent'), entities.institutes, false, 'None');
}

function showError(msg) { var e = el('lgError'); e.textContent = msg || ''; e.style.display = msg ? '' : 'none'; }

function openModal(l) {
    el('lgId').value = l ? l.logoId : '';
    el('lgFile').value = '';
    el('lgCategory').value = l ? l.category : 'Department';
    el('lgName').value = l ? l.name : '';
    el('lgActive').checked = l ? l.isActive : true;
    el('lgDefault').checked = l ? l.isDefault : false;
    el('lgNewEntity').value = '';
    el('lgCategory').disabled = !!l;           // category is fixed after creation
    syncCategoryUi(l ? (l.departmentId || l.instituteId || l.programId) : null);
    el('lgPreview').src = l ? l.url : '';
    el('lgPreview').style.display = l ? '' : 'none';
    el('lgPreviewEmpty').style.display = l ? 'none' : '';
    el('logoModalTitle').textContent = l ? 'Edit Logo' : 'Add Logo';
    showError('');
    logoModal.show();
}

function editLogo(i) { openModal(logos[i]); }

function deleteLogo(i) {
    var l = logos[i];
    if (!confirm('Delete the logo "' + l.name + '"? Pages will fall back to the next logo in the chain.')) return;
    var fd = new FormData(); fd.append('logoId', l.logoId);
    LsApi.post('deletelogo', fd).then(function (res) {
        LsUI.showNote('brandingNote', res.success ? 'Logo deleted.' : (res.message || 'Delete failed.'), !!res.success);
        loadAll();
    });
}

function onFilePicked(input) {
    var f = input.files && input.files[0];
    if (!f) return;
    if (f.size > MAX_BYTES) { showError('Image must be 5 MB or smaller.'); input.value = ''; return; }
    if (!/\.(png|jpe?g|webp|gif|bmp)$/i.test(f.name)) { showError('Unsupported file type.'); input.value = ''; return; }
    showError('');
    var reader = new FileReader();
    reader.onload = function (e) {
        el('lgPreview').src = e.target.result; el('lgPreview').style.display = ''; el('lgPreviewEmpty').style.display = 'none';
    };
    reader.readAsDataURL(f);
}

function saveLogo() {
    var id = el('lgId').value, cat = el('lgCategory').value, file = el('lgFile').files[0];
    var name = el('lgName').value.trim();
    if (!name) { showError('Display name is required.'); return; }
    if (!id && !file) { showError('Please choose a logo image.'); return; }
    var ent = el('lgEntity').value;
    if ((cat === 'Department' || cat === 'Institute' || cat === 'Program')) {
        if (!ent) { showError('Select what this logo belongs to.'); return; }
        if (ent === 'new' && !el('lgNewEntity').value.trim()) { showError('Enter the new name.'); return; }
    }
    if (id && file && !confirm('Replace the current image of "' + name + '"? The old image file will be removed.')) return;

    var fd = new FormData();
    fd.append('logoId', id || '0'); fd.append('category', cat); fd.append('logoName', name);
    fd.append('isActive', el('lgActive').checked ? 'true' : 'false');
    fd.append('isDefault', el('lgDefault').checked ? 'true' : 'false');
    fd.append('entityId', (ent && ent !== 'new') ? ent : '0');
    fd.append('newEntityName', ent === 'new' ? el('lgNewEntity').value.trim() : '');
    fd.append('parentInstituteId', el('lgParent').value || '0');
    if (file) fd.append('file', file);

    el('btnSaveLogo').disabled = true;
    LsApi.post('savelogo', fd).then(function (res) {
        el('btnSaveLogo').disabled = false;
        if (res.success) {
            logoModal.hide();
            LsUI.showNote('brandingNote', 'Logo saved.' + (res.data && res.data.warning ? ' ' + res.data.warning : ''), true);
            loadAll();
        } else showError(res.message || 'Could not save logo.');
    }).catch(function () { el('btnSaveLogo').disabled = false; showError('Network error.'); });
}

document.addEventListener('DOMContentLoaded', function () {
    logoModal = new bootstrap.Modal(el('logoModal'));
    el('btnAddLogo').addEventListener('click', function () { openModal(null); });
    el('btnPickFile').addEventListener('click', function () { el('lgFile').click(); });
    el('lgFile').addEventListener('change', function () { onFilePicked(this); });
    el('lgCategory').addEventListener('change', function () { syncCategoryUi(null); });
    el('lgEntity').addEventListener('change', syncNewEntity);
    el('btnSaveLogo').addEventListener('click', saveLogo);
    el('lbFilter').addEventListener('click', function (e) {
        var b = e.target.closest('button'); if (!b) return;
        filterCat = b.getAttribute('data-cat');
        Array.prototype.forEach.call(el('lbFilter').children, function (x) { x.classList.toggle('active', x === b); });
        renderTable();
    });
    loadAll();
});

var MIG_URL = '<%= ResolveUrl("~/Users/Admin/Settings/ImageMigration.ashx") %>', migBatch = '';
function fmtBytes(b) { if (b < 1024) return b + ' B'; if (b < 1048576) return (b / 1024).toFixed(1) + ' KB'; return (b / 1048576).toFixed(2) + ' MB'; }
function migCall(action, extra) {
    return fetch(MIG_URL + '?action=' + action + (extra || ''), { method: 'POST', credentials: 'same-origin' }).then(function (r) { return r.json(); });
}
function migShow(text) { el('migOutput').textContent = text; }
function migReport(r) {
    return 'Batch: ' + r.batch + '\nDetected: ' + r.totalDetected + '   Converted: ' + r.converted + '   Failed: ' + r.failed + '   Skipped: ' + r.skipped + '   Rolled back: ' + r.rolledBack +
        '\nOriginal size: ' + fmtBytes(r.originalBytes) + '   New size: ' + fmtBytes(r.newBytes) + '   Saved: ' + fmtBytes(r.savedBytes) + ' (' + r.savedPercent + '%)' +
        '\nDatabase rows updated: ' + r.dbRowsUpdated + (r.remaining ? '\nRemaining: ' + r.remaining : '') +
        (r.problems && r.problems.length ? '\n\nProblems:\n' + r.problems.map(function (p) { return ' - ' + p.path + ': ' + p.status + ' (' + p.reason + ')'; }).join('\n') : '');
}
function migScan() {
    migShow('Scanning...');
    migCall('scan').then(function (res) {
        if (!res.success) { migShow(res.message); return; }
        var d = res.data;
        migShow('WebP engine: ' + (d.engineAvailable ? 'available' : 'NOT available (conversion disabled)') +
            '\nImages to convert to WebP and move into Assets/Images: ' + d.eligible + ' (' + fmtBytes(d.originalBytes) + ')' +
            '\nAlready in the new folders: ' + d.alreadyWebp + '   Bundled defaults skipped: ' + d.bundledDefaults +
            '\nFiles in old folders that no record uses (not touched): ' + d.unreferencedFilesInOldFolders +
            (d.unreferencedSample && d.unreferencedSample.length ? '\n  ' + d.unreferencedSample.slice(0, 15).join('\n  ') : '') +
            '\nReferences to missing files: ' + d.missingFiles + (d.missingSample.length ? '\n  ' + d.missingSample.join('\n  ') : '') + '\n\n' + d.note);
    });
}
function migRun() {
    if (!confirm('Convert existing images to WebP and move them into the new Assets/Images folders now? Originals are kept until you finalize.')) return;
    migBatch = ''; migShow('Converting...');
    (function step() {
        migCall('migrate', '&limit=50' + (migBatch ? '&batch=' + migBatch : '')).then(function (res) {
            if (!res.success) { migShow(res.message); return; }
            migBatch = res.data.batch; migShow(migReport(res.data));
            if (res.data.remaining > 0 && res.data.processedThisCall > 0) step();
            else { el('btnMigFinalize').disabled = false; el('btnMigRollback').disabled = false; }
        });
    })();
}
function migFinalize() {
    if (!migBatch) return;
    if (!confirm('Permanently delete the ORIGINAL image files for this batch? This cannot be undone. Only do this after checking the site.')) return;
    migCall('finalize', '&batch=' + migBatch + '&confirm=yes').then(function (res) {
        migShow(res.success ? 'Originals deleted: ' + res.data.originalsDeleted + ', kept (still referenced): ' + res.data.originalsKept + '\n\n' + migReport(res.data.report) : res.message);
        if (res.success) { el('btnMigFinalize').disabled = true; el('btnMigRollback').disabled = true; }
    });
}
function migRollback() {
    if (!migBatch || !confirm('Roll back this batch and restore the original images?')) return;
    migCall('rollback', '&batch=' + migBatch).then(function (res) {
        migShow(res.success ? 'Reverted: ' + res.data.reverted + '\n\n' + migReport(res.data.report) : res.message);
        if (res.success) { el('btnMigFinalize').disabled = true; el('btnMigRollback').disabled = true; }
    });
}
document.addEventListener('DOMContentLoaded', function () {
    el('btnMigScan').addEventListener('click', migScan);
    el('btnMigRun').addEventListener('click', migRun);
    el('btnMigFinalize').addEventListener('click', migFinalize);
    el('btnMigRollback').addEventListener('click', migRollback);
});
    </script>
</asp:Content>
