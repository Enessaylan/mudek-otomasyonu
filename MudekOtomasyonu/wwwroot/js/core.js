'use strict';
/* MÜDEK Akreditasyon Karar Destek Otomasyonu · © 2026 Enes Saylan · Tüm hakları saklıdır. */

// Geliştirici konsolunu (F12) açanlar için imza
console.log('%cMÜDEK OS%c  Akreditasyon Karar Destek Otomasyonu\n%cGeliştiren: Enes Saylan · Selçuk Üniversitesi Teknoloji Fakültesi · 2026',
    'background:#4f46e5;color:#fff;font-weight:700;padding:3px 8px;border-radius:4px', 'color:#4f46e5;font-weight:600', 'color:#64748b');
/* =====================================================================
   MÜDEK Otomasyonu - Çekirdek: API istemcisi, yardımcılar, modal, menü
   ===================================================================== */

const App = {
    user: null,
    meta: null,
    page: null,
    charts: [],
};

// ---------------------------------------------------------------- API
class ApiError extends Error {
    constructor(message, status) { super(message); this.status = status; }
}

async function api(path, { method = 'GET', body, form, sessiz401 = false } = {}) {
    const opt = { method, headers: { 'X-Requested-With': 'MudekApp' }, credentials: 'same-origin' };
    if (form) opt.body = form;
    else if (body !== undefined) { opt.headers['Content-Type'] = 'application/json'; opt.body = JSON.stringify(body); }

    let res;
    try { res = await fetch('/api' + path, opt); }
    catch { throw new ApiError('Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.', 0); }

    if (res.status === 401 && !path.startsWith('/auth/login')) {
        if (!sessiz401 && App.user) { showLogin(); toast('Oturumunuz sona erdi. Lütfen tekrar giriş yapın.', 'info'); }
        throw new ApiError('Oturumunuz sona erdi. Lütfen tekrar giriş yapın.', 401);
    }
    const type = res.headers.get('content-type') || '';
    const data = type.includes('application/json') ? await res.json().catch(() => null) : null;
    // Geçici şifreyle girilmişse sunucu diğer işlemleri reddeder: şifre değiştirme penceresi açılır
    if (res.status === 403 && data && data.sifreDegistir && App.user) Pages.sifreModal(true);
    if (!res.ok) {
        const msg = (data && (data.mesaj || data.title)) ||
            (res.status === 403 ? 'Bu işlem için yetkiniz yok.' : res.status === 429 ? 'Çok fazla deneme yaptınız. Lütfen 1 dakika bekleyin.' : `İşlem başarısız (${res.status}).`);
        throw new ApiError(msg, res.status);
    }
    return data;
}

/** Dosya indirme (yetki kontrollü uç noktalar için). */
async function download(path) {
    try {
        const res = await fetch('/api' + path, { credentials: 'same-origin' });
        if (!res.ok) {
            const d = await res.json().catch(() => null);
            throw new Error((d && d.mesaj) || 'Dosya indirilemedi.');
        }
        const blob = await res.blob();
        const cd = res.headers.get('content-disposition') || '';
        let name = 'dosya';
        const m1 = /filename\*=UTF-8''([^;]+)/i.exec(cd), m2 = /filename="?([^";]+)"?/i.exec(cd);
        if (m1) name = decodeURIComponent(m1[1]); else if (m2) name = m2[1];
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url; a.download = name; document.body.appendChild(a); a.click(); a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 2000);
    } catch (e) { toast(e.message, 'error'); }
}

// ---------------------------------------------------------- Yardımcılar
const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));

function esc(v) {
    if (v === null || v === undefined) return '';
    return String(v).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}
