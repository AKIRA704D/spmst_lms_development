<%@ Page Title="New Book Record" Language="C#" MasterPageFile="~/Users/MasterPage/admin.Master" AutoEventWireup="true" CodeBehind="bookNew.aspx.cs" Inherits="spmst_lms_development.Users.Staff.Inventory.bookNew" %>

<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <link rel="stylesheet" href="<%= ResolveUrl("~/Assets/Vendor/bootstrap/5.3.3/css/bootstrap.min.css") %>" />
    <link rel="stylesheet" href="../../../Assets/Themes/spamast-theme.css" />
    <style>
        .required-star { color: #dc3545; font-weight: bold; }

        .section-header {
            background-color: var(--sp-paper);
            border-left: 4px solid var(--sp-gold);
            padding: 0.5rem 1rem;
            font-weight: 700;
            text-transform: uppercase;
            font-size: 0.75rem;
            color: var(--sp-green-900);
            margin-bottom: 1.25rem;
            border-radius: 0 var(--sp-radius) var(--sp-radius) 0;
        }

        .form-label {
            font-size: 0.7rem;
            font-weight: 700;
            text-transform: uppercase;
            color: var(--sp-green-900);
            margin-bottom: 0.25rem;
            letter-spacing: 0.02em;
        }

        .btn-primary-custom {
            background-color: var(--sp-green-700);
            border: 1px solid var(--sp-green-700);
            color: #fff;
        }
        .btn-primary-custom:hover,
        .btn-primary-custom:focus {
            background-color: var(--sp-green-800);
            border-color: var(--sp-green-800);
            color: #fff;
        }
        .btn-outline-secondary {
            border-color: var(--sp-line);
            color: var(--sp-green-900);
        }
        .btn-outline-secondary:hover {
            background-color: var(--sp-green-900);
            border-color: var(--sp-green-900);
            color: #fff;
        }

        .form-control:focus,
        .form-select:focus {
            border-color: var(--sp-gold);
            box-shadow: 0 0 0 0.2rem rgba(212, 160, 23, 0.25);
        }

        .full-width-header {
            background-color: var(--sp-green-900);
            color: #fff;
            padding: 0.75rem 1.5rem;
            display: flex;
            justify-content: space-between;
            align-items: center;
        }
        .full-width-header h2 { font-family: var(--sp-serif); }

        .form-body-container {
            max-width: var(--sp-wrap);
            margin: 0 auto;
            padding: 1.5rem;
            background: var(--sp-paper);
            min-height: calc(100vh - 70px);
            overflow-y: auto;
            font-family: var(--sp-sans);
            color: var(--sp-ink);
        }

        .cover-card {
            background: #fff;
            border: 1px solid var(--sp-line);
            border-radius: var(--sp-radius);
            padding: 1rem;
            box-shadow: 0 1px 3px rgba(11, 61, 44, 0.06);
            position: sticky;
            top: 1rem;
        }
        .cover-image {
            width: 100%;
            aspect-ratio: 2 / 3;
            object-fit: contain;
            background: #f1f3f1;
            border: 1px solid var(--sp-line);
            border-radius: 4px;
            display: block;
        }
        .cover-caption {
            text-align: center;
            font-size: 0.7rem;
            color: var(--sp-green-900);
            margin-top: 0.5rem;
            text-transform: uppercase;
            letter-spacing: 0.5px;
            font-weight: 600;
        }

        /* School-logo fallback: the logo is shown whole, centred, never stretched or cropped. */
        .cover-image.is-logo {
            padding: 16%;
            background: #fff;
            object-fit: contain;
        }
        .cover-note {
            text-align: center;
            font-size: 0.68rem;
            color: #6b7280;
            margin-top: 0.25rem;
            min-height: 1em;
        }

        /* ISBN / ISSN lookup status panel */
        .lms-status {
            display: none;
            align-items: flex-start;
            gap: 0.6rem;
            padding: 0.6rem 0.85rem;
            border: 1px solid var(--sp-line);
            border-left-width: 4px;
            border-radius: 6px;
            background: #fff;
            font-size: 0.85rem;
        }
        .lms-status.is-visible { display: flex; }
        .lms-status .lms-status__icon { flex: 0 0 auto; line-height: 1.4; }
        .lms-status .lms-status__body { flex: 1 1 auto; min-width: 0; }
        .lms-status .lms-status__msg { font-weight: 600; }
        .lms-status .lms-status__detail { color: #4b5563; font-size: 0.78rem; margin-top: 0.15rem; overflow-wrap: anywhere; }
        .lms-status .lms-status__retry { flex: 0 0 auto; }
        .lms-status--busy    { border-left-color: #6b7280; }
        .lms-status--info    { border-left-color: #0d6efd; }
        .lms-status--success { border-left-color: #198754; background: #f3faf6; }
        .lms-status--success .lms-status__icon { color: #198754; }
        .lms-status--warning { border-left-color: #d99a00; background: #fffaf0; }
        .lms-status--warning .lms-status__icon { color: #b7791f; }
        .lms-status--error   { border-left-color: #dc3545; background: #fff5f5; }
        .lms-status--error .lms-status__icon { color: #dc3545; }

        /* Fields filled by the lookup stay highlighted until the librarian edits them. */
        .form-control.lms-autofilled, .form-select.lms-autofilled {
            border-color: #d99a00;
            background-color: #fffdf3;
        }

        @media (max-width: 991.98px) {
            .cover-card { position: static; max-width: 260px; margin: 0 auto 1.5rem; }
        }
        @media (max-width: 575.98px) {
            .form-body-container { padding: 1rem; }
            .cover-card { max-width: 200px; }
            .btn { min-height: 44px; }
            .form-control, .form-select { font-size: 16px; }
        }

        html, body { overflow-x: hidden; }
    </style>

    <script type="text/javascript">
        function showSweetAlert(title, message, icon, isMismatch) {
            const mismatchMode = (isMismatch === true || isMismatch === 'true');
            Swal.fire({
                title: title,
                html: message.replace(/\n/g, '<br>'),
                icon: icon,
                showCancelButton: mismatchMode,
                showConfirmButton: true,
                confirmButtonText: mismatchMode ? 'Update Existing Record' : 'OK',
                cancelButtonText: mismatchMode ? 'Stop & Verify' : '',
                confirmButtonColor: '#14532d',
                cancelButtonColor: '#d33',
                reverseButtons: true,
                allowOutsideClick: !mismatchMode
            }).then((result) => {
                if (mismatchMode && result.isConfirmed) {
                    document.getElementById('<%= hfForceUpdate.ClientID %>').value = "true";
                    document.getElementById('<%= btnSave.ClientID %>').click();
                } else if (mismatchMode && result.dismiss === Swal.DismissReason.cancel) {
                    document.getElementById('<%= hfForceUpdate.ClientID %>').value = "false";
                    document.getElementById('<%= txtISBN.ClientID %>').focus();
                }
            });
        }

        function formatISBN(input) {
            let val = input.value.replace(/[^0-9X]/gi, '').toUpperCase();
            let out = '';
            if (val.length <= 10) {
                for (let i = 0; i < val.length; i++) {
                    if (i === 1 || i === 4 || i === 9) out += '-';
                    out += val[i];
                }
            } else {
                for (let i = 0; i < val.length; i++) {
                    if (i === 3 || i === 4 || i === 7 || i === 12) out += '-';
                    out += val[i];
                }
            }
            input.value = out.substring(0, 17);
        }

        function formatISSN(input) {
            let val = input.value.replace(/[^0-9X]/gi, '').toUpperCase();
            let out = '';
            for (let i = 0; i < val.length; i++) {
                if (i === 4) out += '-';
                out += val[i];
            }
            input.value = out.substring(0, 9);
        }

        function validateAccession() {
            var accessionField = document.getElementById('<%= txtAccession.ClientID %>');
            var accession = accessionField.value.trim();
            if (accession === '') {
                Swal.fire({ icon: 'warning', title: 'Validation Error', text: 'Accession Number is required.', confirmButtonColor: '#14532d' });
                accessionField.focus();
                return false;
            }
            accessionField.value = accession.toUpperCase();
            return true;
        }

        document.addEventListener('DOMContentLoaded', function () {
            var isbnField = document.getElementById('<%= txtISBN.ClientID %>');
            var issnField = document.getElementById('<%= txtISSN.ClientID %>');
            if (isbnField) {
                isbnField.addEventListener('keypress', function (e) {
                    if (e.key === 'Enter') { e.preventDefault(); document.getElementById('<%= btnCheckISBN.ClientID %>').click(); }
                });
            }
            if (issnField) {
                issnField.addEventListener('keypress', function (e) {
                    if (e.key === 'Enter') { e.preventDefault(); document.getElementById('<%= btnCheckISSN.ClientID %>').click(); }
                });
            }
        });

        // ====================================================================
        // ISBN / ISSN automatic metadata lookup (Add New Book)
        // Server side: bookNew.aspx.cs -> TryHandleLookupRequest (JSON over GET).
        // ====================================================================
        var LmsBookLookup = (function () {
            'use strict';

            var IDS = {
                isbn: '<%= txtISBN.ClientID %>',
                issn: '<%= txtISSN.ClientID %>',
                cover: '<%= imgCover.ClientID %>',
                fields: {
                    title: '<%= txtTitle.ClientID %>',
                    authors: '<%= txtAuthors.ClientID %>',
                    volume: '<%= txtVolume.ClientID %>',
                    issue: '<%= txtIssue.ClientID %>',
                    series: '<%= txtSeries.ClientID %>',
                    publisher: '<%= txtPublisher.ClientID %>',
                    place: '<%= txtPlace.ClientID %>',
                    edition: '<%= txtEdition.ClientID %>',
                    pubYear: '<%= txtPubYear.ClientID %>',
                    copyright: '<%= txtCopyright.ClientID %>',
                    pages: '<%= txtPages.ClientID %>',
                    height: '<%= txtHeight.ClientID %>',
                    width: '<%= txtWidth.ClientID %>',
                    material: '<%= txtMaterial.ClientID %>',
                    description: '<%= txtDescription.ClientID %>',
                    genre: '<%= txtGenre.ClientID %>',
                    itemType: '<%= txtItemType.ClientID %>',
                    callNumber: '<%= txtCallNumber.ClientID %>',
                    dewey: '<%= txtDewey.ClientID %>'
                }
            };

            var LABELS = {
                title: 'Book Title', authors: 'Authors', volume: 'Volume No.', issue: 'Issue No.', series: 'Series',
                publisher: 'Publisher', place: 'Place of Publication', edition: 'Edition', pubYear: 'Publication Year',
                copyright: 'Copyright Year', pages: 'Pages', height: 'Height', width: 'Width',
                material: 'Accompanying Material', description: 'Description', genre: 'Genre', itemType: 'Item Type',
                callNumber: 'Call Number', dewey: 'Dewey Decimal'
            };

            var MSG = {
                validating: 'Validating ISBN/ISSN...',
                searching: 'Searching book information...',
                success: 'Book information retrieved successfully.',
                partial: 'Partial information retrieved. Please review the remaining fields.',
                notfound: 'No matching record found. Please enter the information manually.',
                unavailable: 'Unable to connect to the metadata service. Please try again.',
                expired: 'Your session has expired. Please sign in again.'
            };

            var STORE_KEY = 'lmsBookNewLookup.v1';
            var REQUEST_TIMEOUT_MS = 25000;

            var st = {
                seq: 0, ctrl: null, inflightKey: '', appliedKey: '', lastKind: 'isbn',
                auto: {},               // field -> value that the lookup wrote (and the user has not edited)
                coverFromLookup: false, coverToken: 0, lastCover: null,
                timers: { isbn: null, issn: null }
            };

            function $(id) { return document.getElementById(id); }
            function fieldEl(k) { return $(IDS.fields[k]); }

            // ---------------- identifier rules (same as the server) ----------------
            function norm(raw) {
                var s = String(raw || '').trim().replace(/^(?:isbn(?:-?1[03])?|e?-?issn|p-?issn)\s*[:#]?\s*/i, '');
                return s.replace(/[^0-9Xx]/g, '').toUpperCase();
            }
            function isbn10ok(s) {
                if (!/^\d{9}[\dX]$/.test(s)) return false;
                var sum = 0;
                for (var i = 0; i < 10; i++) sum += (s[i] === 'X' ? 10 : +s[i]) * (10 - i);
                return sum % 11 === 0;
            }
            function isbn13ok(s) {
                if (!/^97[89]\d{10}$/.test(s)) return false;
                var sum = 0;
                for (var i = 0; i < 12; i++) sum += (+s[i]) * (i % 2 === 0 ? 1 : 3);
                return (10 - sum % 10) % 10 === +s[12];
            }
            function issnOk(s) {
                if (!/^\d{7}[\dX]$/.test(s)) return false;
                var sum = 0;
                for (var i = 0; i < 7; i++) sum += (+s[i]) * (8 - i);
                var c = (11 - sum % 11) % 11;
                return s[7] === (c === 10 ? 'X' : String(c));
            }
            function validate(kind, s) {
                if (kind === 'isbn') {
                    if (s.length === 10) return isbn10ok(s) ? { ok: true } : { ok: false, error: 'Invalid ISBN-10: the check digit does not match. Please re-check the number.' };
                    if (s.length === 13) return isbn13ok(s) ? { ok: true } : { ok: false, error: 'Invalid ISBN-13: the check digit does not match. Please re-check the number.' };
                    if (s.length === 8 && issnOk(s)) return { ok: false, wrong: true, error: 'That looks like an ISSN, not an ISBN. Please enter it in the ISSN field.' };
                    return { ok: false, error: 'An ISBN must have 10 or 13 digits.' };
                }
                if (s.length === 8) return issnOk(s) ? { ok: true } : { ok: false, error: 'Invalid ISSN: the check digit does not match. Please re-check the number.' };
                if ((s.length === 10 && isbn10ok(s)) || (s.length === 13 && isbn13ok(s)))
                    return { ok: false, wrong: true, error: 'That looks like an ISBN, not an ISSN. Please enter it in the ISBN field.' };
                return { ok: false, error: 'An ISSN must have 8 characters (e.g. 1234-5678).' };
            }

            // ---------------- status panel ----------------
            var ICONS = { busy: '', success: 'fa-check-circle', warning: 'fa-exclamation-triangle', error: 'fa-times-circle', info: 'fa-info-circle' };

            function setStatus(type, message, details, opts) {
                var box = $('lmsLookupStatus');
                if (!box) return;
                if (type === 'idle') { box.className = 'lms-status'; return; }
                opts = opts || {};
                box.className = 'lms-status is-visible lms-status--' + type;
                var icon = $('lmsLookupIcon');
                icon.className = '';
                icon.innerHTML = '';
                if (type === 'busy') {
                    var sp = document.createElement('span');
                    sp.className = 'spinner-border spinner-border-sm';
                    sp.setAttribute('aria-hidden', 'true');
                    icon.appendChild(sp);
                } else {
                    var i = document.createElement('i');
                    i.className = 'fas ' + (ICONS[type] || ICONS.info);
                    icon.appendChild(i);
                }
                $('lmsLookupMsg').textContent = message || '';
                var d = $('lmsLookupDetail');
                d.innerHTML = '';
                (details || []).forEach(function (line) {
                    if (!line) return;
                    var div = document.createElement('div');
                    div.textContent = line;       // textContent only: API data is never interpreted as HTML
                    d.appendChild(div);
                });
                $('lmsLookupRetry').style.display = opts.retry ? '' : 'none';
            }

            // ---------------- persistence across the Check postback ----------------
            function persist() {
                try {
                    sessionStorage.setItem(STORE_KEY, JSON.stringify({ key: st.appliedKey, auto: st.auto, cover: st.lastCover }));
                } catch (e) { /* storage unavailable: nothing is lost except convenience */ }
            }
            function currentKey() {
                var ib = norm(($(IDS.isbn) || {}).value);
                if (ib && validate('isbn', ib).ok) return 'isbn:' + ib;
                var is = norm(($(IDS.issn) || {}).value);
                if (is && validate('issn', is).ok) return 'issn:' + is;
                return '';
            }
            function restore() {
                var saved = null;
                try { saved = JSON.parse(sessionStorage.getItem(STORE_KEY) || 'null'); } catch (e) { saved = null; }
                if (!saved || !saved.key || saved.key !== currentKey()) return;
                st.appliedKey = saved.key;
                Object.keys(saved.auto || {}).forEach(function (k) {
                    var el = fieldEl(k);
                    if (el && el.value === saved.auto[k]) { st.auto[k] = saved.auto[k]; el.classList.add('lms-autofilled'); }
                });
                if (saved.cover && saved.cover.url) showCover(saved.cover.url, saved.cover.source);
            }

            // ---------------- cover preview (never empty, never broken) ----------------
            function setCoverNote(text) { var n = $('lmsCoverNote'); if (n) n.textContent = text || ''; }

            function showLogo(note) {
                var img = $(IDS.cover);
                if (!img) return;
                st.coverToken++;
                var logo = img.getAttribute('data-logo');
                if (logo && img.getAttribute('src') !== logo) img.src = logo;
                img.classList.add('is-logo');
                img.alt = 'School logo (no book cover available)';
                setCoverNote(note || 'No book cover available — showing the school logo');
                st.coverFromLookup = false;
                st.lastCover = null;
            }

            function showCover(url, source) {
                var img = $(IDS.cover);
                if (!img) return;
                var token = ++st.coverToken;
                var probe = new Image();
                probe.referrerPolicy = 'no-referrer';
                probe.onload = function () {
                    if (token !== st.coverToken) return;                       // a newer lookup took over
                    if (probe.naturalWidth < 30 || probe.naturalHeight < 30) { showLogo('Cover unavailable — showing the school logo'); return; }
                    img.src = url;
                    img.classList.remove('is-logo');
                    img.alt = 'Book cover';
                    st.coverFromLookup = true;
                    st.lastCover = { url: url, source: source };
                    setCoverNote('Cover from ' + source);
                    persist();
                };
                probe.onerror = function () {
                    if (token !== st.coverToken) return;
                    showLogo('The cover could not be loaded — showing the school logo');
                    persist();
                };
                probe.src = url;
            }

            // ---------------- form filling ----------------
            function clearAuto() {
                Object.keys(st.auto).forEach(function (k) {
                    var el = fieldEl(k);
                    if (el && el.value === st.auto[k]) el.value = '';      // only values the lookup wrote and the user never touched
                    if (el) el.classList.remove('lms-autofilled');
                });
                st.auto = {};
            }

            function fill(fields) {
                var filled = [], kept = [];
                Object.keys(IDS.fields).forEach(function (k) {
                    var v = fields && fields[k];
                    if (!v) return;                                        // empty API values never touch the form
                    var el = fieldEl(k);
                    if (!el) return;
                    var cur = (el.value || '').trim();
                    var ownedByLookup = Object.prototype.hasOwnProperty.call(st.auto, k) && el.value === st.auto[k];
                    if (cur === '' || ownedByLookup) {
                        el.value = v;
                        st.auto[k] = v;
                        el.classList.add('lms-autofilled');
                        filled.push(k);
                    } else if (cur !== v) {
                        kept.push(k);                                      // the librarian's own entry wins
                    }
                });
                return { filled: filled, kept: kept };
            }

            function names(keys) { return keys.map(function (k) { return LABELS[k] || k; }).join(', '); }

            // ---------------- request flow ----------------
            function cancelInflight() {
                if (st.ctrl) { try { st.ctrl.abort(); } catch (e) { } }
                st.ctrl = null;
                st.inflightKey = '';
            }

            function apply(kind, key, data) {
                var KIND = kind.toUpperCase();
                switch (data.status) {
                    case 'auth':
                        setStatus('error', data.message || MSG.expired, [], { retry: false });
                        return;
                    case 'invalid':
                    case 'wrongfield':
                        setStatus('error', data.message || 'Invalid ' + KIND + '.', [], { retry: false });
                        return;
                    case 'exists':
                        setStatus('warning', 'This ' + KIND + ' is already in the catalog: "' + (data.existingTitle || '') + '".',
                            ['Click Check to load the existing record and add another copy.'], { retry: false });
                        return;
                    case 'unavailable':
                        setStatus('error', MSG.unavailable,
                            [data.rateLimited ? 'The service is busy right now; wait a moment before retrying.' : '',
                                'You can keep encoding this book manually.'], { retry: true });
                        return;
                    case 'notfound':
                        setStatus('warning', MSG.notfound,
                            [(data.unavailableSources && data.unavailableSources.length) ? 'No response from: ' + data.unavailableSources.join(', ') + '.' : ''],
                            { retry: true });
                        return;
                    case 'found':
                    case 'partial':
                        break;
                    default:
                        setStatus('error', MSG.unavailable, [], { retry: true });
                        return;
                }

                st.appliedKey = key;
                var res = fill(data.fields || {});
                if (data.cover && data.cover.url) showCover(data.cover.url, data.cover.source || 'the metadata service');
                else showLogo('No book cover available — showing the school logo');

                var details = [];
                if (res.filled.length) details.push('Filled: ' + names(res.filled) + '.');
                if (res.kept.length) details.push('Kept your own entry for: ' + names(res.kept) + '.');
                if (data.sources && data.sources.length) details.push('Sources: ' + data.sources.join(', ') + '.');
                if (data.missing && data.missing.length) details.push('Not available from the sources: ' + names(data.missing) + '.');
                if (data.unavailableSources && data.unavailableSources.length) details.push('No response from: ' + data.unavailableSources.join(', ') + '.');
                (data.notes || []).forEach(function (n) { details.push(n); });
                if (res.filled.length) details.push('Auto-filled fields are highlighted. Please verify them before saving.');

                setStatus(data.status === 'found' ? 'success' : 'warning', data.status === 'found' ? MSG.success : MSG.partial, details,
                    { retry: data.status !== 'found' });
                persist();
            }

            function start(kind, id, key) {
                if (st.appliedKey && st.appliedKey !== key) {             // a different book: drop the previous book's values
                    clearAuto();
                    if (st.coverFromLookup) showLogo();
                    st.appliedKey = '';
                    persist();
                }
                cancelInflight();
                var mySeq = ++st.seq;
                st.lastKind = kind;
                st.inflightKey = key;
                var ctrl = (typeof AbortController !== 'undefined') ? new AbortController() : null;
                st.ctrl = ctrl;
                var timedOut = false;
                var guard = setTimeout(function () { timedOut = true; if (ctrl) ctrl.abort(); }, REQUEST_TIMEOUT_MS);

                setStatus('busy', MSG.validating, [], { retry: false });
                setTimeout(function () {
                    if (mySeq === st.seq && st.inflightKey === key) setStatus('busy', MSG.searching, [], { retry: false });
                }, 200);

                var url = window.location.pathname + '?kind=' + encodeURIComponent(kind) + '&id=' + encodeURIComponent(id);
                var opts = { method: 'GET', headers: { 'X-Lms-Lookup': '1', 'Accept': 'application/json' }, credentials: 'same-origin', cache: 'no-store' };
                if (ctrl) opts.signal = ctrl.signal;

                fetch(url, opts)
                    .then(function (r) {
                        if (r.redirected) { var e = new Error('session'); e.session = true; throw e; }
                        return r.json();
                    })
                    .then(function (data) {
                        if (mySeq !== st.seq) return;                      // outdated response: ignore
                        apply(kind, key, data);
                    })
                    .catch(function (err) {
                        if (mySeq !== st.seq) return;
                        if (err && err.session) { setStatus('error', MSG.expired, [], { retry: false }); return; }
                        setStatus('error', MSG.unavailable, [timedOut ? 'The request took too long.' : '', 'You can keep encoding this book manually.'], { retry: true });
                    })
                    .then(function () {
                        clearTimeout(guard);
                        if (mySeq === st.seq) { st.inflightKey = ''; st.ctrl = null; }
                    });
            }

            function onCleared(kind) {
                var mine = st.appliedKey.indexOf(kind + ':') === 0 || st.inflightKey.indexOf(kind + ':') === 0;
                if (mine) {
                    cancelInflight();
                    st.seq++;
                    clearAuto();
                    if (st.coverFromLookup) showLogo();
                    st.appliedKey = '';
                    persist();
                }
                setStatus('idle');
            }

            function check(kind, force, final) {
                var el = $(IDS[kind]);
                if (!el) return;
                var cleaned = norm(el.value);
                if (!cleaned) { onCleared(kind); return; }

                if (kind === 'issn' && !force) {                           // an ISBN record takes priority over a series ISSN
                    var ib = norm(($(IDS.isbn) || {}).value);
                    if (ib && validate('isbn', ib).ok) return;
                }
                var v = validate(kind, cleaned);
                if (!force && !final && !v.wrong) {                        // still typing: stay quiet until the length is plausible
                    var min = kind === 'isbn' ? 10 : 8;
                    if (cleaned.length < min) return;
                    if (kind === 'isbn' && (cleaned.length === 11 || cleaned.length === 12)) return;
                }
                if (!v.ok) {
                    // A 10-digit entry may just be the start of an ISBN-13: only complain once it is final.
                    if (!force && !final && !v.wrong && cleaned.length !== (kind === 'isbn' ? 13 : 8)) return;
                    cancelInflight();
                    st.seq++;
                    setStatus('error', v.error, [], { retry: false });     // no API request is made
                    return;
                }
                var key = kind + ':' + cleaned;
                if (st.inflightKey === key) return;                        // same identifier already being searched
                if (!force && st.appliedKey === key) return;               // already applied
                start(kind, cleaned, key);
            }

            function schedule(kind) {
                var el = $(IDS[kind]);
                if (!el) return;
                clearTimeout(st.timers[kind]);
                var len = norm(el.value).length;
                if (len === 0) { onCleared(kind); return; }
                st.timers[kind] = setTimeout(function () { check(kind, false, false); }, len === 10 ? 1400 : 650);
            }

            function init() {
                var isbn = $(IDS.isbn), issn = $(IDS.issn);
                if (isbn) {
                    isbn.addEventListener('input', function () { schedule('isbn'); });
                    isbn.addEventListener('blur', function () { clearTimeout(st.timers.isbn); check('isbn', false, true); });
                }
                if (issn) {
                    issn.addEventListener('input', function () { schedule('issn'); });
                    issn.addEventListener('blur', function () { clearTimeout(st.timers.issn); check('issn', false, true); });
                }
                var retry = $('lmsLookupRetry');
                if (retry) retry.addEventListener('click', function () { check(st.lastKind, true, true); });

                // A manual edit takes the field out of the lookup's hands for good.
                var byId = {};
                Object.keys(IDS.fields).forEach(function (k) { byId[IDS.fields[k]] = k; });
                document.addEventListener('input', function (e) {
                    var k = e.target && byId[e.target.id];
                    if (!k || !e.isTrusted) return;
                    if (Object.prototype.hasOwnProperty.call(st.auto, k)) { delete st.auto[k]; persist(); }
                    e.target.classList.remove('lms-autofilled');
                });

                var img = $(IDS.cover);
                if (img && img.classList.contains('is-logo')) setCoverNote('No book cover available — showing the school logo');
                restore();
            }

            document.addEventListener('DOMContentLoaded', init);

            return {
                run: function (kind, force) { check(kind === 'issn' ? 'issn' : 'isbn', !!force, true); },
                retry: function () { check(st.lastKind, true, true); },
                _test: { norm: norm, validate: validate, state: st, fill: fill, apply: apply, showCover: showCover }
            };
        })();
    </script>
</asp:Content>

<asp:Content ID="Content2" ContentPlaceHolderID="MainContent" runat="server">
    <asp:HiddenField ID="hfForceUpdate" runat="server" Value="false" />

    <div class="full-width-header">
        <h2 class="h4 mb-0 fw-bold"><i class="fas fa-book-medical text-warning me-2"></i>New Book Record</h2>
        <asp:LinkButton ID="btnClose" runat="server" OnClick="BtnExit_Click" CssClass="btn-close btn-close-white" />
    </div>

    <div class="form-body-container">
        <div class="row g-4">

            <div class="col-12 col-md-4 col-lg-3">
                <div class="cover-card">
                    <asp:Image ID="imgCover" runat="server"
                               AlternateText="Book Cover"
                               CssClass="cover-image is-logo" />
                    <div class="cover-caption">Book Cover</div>
                    <div id="lmsCoverNote" class="cover-note" aria-live="polite"></div>
                </div>
            </div>

            <div class="col-12 col-md-8 col-lg-9">
                <div class="row g-4">

                    <div class="col-12">
                        <div class="section-header">1. Identification</div>
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Accession Number <span class="required-star">*</span></label>
                        <asp:TextBox ID="txtAccession" runat="server" CssClass="form-control" placeholder="e.g. LIB-2023-001" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Item Type</label>
                        <asp:TextBox ID="txtItemType" runat="server" CssClass="form-control" placeholder="e.g. Book, Journal" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Genre</label>
                        <asp:TextBox ID="txtGenre" runat="server" CssClass="form-control" placeholder="e.g. Fiction" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Call Number <span class="required-star">*</span></label>
                        <asp:TextBox ID="txtCallNumber" runat="server" CssClass="form-control" placeholder="e.g. QA76.73 .C154 2023" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Dewey Decimal <span class="required-star">*</span></label>
                        <asp:TextBox ID="txtDewey" runat="server" CssClass="form-control" placeholder="e.g. 005.133" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">ISBN <span class="required-star">*</span></label>
                        <div class="input-group">
                            <asp:TextBox ID="txtISBN" runat="server" CssClass="form-control" placeholder="0123-4-567-89101-2" onkeyup="formatISBN(this)" />
                            <asp:Button ID="btnCheckISBN" runat="server" Text="Check" OnClick="CheckExistingResource" CssClass="btn btn-outline-secondary" UseSubmitBehavior="false" />
                        </div>
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">ISSN</label>
                        <div class="input-group">
                            <asp:TextBox ID="txtISSN" runat="server" CssClass="form-control" placeholder="1234-5678" onkeyup="formatISSN(this)" />
                            <asp:Button ID="btnCheckISSN" runat="server" Text="Check" OnClick="CheckExistingResource" CssClass="btn btn-outline-secondary" UseSubmitBehavior="false" />
                        </div>
                    </div>

                    <div class="col-12">
                        <div id="lmsLookupStatus" class="lms-status" role="status" aria-live="polite">
                            <span id="lmsLookupIcon" class="lms-status__icon"></span>
                            <div class="lms-status__body">
                                <div id="lmsLookupMsg" class="lms-status__msg"></div>
                                <div id="lmsLookupDetail" class="lms-status__detail"></div>
                            </div>
                            <button type="button" id="lmsLookupRetry" class="btn btn-sm btn-outline-secondary lms-status__retry" style="display:none">Retry</button>
                        </div>
                    </div>

                    <div class="col-12 mt-4">
                        <div class="section-header">2. Bibliographic Details</div>
                    </div>
                    <div class="col-md-6">
                        <label class="form-label">Book Title <span class="required-star">*</span></label>
                        <asp:TextBox ID="txtTitle" runat="server" CssClass="form-control" />
                    </div>
                    <div class="col-md-6">
                        <label class="form-label">Authors</label>
                        <asp:TextBox ID="txtAuthors" runat="server" CssClass="form-control" placeholder="Separate multiple with commas" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Volume No.</label>
                        <asp:TextBox ID="txtVolume" runat="server" CssClass="form-control" placeholder="e.g. Vol. 1" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Issue No.</label>
                        <asp:TextBox ID="txtIssue" runat="server" CssClass="form-control" placeholder="e.g. No. 3" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Series</label>
                        <asp:TextBox ID="txtSeries" runat="server" CssClass="form-control" placeholder="e.g. Springer Series" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Section</label>
                        <asp:DropDownList ID="ddlSection" runat="server" CssClass="form-select mb-2"></asp:DropDownList>
                        <asp:TextBox ID="txtNewSection" runat="server" CssClass="form-control mt-1" placeholder="Or add new section" />
                    </div>

                    <div class="col-12 mt-4">
                        <div class="section-header">3. Publication Details</div>
                    </div>
                    <div class="col-sm-6 col-lg-4">
                        <label class="form-label">Publisher Name</label>
                        <asp:TextBox ID="txtPublisher" runat="server" CssClass="form-control" />
                    </div>
                    <div class="col-sm-6 col-lg-4">
                        <label class="form-label">Place of Publication</label>
                        <asp:TextBox ID="txtPlace" runat="server" CssClass="form-control" placeholder="e.g. New York" />
                    </div>
                    <div class="col-sm-6 col-lg-4">
                        <label class="form-label">Edition</label>
                        <asp:TextBox ID="txtEdition" runat="server" CssClass="form-control" placeholder="e.g. 3rd Edition" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Publication Year</label>
                        <asp:TextBox ID="txtPubYear" runat="server" CssClass="form-control" TextMode="Number" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Copyright Year</label>
                        <asp:TextBox ID="txtCopyright" runat="server" CssClass="form-control" TextMode="Number" />
                    </div>

                    <div class="col-12 mt-4">
                        <div class="section-header">4. Physical Description</div>
                    </div>
                    <div class="col-sm-6 col-lg-4">
                        <label class="form-label">Pages</label>
                        <asp:TextBox ID="txtPages" runat="server" CssClass="form-control" placeholder="e.g. xii, 345" />
                    </div>
                    <div class="col-sm-3 col-lg-2">
                        <label class="form-label">Height (cm)</label>
                        <asp:TextBox ID="txtHeight" runat="server" CssClass="form-control" TextMode="Number" step="0.01" />
                    </div>
                    <div class="col-sm-3 col-lg-2">
                        <label class="form-label">Width (cm)</label>
                        <asp:TextBox ID="txtWidth" runat="server" CssClass="form-control" TextMode="Number" step="0.01" />
                    </div>
                    <div class="col-sm-12 col-lg-4">
                        <label class="form-label">Accompanying Material</label>
                        <asp:TextBox ID="txtMaterial" runat="server" CssClass="form-control" placeholder="e.g. CD-ROM" />
                    </div>
                    <div class="col-12">
                        <label class="form-label">Description</label>
                        <asp:TextBox ID="txtDescription" runat="server" CssClass="form-control" TextMode="MultiLine" Rows="3" placeholder="Book summary or notes" />
                    </div>

                    <div class="col-12 mt-4">
                        <div class="section-header">5. Copy Information</div>
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Binding Type <span class="required-star">*</span></label>
                        <asp:DropDownList ID="ddlBinding" runat="server" CssClass="form-select mb-2"></asp:DropDownList>
                        <asp:TextBox ID="txtNewBinding" runat="server" CssClass="form-control mt-1" placeholder="Or add new binding" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Campus</label>
                        <asp:DropDownList ID="ddlCampus" runat="server" CssClass="form-select mb-2"></asp:DropDownList>
                        <div class="input-group">
                            <asp:TextBox ID="txtNewCampus" runat="server" CssClass="form-control" placeholder="Or add new campus" />
                            <asp:Button ID="btnAddCampus" runat="server" Text="Add" OnClick="BtnAddCampus_Click"
                                        CssClass="btn btn-outline-secondary" UseSubmitBehavior="false" CausesValidation="false" />
                        </div>
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Specific Location</label>
                        <asp:TextBox ID="txtSpecificLocation" runat="server" CssClass="form-control" placeholder="e.g. Shelf 4" />
                    </div>
                    <div class="col-sm-6 col-lg-3">
                        <label class="form-label">Status Condition <span class="required-star">*</span></label>
                        <asp:DropDownList ID="ddlCondition" runat="server" CssClass="form-select">
                            <asp:ListItem Text="-- Choose --" Value="" />
                            <asp:ListItem Text="Good" Value="Good" />
                            <asp:ListItem Text="Damage" Value="Damage" />
                        </asp:DropDownList>
                    </div>
                    <div class="col-12">
                        <label class="form-label">Remarks</label>
                        <asp:TextBox ID="txtRemarks" runat="server" CssClass="form-control" TextMode="MultiLine" Rows="2" />
                    </div>

                    <div class="col-12 mt-4 d-flex flex-wrap justify-content-end gap-3">
                        <asp:LinkButton ID="btnCancel" runat="server" OnClick="BtnExit_Click" CssClass="btn btn-outline-secondary px-4">
                            <i class="fas fa-times me-1"></i> Cancel
                        </asp:LinkButton>
                        <asp:LinkButton ID="btnSave" runat="server" OnClick="BtnSave_Click" OnClientClick="return validateAccession();" CssClass="btn btn-primary-custom px-5">
                            <i class="fas fa-save me-1"></i> Save Record
                        </asp:LinkButton>
                    </div>

                </div>
            </div>

        </div>
    </div>

</asp:Content>