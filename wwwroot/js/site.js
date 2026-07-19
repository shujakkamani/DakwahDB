// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// ── Global Halkah/Mohala view filter (cookie-backed) ──────────────
function setFilterCookie(name, value) {
    var d = new Date();
    d.setTime(d.getTime() + 30 * 24 * 60 * 60 * 1000); // 30 days
    document.cookie = name + '=' + encodeURIComponent(value || '') +
        ';expires=' + d.toUTCString() + ';path=/;SameSite=Lax';
}
function applyHalkahMohalaFilter(halkahId, mohalaId) {
    setFilterCookie('fltHalkahId', halkahId || '');
    setFilterCookie('fltMohalaId', mohalaId || '');
    location.reload();
}
function clearHalkahMohalaFilter() {
    applyHalkahMohalaFilter('', '');
}