const tl = n => (Number(n) || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' ₺';
const tlK = n => (Number(n) || 0).toLocaleString('tr-TR', { maximumFractionDigits: 0 }) + ' ₺';
const fmtDate = d => d ? new Date(d).toLocaleDateString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric' }) : '-';
const fmtDT = d => d ? new Date(d).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '-';
const fmtSize = b => b < 1024 ? b + ' B' : b < 1048576 ? (b / 1024).toFixed(1) + ' KB' : (b / 1048576).toFixed(1) + ' MB';
const pad = n => String(n).padStart(2, '0');

/** ISO tarihini datetime-local input değerine çevirir (yerel saat). */
function toLocalInput(d) {
    const x = new Date(d);
    return `${x.getFullYear()}-${pad(x.getMonth() + 1)}-${pad(x.getDate())}T${pad(x.getHours())}:${pad(x.getMinutes())}`;
}
function toDateInput(d) {
    const x = new Date(d);
    return `${x.getFullYear()}-${pad(x.getMonth() + 1)}-${pad(x.getDate())}`;
}
/** datetime-local değerini UTC ISO'ya çevirir. */
const fromLocalInput = v => v ? new Date(v).toISOString() : null;

/** Son tarihe kalan süreyi okunabilir yazar. */
function kalanSure(due) {
    const ms = new Date(due) - new Date();
    const abs = Math.abs(ms);
    const gun = Math.floor(abs / 86400000), saat = Math.floor((abs % 86400000) / 3600000), dk = Math.floor((abs % 3600000) / 60000);
    const metin = gun > 0 ? `${gun} gün ${saat} saat` : saat > 0 ? `${saat} saat ${dk} dk` : `${dk} dakika`;
    return ms >= 0 ? `${metin} kaldı` : `${metin} önce doldu`;
}

const ROL = { Rektor: 'Rektör', Dekan: 'Dekan', BolumBaskani: 'Bölüm Başkanı', OgretimUyesi: 'Öğretim Üyesi' };
const isYonetim = () => App.user && (App.user.role === 'Rektor' || App.user.role === 'Dekan');
const isYonetici = () => isYonetim() || (App.user && App.user.role === 'BolumBaskani');

function badge(renk, text) { return `<span class="badge bd-${esc(renk)}"><span class="dot"></span>${esc(text)}</span>`; }

const DURUM_RENK = { PLANLANDI: "gri", ACIK: "mavi", YAKLASIYOR: "sari", GECIKTI: "kirmizi", YUKLENDI: "yesil", ONAYLANDI: "turkuaz", GEC_YUKLENDI: "turuncu", REVIZYON: "mor", TAMAMLANDI: "yesil" };
// Sunucunun döndürdüğü etiketlerle birebir aynı (Services/DocumentStatusService.cs)
const DURUM_AD = { PLANLANDI: "Yükleme Henüz Açılmadı", ACIK: "Yükleme Açık", YAKLASIYOR: "Son Tarih Yaklaşıyor", GECIKTI: "Süre Doldu", YUKLENDI: "Yüklendi", ONAYLANDI: "Onaylandı", GEC_YUKLENDI: "Geç Yüklendi", REVIZYON: "Revizyon İstendi", TAMAMLANDI: "Tüm Belgeler Teslim Edildi" };
const DURUM_HEX = { gri: "#94a3b8", mavi: "#3b82f6", sari: "#f59e0b", kirmizi: "#e11d48", yesil: "#059669", turkuaz: "#0d9488", turuncu: "#ea580c", mor: "#7c3aed" };
const DURUM_SIRA = ["ONAYLANDI", "YUKLENDI", "GEC_YUKLENDI", "REVIZYON", "PLANLANDI", "ACIK", "YAKLASIYOR", "GECIKTI"];

const NEED_DURUM = {
    Bekliyor: ['gri', 'Bölüm Onayı Bekliyor'],
    BolumOnayli: ['sari', 'Dekanlık Onayı Bekliyor'],
    DekanlikOnayli: ['mavi', 'Onaylandı (Satın Alma)'],
    Reddedildi: ['kirmizi', 'Reddedildi'],
    Tamamlandi: ['yesil', 'Tamamlandı'],
};

function options(list, selected, { value = x => x, label = x => x, empty } = {}) {
    let h = empty !== undefined ? `<option value="">${esc(empty)}</option>` : '';
    for (const x of list) {
        const v = value(x);
        h += `<option value="${esc(v)}" ${String(v) === String(selected ?? '') ? 'selected' : ''}>${esc(label(x))}</option>`;
    }
    return h;
}
const deptOptions = (sel, empty) => options(App.meta.bolumler, sel, { value: d => d.id, label: d => d.name, empty });
const olcutOptions = (sel, empty) => options(App.meta.olcutler, sel, { value: o => o.no, label: o => o.ad, empty });

function emptyState(icon, text) {
    return `<div class="text-center py-12 text-slate-500"><i class="fa-solid ${icon} text-3xl mb-3" aria-hidden="true"></i><p class="text-sm">${esc(text)}</p></div>`;
}

/**
 * Erişilebilirlik düzeltmeleri (dinamik içerik için):
 * - Yalnızca simgeden oluşan düğmelere title değerinden aria-label verilir
 * - onclick'li div/span'lar klavyeyle (Tab + Enter/Boşluk) kullanılabilir hale getirilir
 * - .lbl etiketleri hemen ardından gelen form alanına bağlanır
 */
let erisimSayac = 0;
function erisilebilirlik(root) {
    if (!root) return;
    for (const b of $$('button, a', root)) {
        if (!b.getAttribute('aria-label') && !b.textContent.trim() && b.title) b.setAttribute('aria-label', b.title);
    }
    for (const el of $$('[onclick]:not(button):not(a):not(input):not(select)', root)) {
        if (el.hasAttribute('tabindex')) continue;
        el.setAttribute('tabindex', '0');
        el.setAttribute('role', 'button');
        el.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); el.click(); } });
    }
    for (const l of $$('label.lbl:not([for])', root)) {
        const alan = l.parentElement && $('input, select, textarea', l.parentElement);
        if (!alan) continue;
        if (!alan.id) alan.id = 'alan' + (++erisimSayac);
        l.setAttribute('for', alan.id);
    }
}

