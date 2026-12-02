/* SPAMAST LMS - shared avatar helper (no dependencies, works offline).
   Mirrors ProfileHelper.GetInitials on the server: first word + last word.
   SpAvatar.html(photoUrl, name, cssClass) -> real photo, or initials when there is no photo / it fails to load.
   Never produces a broken image, a logo, or a book icon. */
(function (w) {
    'use strict';

    function esc(s) {
        return String(s == null ? '' : s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
    }

    function isLetter(c) { return c.toLowerCase() !== c.toUpperCase(); }

    function firstLetter(word) {
        for (var i = 0; i < word.length; i++) if (isLetter(word.charAt(i))) return word.charAt(i);
        return '';
    }

    function initials(name) {
        var parts = String(name == null ? '' : name).split(/\s+/).filter(function (p) { return firstLetter(p) !== ''; });
        if (parts.length === 0) return '?';
        // Ignore trailing name suffixes (Jr., Sr., II, III, IV) so "John Santos Jr." -> JS.
        while (parts.length > 2 && /^(jr|sr|ii|iii|iv|v)$/.test(parts[parts.length - 1].replace(/[^A-Za-z]/g, '').toLowerCase())) parts.pop();
        if (parts.length === 1) {
            var letters = parts[0].split('').filter(isLetter).join('');
            return letters.substring(0, 2).toUpperCase();
        }
        return (firstLetter(parts[0]) + firstLetter(parts[parts.length - 1])).toUpperCase();
    }

    function html(photoUrl, name, cssClass) {
        var i = esc(initials(name)), c = esc(cssClass || '');
        if (!photoUrl) return '<span class="sp-avatar-initials ' + c + '" aria-hidden="true">' + i + '</span>';
        return '<img class="sp-avatar-img ' + c + '" src="' + esc(photoUrl) + '" alt="" loading="lazy" decoding="async"' +
            ' data-initials="' + i + '" data-css="' + c + '" onerror="SpAvatar.fail(this)" />';
    }

    function fail(img) {
        img.onerror = null;
        var s = document.createElement('span');
        s.className = 'sp-avatar-initials ' + (img.getAttribute('data-css') || '');
        s.setAttribute('aria-hidden', 'true');
        s.textContent = img.getAttribute('data-initials') || '?';
        if (img.parentNode) img.parentNode.replaceChild(s, img);
    }

    w.SpAvatar = { initials: initials, html: html, fail: fail };
})(window);