// --------------------------------------------------------------- Toast
function toast(msg, type = 'success') {
    const colors = { success: 'bg-emerald-600', error: 'bg-rose-600', info: 'bg-slate-800' };
    const icons = { success: 'fa-circle-check', error: 'fa-circle-exclamation', info: 'fa-circle-info' };
    const el = document.createElement('div');
    el.className = `${colors[type] || colors.info} text-white text-sm rounded-xl shadow-lg px-4 py-3 flex items-start gap-3 transition-opacity`;
    el.innerHTML = `<i class="fa-solid ${icons[type] || icons.info} mt-0.5"></i><span class="flex-1">${esc(msg)}</span>`;
    $('#toasts').appendChild(el);
    setTimeout(() => { el.style.opacity = '0'; setTimeout(() => el.remove(), 300); }, type === 'error' ? 6000 : 3500);
}

// --------------------------------------------------------------- Modal
const Modal = {
    kilitli: false,
    oncekiOdak: null,
    iptal: null,
    /**
     * @param kilitli  true ise kapatılamaz (Esc, dış tıklama ve Vazgeç yok) — zorunlu şifre değişikliği için
     * @param onCancel Vazgeç/Esc/× davranışı (ör. bir önceki pencereye dönmek); verilmezse pencere kapanır
     */
    open({ title, body, actions = [], size = 'max-w-lg', onOpen, closeLabel, kilitli = false, onCancel = null }) {
        if ($('#modal').classList.contains('hidden')) Modal.oncekiOdak = document.activeElement;
        Modal.kilitli = kilitli;
        Modal.iptal = onCancel;
        $('#modalTitle').textContent = title;
        $('#modalBody').innerHTML = body;
        $('#modalClose').classList.toggle('hidden', kilitli);
        const box = $('#modalBox');
        box.className = `bg-white rounded-2xl w-full ${size} shadow-2xl my-auto`;
        const footer = $('#modalFooter');
        footer.innerHTML = '';
        const all = kilitli ? actions : [...actions, { label: closeLabel || (actions.length ? 'Vazgeç' : 'Kapat'), cls: 'btn-light', close: true }];
        for (const a of all) {
            const b = document.createElement('button');
            b.type = 'button';
            b.className = `btn ${a.cls || 'btn-primary'}`;
            b.innerHTML = a.label;
            b.onclick = async () => {
                if (a.close) return Modal.vazgec();
                b.disabled = true;
                try { await a.onClick(b); }
                catch (e) { toast(e.message, 'error'); }
                finally { b.disabled = false; }
            };
            footer.appendChild(b);
        }
        const m = $('#modal');
        m.classList.remove('hidden'); m.classList.add('flex');
        erisilebilirlik($('#modalBox'));
        if (onOpen) onOpen();
        const first = $('#modalBody input:not([type=hidden]), #modalBody select, #modalBody textarea') || $('#modalFooter button');
        if (first) setTimeout(() => first.focus(), 50);
    },
    /** Kullanıcının vazgeçmesi (Vazgeç, ×, Esc, dış tıklama). */
    vazgec() {
        if (Modal.kilitli) return;
        if (Modal.iptal) { const f = Modal.iptal; Modal.iptal = null; f(); return; }
        Modal.close();
    },
    close() {
        const m = $('#modal'); m.classList.add('hidden'); m.classList.remove('flex'); $('#modalBody').innerHTML = '';
        Modal.kilitli = false; Modal.iptal = null;
        if (Modal.oncekiOdak && document.body.contains(Modal.oncekiOdak)) Modal.oncekiOdak.focus();
        Modal.oncekiOdak = null;
    },
};
function confirmBox(title, message, { okLabel = 'Evet', danger = true } = {}) {
    return new Promise(resolve => {
        let ok = false;
        const orig = Modal.close;
        Modal.open({
            title, body: `<p>${esc(message)}</p>`,
            actions: [{ label: okLabel, cls: danger ? 'btn-danger' : 'btn-primary', onClick: () => { ok = true; Modal.close(); } }],
        });
        Modal.close = () => { Modal.close = orig; orig(); resolve(ok); };
    });
}
/** Modal içindeki form alanlarını { name: value } nesnesine çevirir. */
function formData(root = $('#modalBody')) {
    const o = {};
    for (const el of $$('[name]', root)) {
        if (el.type === 'checkbox') o[el.name] = el.checked;
        else if (el.type === 'number') o[el.name] = el.value === '' ? null : Number(el.value);
        else if (el.multiple) o[el.name] = Array.from(el.selectedOptions).map(x => x.value);
        else o[el.name] = el.value;
    }
    return o;
}

// ---------------------------------------------------------- Grafikler
function chart(canvasId, config) {
    const c = document.getElementById(canvasId);
    if (!c || typeof Chart === 'undefined') return null;
    const ch = new Chart(c.getContext('2d'), config);
    App.charts.push(ch);
    return ch;
}
function destroyCharts() { App.charts.forEach(c => c.destroy()); App.charts = []; if (App.timer) { clearInterval(App.timer); App.timer = null; } }

// ------------------------------------------------------------- Menü
const NAV = [
    { id: 'dashboard', label: 'Gösterge Paneli', icon: 'fa-chart-pie', roles: '*' },
    { id: 'belgelerim', label: 'Belgelerim', icon: 'fa-file-arrow-up', roles: ['BolumBaskani', 'OgretimUyesi'], count: () => App.bekleyenBelge },
    { id: "belgeTakvimi", label: "Belge Takvimi", icon: "fa-calendar-check", roles: "*" },
    { id: 'talepler', label: 'Belge Talepleri', icon: 'fa-folder-tree', roles: ['Rektor', 'Dekan', 'BolumBaskani'] },
    { id: 'arsiv', label: 'Belge Arşivi', icon: 'fa-box-archive', roles: ['Rektor', 'Dekan', 'BolumBaskani'] },
    { sep: 'Altyapı ve Bütçe' },
    { id: 'altyapi', label: 'Laboratuvar & Kapasite', icon: 'fa-microscope', roles: '*' },
    { id: 'ihtiyaclar', label: 'İhtiyaç Talepleri', icon: 'fa-cart-plus', roles: '*' },
    { id: 'butce', label: 'Bütçe & Giderler', icon: 'fa-wallet', roles: ['Rektor', 'Dekan', 'BolumBaskani'] },
    { sep: 'Program' },
    { id: 'program', label: 'Ders Programı', icon: 'fa-table-cells', roles: '*' },
    { id: 'takvim', label: 'Fakülte Takvimi', icon: 'fa-calendar-days', roles: '*' },
    { sep: 'Yönetim', roles: ['Rektor', 'Dekan', 'BolumBaskani'] },
    { id: 'raporlar', label: 'ÖDR Raporları', icon: 'fa-file-export', roles: ['Rektor', 'Dekan', 'BolumBaskani'] },
    { id: 'kullanicilar', label: 'Kullanıcılar & Bölümler', icon: 'fa-users-gear', roles: ['Rektor', 'Dekan'] },
    { id: 'gecmis', label: 'İşlem Geçmişi', icon: 'fa-clock-rotate-left', roles: ['Rektor', 'Dekan'] },
];
const izinli = n => n.roles === '*' || !n.roles || n.roles.includes(App.user.role);

function renderNav() {
    const nav = $('#nav');
    nav.innerHTML = NAV.filter(izinli).map(n => {
        if (n.sep) return `<div class="px-3 pt-4 pb-1 text-[10px] font-bold uppercase tracking-widest text-slate-400">${esc(n.sep)}</div>`;
        const c = n.count ? n.count() : 0;
        return `<button class="nav-item ${App.page === n.id ? 'active' : ''}" data-page="${n.id}">
            <i class="fa-solid ${n.icon} w-5 text-center"></i><span>${esc(n.label)}</span>${c ? `<span class="cnt">${c}</span>` : ''}</button>`;
    }).join('');
    $$('#nav [data-page]').forEach(b => b.onclick = () => go(b.dataset.page));
}

async function go(pageId) {
    const def = NAV.find(n => n.id === pageId && izinli(n)) || NAV[0];
    App.page = def.id;
    if (location.hash !== '#' + def.id) history.replaceState(null, '', '#' + def.id);
    $('#pageTitle').textContent = def.label;
    renderNav();
    closeSidebar();
    destroyCharts();
    const page = $('#page');
    page.innerHTML = `<div class="flex items-center justify-center py-24 text-slate-500" role="status" aria-live="polite"><i class="fa-solid fa-spinner fa-spin text-2xl" aria-hidden="true"></i><span class="sr-only">Yükleniyor</span></div>`;
    try {
        await Pages[def.id](page);
        erisilebilirlik(page);
    } catch (e) {
        if (e.status !== 401) page.innerHTML = `<div class="card p-8 text-center text-rose-600" role="alert"><i class="fa-solid fa-triangle-exclamation text-2xl mb-2" aria-hidden="true"></i><p>${esc(e.message)}</p></div>`;
    }
}
const refresh = () => go(App.page);

// Satır içi onclick'lerden çağrılan async işlevlerde oluşan hatalar sessizce kaybolmasın
window.addEventListener('unhandledrejection', e => {
    const m = e.reason && e.reason.message;
    if (m && e.reason.status !== 401) toast(m, 'error');
});

// ------------------------------------------------------------ Bildirimler
async function bildirimleriYukle() {
    if (!App.user) return;
    try {
        const d = await api('/notifications', { sessiz401: true });
        App.bildirimler = d.bildirimler;
        const rozet = $('#bildirimSayi');
        rozet.textContent = d.okunmamis > 9 ? '9+' : d.okunmamis;
        rozet.classList.toggle('hidden', !d.okunmamis);
        $('#bildirimBtn').setAttribute('aria-label', d.okunmamis ? `Bildirimler (${d.okunmamis} okunmamış)` : 'Bildirimler');
        if (!$('#bildirimPanel').classList.contains('hidden')) bildirimPaneliCiz();
    } catch { /* bildirimler zorunlu değil */ }
}

function bildirimPaneliCiz() {
    const l = App.bildirimler || [];
    $('#bildirimListe').innerHTML = l.length ? l.map(n => `
        <button type="button" class="w-full text-left px-4 py-3 border-b last:border-0 hover:bg-slate-50 flex gap-3 ${n.isRead ? '' : 'bg-indigo-50/60'}" data-bildirim="${n.id}">
            <span class="mt-1.5 w-2 h-2 rounded-full shrink-0 ${n.isRead ? 'bg-transparent' : 'bg-indigo-600'}" aria-hidden="true"></span>
            <span class="min-w-0"><span class="block text-sm font-semibold text-slate-800">${esc(n.title)}</span>
                <span class="block text-xs text-slate-600 mt-0.5">${esc(n.message)}</span>
                <span class="block text-[11px] text-slate-500 mt-1">${fmtDT(n.createdAt)}</span></span>
        </button>`).join('') : emptyState('fa-bell-slash', 'Bildiriminiz yok.');
    $$('#bildirimListe [data-bildirim]').forEach(b => b.onclick = async () => {
        const n = App.bildirimler.find(x => x.id === Number(b.dataset.bildirim));
        bildirimPaneli(false);
        if (n && !n.isRead) { try { await api(`/notifications/${n.id}/read`, { method: 'POST' }); } catch { } }
        if (n && n.link) go(n.link);
        bildirimleriYukle();
    });
}

function bildirimPaneli(ac) {
    const p = $('#bildirimPanel');
    const acik = ac ?? p.classList.contains('hidden');
    p.classList.toggle('hidden', !acik);
    $('#bildirimBtn').setAttribute('aria-expanded', acik);
    if (acik) bildirimPaneliCiz();
}

function durumuSifirla() {
    destroyCharts();
    if (App.bildirimTimer) { clearInterval(App.bildirimTimer); App.bildirimTimer = null; }
    // Önceki kullanıcının filtreleri ve sayfa durumları bir sonraki girişe taşınmasın
    for (const k of Object.keys(App)) if (!['charts', 'timer', 'bildirimTimer'].includes(k)) delete App[k];
    App.user = null; App.meta = null; App.page = null;
}

function openSidebar() { $('#sidebar').classList.remove('-translate-x-full'); $('#sidebarBackdrop').classList.remove('hidden'); }
function closeSidebar() { $('#sidebar').classList.add('-translate-x-full'); $('#sidebarBackdrop').classList.add('hidden'); }

// ------------------------------------------------------------ Oturum
let girisGosterildi = false;
function showLogin() {
    durumuSifirla();
    Modal.close();
    bildirimPaneli(false);
    // Önceki kullanıcının ekranda kalan verisi (ortak bilgisayarlarda) bir sonraki girişte görünmesin
    $('#page').innerHTML = ''; $('#nav').innerHTML = ''; $('#sideUser').textContent = ''; $('#sideRole').textContent = ''; $('#roleBadge').textContent = '';
    $('#appScreen').classList.add('hidden');
    $('#loginScreen').classList.remove('hidden');
    if (!girisGosterildi) { girisGosterildi = true; loadDemoAccounts(); }
}

// Giriş türü: yonetim (Rektör/Dekan), bolum (Bölüm Başkanı), ogretim (Öğretim Üyesi)
const GIRIS_ROLLERI = { yonetim: ['Rektor', 'Dekan'], bolum: ['BolumBaskani'], ogretim: ['OgretimUyesi'] };
let demoVerisi = null;

function girisRolu() {
    try { return localStorage.getItem('girisRol') || 'yonetim'; } catch { return 'yonetim'; }
}
function girisRoluSec(rol) {
    try { localStorage.setItem('girisRol', rol); } catch { /* tarayıcı depolaması kapalı olabilir */ }
    $$('#roleTabs .role-tab').forEach(b => {
        const secili = b.dataset.rol === rol;
        b.classList.toggle('active', secili);
        b.setAttribute('aria-checked', secili);
    });
    $('#loginError').classList.add('hidden');
    demoListesiCiz();
}

function demoListesiCiz() {
    if (!demoVerisi?.aktif) return;
    const roller = GIRIS_ROLLERI[girisRolu()];
    const liste = demoVerisi.hesaplar.filter(h => roller.includes(h.rol));
    $('#demoAccounts').classList.remove('hidden');
    $('#demoList').innerHTML = liste.map(h => `
        <button type="button" class="text-left text-xs px-3 py-2 rounded-lg border hover:bg-indigo-50 hover:border-indigo-200 flex justify-between gap-2" data-email="${esc(h.email)}">
            <span class="truncate"><b>${esc(h.rolAdi)}</b> · ${esc(h.ad)}</span><i class="fa-solid fa-arrow-right text-slate-400 mt-0.5"></i></button>`).join('');
    $$('#demoList [data-email]').forEach(b => b.onclick = () => {
        $('#loginEmail').value = b.dataset.email;
        $('#loginPassword').value = demoVerisi.sifre;
        $('#loginForm').requestSubmit();
    });
}

async function loadDemoAccounts() {
    girisRoluSec(girisRolu());
    const uyari = $('#serverWarning');
    if (location.protocol === 'file:') {
        uyari.innerHTML = '<b>Sayfa dosyadan açılmış.</b> Giriş için uygulama sunucusu çalışmalıdır: proje klasöründe <code>dotnet run --launch-profile http</code> komutunu çalıştırıp <b>http://localhost:5164</b> adresini açın.';
        uyari.classList.remove('hidden');
        return;
    }
    try {
        demoVerisi = await api('/auth/demo-accounts');
        uyari.classList.add('hidden');
        demoListesiCiz();
    } catch (e) {
        if (e.status === 0) {
            uyari.innerHTML = '<b>Sunucuya ulaşılamıyor.</b> Uygulamanın çalıştığından emin olun (<code>dotnet run --launch-profile http</code>).';
            uyari.classList.remove('hidden');
        }
    }
}

async function startApp(user) {
    durumuSifirla();
    App.user = user;
    App.meta = await api('/auth/meta');
    girisGosterildi = false;
    $('#loginScreen').classList.add('hidden');
    $('#appScreen').classList.remove('hidden');
    $('#sideUser').textContent = user.displayName;
    $('#sideRole').textContent = user.rolAdi + (user.departmentName ? ' · ' + user.departmentName : '');
    $('#roleBadge').textContent = user.rolAdi;
    $('#imzaBtn').textContent = `v${App.meta.hakkinda.surum} · E. Saylan`;
    if (user.mustChangePassword) {
        // Geçici şifreyle girildi: şifre değişmeden başka bir işlem yapılamaz (sunucu da reddeder)
        $('#page').innerHTML = ''; $('#nav').innerHTML = ''; $('#pageTitle').textContent = 'Şifre Değişikliği';
        Pages.sifreModal(true);
        return;
    }
    await updateBadgeCounts();
    await go((location.hash || '#dashboard').slice(1));
    bildirimleriYukle();
    App.bildirimTimer = setInterval(bildirimleriYukle, 60000);
}

async function updateBadgeCounts() {
    if (!['BolumBaskani', 'OgretimUyesi'].includes(App.user.role)) return;
    try {
        const my = await api('/documents/my');
        App.bekleyenBelge = my.filter(a => a.durum.yuklemeAcik && (a.dosyalar.length === 0 || a.durum.kod === 'REVIZYON')).length;
    } catch { App.bekleyenBelge = 0; }
}

document.addEventListener('DOMContentLoaded', async () => {
    $('#loginForm').addEventListener('submit', async ev => {
        ev.preventDefault();
        const btn = $('#loginBtn'), err = $('#loginError');
        btn.disabled = true; err.classList.add('hidden');
        try {
            const u = await api('/auth/login', { method: 'POST', body: { email: $('#loginEmail').value, sifre: $('#loginPassword').value, girisTuru: girisRolu() } });
            $('#loginPassword').value = '';
            await startApp(u);
        } catch (e) {
            err.textContent = e.message; err.classList.remove('hidden');
        } finally { btn.disabled = false; }
    });
    $$('#roleTabs .role-tab').forEach(b => b.onclick = () => girisRoluSec(b.dataset.rol));
    $('#logoutBtn').onclick = async () => {
        try { await api('/auth/logout', { method: 'POST' }); } catch { }
        history.replaceState(null, '', location.pathname);
        showLogin();
        $('#loginEmail').value = ''; $('#loginPassword').value = '';
    };
    $('#profileBtn').onclick = () => Pages.sifreModal(false);
    $('#imzaBtn').onclick = () => Pages.hakkinda();
    $('#bildirimBtn').onclick = e => { e.stopPropagation(); bildirimPaneli(); };
    $('#bildirimTumu').onclick = async () => {
        try { await api('/notifications/read-all', { method: 'POST' }); } catch (e) { toast(e.message, 'error'); }
        bildirimleriYukle();
    };
    document.addEventListener('click', e => { if (!e.target.closest('#bildirimPanel') && !e.target.closest('#bildirimBtn')) bildirimPaneli(false); });
    $('#modalClose').onclick = () => Modal.vazgec();
    $('#modal').addEventListener('mousedown', e => { if (e.target.id === 'modal') Modal.vazgec(); });
    document.addEventListener('keydown', e => {
        if (e.key === 'Escape') {
            if (!$('#modal').classList.contains('hidden')) Modal.vazgec();
            else bildirimPaneli(false);
        }
        // Pencere açıkken Tab tuşu pencerenin dışına çıkmasın (odak tuzağı)
        if (e.key === 'Tab' && !$('#modal').classList.contains('hidden')) {
            const odaklanabilir = $$('#modalBox button:not([disabled]):not(.hidden), #modalBox input, #modalBox select, #modalBox textarea, #modalBox a[href], #modalBox [tabindex="0"]');
            if (!odaklanabilir.length) return;
            const ilk = odaklanabilir[0], son = odaklanabilir[odaklanabilir.length - 1];
            if (e.shiftKey && document.activeElement === ilk) { e.preventDefault(); son.focus(); }
            else if (!e.shiftKey && document.activeElement === son) { e.preventDefault(); ilk.focus(); }
            else if (!$('#modalBox').contains(document.activeElement)) { e.preventDefault(); ilk.focus(); }
        }
    });
    $('#menuBtn').onclick = openSidebar;
    $('#sidebarBackdrop').onclick = closeSidebar;
    window.addEventListener('hashchange', () => { if (App.user) { const p = location.hash.slice(1); if (p && p !== App.page) go(p); } });

    // Giriş ekranındaki sürüm bilgisi (oturum gerektirmez)
    fetch('/saglik').then(r => r.json()).then(d => { const s = $('#loginSurum'); if (s && d.surum) s.textContent = `© 2026 Enes Saylan · v${d.surum}`; }).catch(() => { });

    try {
        const u = await api('/auth/me', { sessiz401: true });
        await startApp(u);
    } catch {
        showLogin();
    }
});
