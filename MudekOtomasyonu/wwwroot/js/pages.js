'use strict';
/* =====================================================================
   MÜDEK Otomasyonu - Sayfalar
   ===================================================================== */

const Pages = {};

// ===================================================================
// GÖSTERGE PANELİ
// ===================================================================
Pages.dashboard = async (root) => {
    const d = await api('/dashboard');
    const yon = isYonetici();
    const stat = (title, value, sub, icon, color) => `
        <div class="card card-accent p-5 flex items-center justify-between">
            <div class="min-w-0">
                <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">${esc(title)}</p>
                <h3 class="text-2xl font-bold text-slate-800 mt-1 truncate">${value}</h3>
                <p class="text-xs mt-1 text-${color}-600 font-medium">${sub}</p>
            </div>
            <div class="w-12 h-12 shrink-0 bg-${color}-50 text-${color}-600 rounded-xl flex items-center justify-center text-lg"><i class="fa-solid ${icon}"></i></div>
        </div>`;

    const belgeOzet = yon ? d.belgeler : d.benim;
    const yuklenen = ['YUKLENDI', 'ONAYLANDI', 'GEC_YUKLENDI'].reduce((s, k) => s + (belgeOzet.durumlar[k] || 0), 0);
    const geciken = belgeOzet.durumlar.GECIKTI || 0;
    const oran = belgeOzet.toplam ? Math.round(yuklenen * 100 / belgeOzet.toplam) : 0;

    let cards = stat(yon ? 'Belge Teslim Oranı' : 'Teslim Ettiğim Belgeler', `%${oran}`, `${yuklenen} / ${belgeOzet.toplam} belge`, 'fa-file-circle-check', 'indigo');
    cards += stat('Süresi Dolan', geciken, geciken ? 'Yüklenmemiş belge var' : 'Geciken belge yok', 'fa-hourglass-end', geciken ? 'rose' : 'emerald');
    cards += stat('Kritik Lab Eksikleri', `${d.kapasite.yetersizDers} / ${d.kapasite.dersSayisi} ders`, `${d.kapasite.toplamEksikCihaz} cihaz · ${tlK(d.kapasite.tahminiMaliyet)}`, 'fa-microchip', 'amber');
    cards += yon && d.butce
        ? stat(`${d.yil} Bütçe Kullanımı`, tlK(d.butce.toplamHarcanan), `Ödenek: ${tlK(d.butce.toplamOdenek)}`, 'fa-wallet', 'emerald')
        : stat('İhtiyaç Talepleri', d.talepler.toplam, `Bekleyen: ${tlK(d.talepler.bekleyenTutar)}`, 'fa-cart-plus', 'emerald');

    const yaklasan = d.benim.yaklasanlar.length ? d.benim.yaklasanlar.map(x => `
        <div class="flex items-center justify-between gap-3 py-2.5 border-b last:border-0">
            <div class="min-w-0"><p class="font-medium truncate">${esc(x.title)}</p><p class="text-xs text-slate-500">${fmtDT(x.dueDate)} · ${esc(kalanSure(x.dueDate))}</p></div>
            ${badge(x.renk, x.etiket)}
        </div>`).join('') : emptyState('fa-mug-hot', 'Bekleyen belge göreviniz yok.');

    const gecikenler = yon && d.belgeler.gecikenler?.length ? d.belgeler.gecikenler.map(x => `
        <div class="flex items-center justify-between gap-3 py-2.5 border-b last:border-0">
            <div class="min-w-0"><p class="font-medium truncate">${esc(x.assignee)}</p><p class="text-xs text-slate-500 truncate">${esc(x.title)}</p></div>
            <button class="btn btn-sm btn-light" onclick="Pages.talepDetay(${x.requestId})">Aç</button>
        </div>`).join('') : emptyState('fa-circle-check', 'Süresi dolmuş yüklenmemiş belge yok.');

    const etkinlik = d.etkinlikler.length ? d.etkinlikler.map(e => `
        <div class="flex gap-3 py-2.5 border-b last:border-0">
            <div class="w-12 text-center shrink-0 rounded-lg bg-indigo-50 text-indigo-700 py-1">
                <div class="text-lg font-bold leading-none">${new Date(e.startDate).getDate()}</div>
                <div class="text-[10px] uppercase">${new Date(e.startDate).toLocaleDateString('tr-TR', { month: 'short' })}</div>
            </div>
            <div class="min-w-0"><p class="font-medium truncate">${esc(e.title)}</p><p class="text-xs text-slate-500">${esc(e.type)}${e.location ? ' · ' + esc(e.location) : ''}</p></div>
        </div>`).join('') : emptyState('fa-calendar', 'Yaklaşan etkinlik yok.');

    root.innerHTML = `
        <div class="space-y-6">
            <div class="hero p-6 lg:p-8">
                <i class="fa-solid fa-gears hero-emblem"></i>
                <svg class="hero-wave" viewBox="0 0 1200 70" preserveAspectRatio="none"><path d="M0 40 C 200 0 400 70 600 35 S 1000 0 1200 30 V70 H0Z" fill="#fff"/></svg>
                <div class="relative flex flex-wrap items-center justify-between gap-6">
                    <div>
                        <p class="text-indigo-200 text-sm">${esc(new Date().toLocaleDateString('tr-TR', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }))}</p>
                        <h2 class="text-2xl font-bold mt-1">Hoş geldiniz, ${esc(d.kullanici)}</h2>
                        <p class="text-indigo-100 text-sm mt-1">${esc(d.rolAdi)} · MÜDEK Akreditasyon Hazırlık Paneli</p>
                        <div class="flex flex-wrap gap-2 mt-4">
                            <button class="btn bg-white/15 hover:bg-white/25 text-white border-white/20" onclick="go('belgeTakvimi')"><i class="fa-solid fa-calendar-check"></i> Belge Takvimi</button>
                            ${d.talepler.onayimiBekleyen ? `<button class="btn bg-white text-indigo-700 hover:bg-indigo-50" onclick="go('ihtiyaclar')"><i class="fa-solid fa-bell"></i> Onayınızı bekleyen ${d.talepler.onayimiBekleyen} talep</button>` : ''}
                        </div>
                    </div>
                    <div class="flex items-center gap-4 bg-white/10 rounded-2xl px-5 py-4 border border-white/15">
                        <div class="relative w-20 h-20">
                            <svg viewBox="0 0 36 36" class="w-20 h-20 -rotate-90"><circle cx="18" cy="18" r="15.9" fill="none" stroke="rgba(255,255,255,.2)" stroke-width="3.5"/>
                                <circle cx="18" cy="18" r="15.9" fill="none" stroke="#5eead4" stroke-width="3.5" stroke-linecap="round" stroke-dasharray="${oran} 100"/></svg>
                            <div class="absolute inset-0 flex items-center justify-center text-lg font-bold">%${oran}</div>
                        </div>
                        <div class="text-sm"><p class="font-semibold">Kanıt teslim oranı</p><p class="text-indigo-100 text-xs">${yuklenen} / ${belgeOzet.toplam} belge teslim edildi</p></div>
                    </div>
                </div>
            </div>
            <div class="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">${cards}</div>

            <div class="grid grid-cols-1 lg:grid-cols-3 gap-6">
                <div class="card p-5">
                    <h3 class="font-bold">${yon ? 'Fakülte Belge Durumu' : 'Belge Durumlarım'}</h3>
                    <p class="text-xs text-slate-500">Renk kodlarına göre dağılım</p>
                    <div class="h-56 mt-4 flex items-center justify-center">${belgeOzet.toplam ? '<canvas id="chDocs"></canvas>' : emptyState('fa-folder-open', 'Henüz belge görevi yok.')}</div>
                    <div class="grid grid-cols-2 gap-1.5 mt-4 text-xs">${DURUM_SIRA.map(k => `<div class="flex items-center justify-between">${badge(DURUM_RENK[k], DURUM_AD[k])}<b>${belgeOzet.durumlar[k] || 0}</b></div>`).join('')}</div>
                </div>
                <div class="card p-5 lg:col-span-2">
                    ${yon && d.butce ? `<h3 class="font-bold">${d.yil} Ödenek ve Harcama (Ölçüt 8)</h3><p class="text-xs text-slate-500">Kategori bazında ödenek / harcanan / onaylı talep</p>
                        ${d.butce.kategoriler.length ? '<div class="h-72 mt-4"><canvas id="chBudget" role="img" aria-label="Kategori bazında ödenek ve harcama grafiği"></canvas></div>' : emptyState('fa-coins', `${d.yil} için henüz ödenek veya gider girilmedi.`)}`
                        : `<h3 class="font-bold mb-2">Yaklaşan Belge Son Tarihlerim</h3>${yaklasan}
                           <button class="btn btn-light mt-4" onclick="go('belgelerim')"><i class="fa-solid fa-arrow-right"></i> Tüm belgelerim</button>`}
                </div>
            </div>

            <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
                ${yon ? `<div class="card p-5"><h3 class="font-bold mb-2 text-rose-600"><i class="fa-solid fa-triangle-exclamation"></i> Süresi Dolan / Yüklenmeyen Belgeler</h3>${gecikenler}</div>` : ''}
                <div class="card p-5"><h3 class="font-bold mb-2">Yaklaşan Etkinlikler</h3>${etkinlik}
                    <button class="btn btn-light mt-4" onclick="go('takvim')"><i class="fa-solid fa-calendar-days"></i> Takvime git</button></div>
                ${yon && App.user.role === 'BolumBaskani' ? `<div class="card p-5"><h3 class="font-bold mb-2">Yaklaşan Belge Son Tarihlerim</h3>${yaklasan}</div>` : ''}
            </div>
        </div>`;

    if (belgeOzet.toplam) {
        const keys = DURUM_SIRA.filter(k => belgeOzet.durumlar[k]);
        chart('chDocs', {
            type: 'doughnut',
            data: { labels: keys.map(k => DURUM_AD[k]), datasets: [{ data: keys.map(k => belgeOzet.durumlar[k]), backgroundColor: keys.map(k => DURUM_HEX[DURUM_RENK[k]]), borderWidth: 0 }] },
            options: { responsive: true, maintainAspectRatio: false, cutout: '68%', plugins: { legend: { display: false } } },
        });
    }
    if (yon && d.butce && d.butce.kategoriler.length) {
        const k = d.butce.kategoriler;
        chart('chBudget', {
            type: 'bar',
            data: {
                labels: k.map(x => x.kategori),
                datasets: [
                    { label: 'Ödenek', data: k.map(x => x.odenek), backgroundColor: '#c7d2fe' },
                    { label: 'Harcanan', data: k.map(x => x.harcanan), backgroundColor: '#4f46e5' },
                    { label: 'Onaylı Talep', data: k.map(x => x.onayliTalep), backgroundColor: '#f59e0b' },
                ],
            },
            options: { responsive: true, maintainAspectRatio: false, scales: { y: { ticks: { callback: v => (v / 1000).toLocaleString('tr-TR') + ' bin ₺' } } }, plugins: { tooltip: { callbacks: { label: c => `${c.dataset.label}: ${tl(c.raw)}` } } } },
        });
    }
};

// ===================================================================
// BELGELERİM (öğretim üyesi / bölüm başkanı)
// ===================================================================
function belgeButonu(a) {
    const d = a.durum;
    const metin = {
        PLANLANDI: `<i class="fa-solid fa-lock"></i> ${fmtDate(a.startDate)} tarihinde açılacak`,
        ACIK: '<i class="fa-solid fa-upload"></i> Belge Yükle',
        YAKLASIYOR: '<i class="fa-solid fa-upload"></i> Belge Yükle (Süre Az)',
        GECIKTI: '<i class="fa-solid fa-lock"></i> Süre Doldu',
        YUKLENDI: d.yuklemeAcik ? '<i class="fa-solid fa-check"></i> Yüklendi · Güncelle' : '<i class="fa-solid fa-check"></i> Yüklendi',
        GEC_YUKLENDI: d.yuklemeAcik ? '<i class="fa-solid fa-clock"></i> Geç Yüklendi · Güncelle' : '<i class="fa-solid fa-clock"></i> Geç Yüklendi',
        ONAYLANDI: '<i class="fa-solid fa-circle-check"></i> Onaylandı',
        REVIZYON: '<i class="fa-solid fa-rotate"></i> Revizyonu Yükle',
    }[d.kod];
    return `<button class="btn st-${d.renk} w-full justify-center" ${d.yuklemeAcik ? `onclick="Pages.yukleModal(${a.id})"` : 'disabled'}>${metin}</button>`;
}

/**
 * Yükleme penceresi çubuğu: [açılış → son tarih − N gün] mavi, [son N gün] sarı.
 * Bugünün konumu işaretlenir; böylece rengin zamanla nasıl değişeceği görülür.
 */
function pencereCubugu(start, due) {
    const s = new Date(start), d = new Date(due), now = new Date();
    const toplam = d - s;
    if (toplam <= 0) return '';
    const esik = (App.meta?.yaklasmaGunu || 7) * 86400000;
    const maviOran = Math.max(0, Math.min(100, (toplam - esik) * 100 / toplam));
    const bugun = Math.max(0, Math.min(100, (now - s) * 100 / toplam));
    const once = now < s, sonra = now > d;
    return `<div>
        <div class="relative h-2.5 rounded-full overflow-hidden flex ${once ? 'opacity-50' : ''}">
            <span style="width:${maviOran}%;background:${DURUM_HEX.mavi}"></span><span style="width:${100 - maviOran}%;background:${DURUM_HEX.sari}"></span>
            ${!once && !sonra ? `<span class="absolute top-0 bottom-0 w-[3px] bg-slate-900 rounded" style="left:calc(${bugun}% - 1px)"></span>` : ''}
        </div>
        <div class="flex justify-between text-[10px] text-slate-500 mt-1"><span>Açılış</span><span>Son ${App.meta?.yaklasmaGunu || 7} gün</span><span>Son tarih</span></div>
    </div>`;
}

function dosyaListesi(dosyalar) {
    if (!dosyalar.length) return '<p class="text-xs text-slate-500">Henüz dosya yüklenmedi.</p>';
    return `<div class="space-y-1.5">${dosyalar.map((f, i) => `
        <div class="flex items-center justify-between gap-2 text-xs ${i ? 'opacity-70' : ''}">
            <div class="min-w-0 flex items-center gap-2">
                <i class="fa-regular fa-file-lines text-slate-500"></i>
                <span class="truncate font-medium" title="${esc(f.originalName)}">${esc(f.originalName)}</span>
                <span class="text-slate-500 shrink-0">v${f.version} · ${fmtSize(f.size)} · ${fmtDT(f.uploadedAt)}</span>
            </div>
            <span class="shrink-0 flex gap-1">
                ${f.contentType === 'application/pdf' || f.contentType.startsWith('image/') ? `<a class="btn btn-sm btn-light" href="/api/documents/files/${f.id}?inline=true" target="_blank" rel="noopener" title="Görüntüle"><i class="fa-solid fa-eye"></i></a>` : ''}
                <button class="btn btn-sm btn-light" onclick="download('/documents/files/${f.id}')" title="İndir"><i class="fa-solid fa-download"></i></button>
            </span>
        </div>${f.note ? `<p class="text-[11px] text-slate-500 ml-5">“${esc(f.note)}”</p>` : ''}`).join('')}</div>`;
}

Pages.belgelerim = async (root) => {
    const list = await api('/documents/my');
    App.myDocs = list;
    App.bekleyenBelge = list.filter(a => a.durum.yuklemeAcik && (a.dosyalar.length === 0 || a.durum.kod === 'REVIZYON')).length;
    renderNav();

    const legend = DURUM_SIRA.map(k => badge(DURUM_RENK[k], DURUM_AD[k])).join(' ');
    root.innerHTML = `
        <div class="space-y-5">
            <div class="card p-4 flex flex-wrap gap-2 items-center text-xs"><span class="font-semibold text-slate-500 mr-1">Renk kodları:</span>${legend}</div>
            ${list.length ? `<div class="grid grid-cols-1 xl:grid-cols-2 gap-5">${list.map(a => `
                <div class="card p-5 flex flex-col gap-4 border-l-4" style="border-left-color:${DURUM_HEX[a.durum.renk]}">
                    <div class="flex justify-between gap-3">
                        <div class="min-w-0">
                            <span class="text-[11px] font-semibold text-indigo-600">${esc(a.criterionName)}</span>
                            <h3 class="font-bold text-slate-800 leading-snug">${esc(a.title)}</h3>
                        </div>
                        <div>${badge(a.durum.renk, a.durum.etiket)}</div>
                    </div>
                    ${a.description ? `<p class="text-sm text-slate-600">${esc(a.description)}</p>` : ''}
                    <div class="text-xs bg-slate-50 rounded-xl p-3 space-y-2">
                        <div class="grid grid-cols-3 gap-3">
                            <div><p class="text-slate-500">Yükleme açılışı</p><p class="font-semibold">${fmtDT(a.startDate)}</p></div>
                            <div><p class="text-slate-500">Son yükleme tarihi</p><p class="font-semibold">${fmtDT(a.dueDate)}${a.uzatildi ? ' <span class="text-indigo-600">(uzatıldı)</span>' : ''}</p></div>
                            <div><p class="text-slate-500">${new Date(a.startDate) > new Date() ? 'Açılışa kalan' : 'Kalan süre'}</p><p class="font-semibold ${new Date(a.dueDate) < new Date() ? 'text-rose-600' : ''}">${esc(new Date(a.startDate) > new Date() ? kalanSure(a.startDate) : kalanSure(a.dueDate))}</p></div>
                        </div>
                        ${pencereCubugu(a.startDate, a.dueDate)}
                    </div>
                    ${a.reviewNote ? `<div class="text-xs rounded-xl p-3 ${a.reviewStatus === 'RevizyonIstendi' ? 'bg-violet-50 text-violet-800 border border-violet-200' : 'bg-emerald-50 text-emerald-800 border border-emerald-200'}"><b>Yönetim notu:</b> ${esc(a.reviewNote)}</div>` : ''}
                    <div>${dosyaListesi(a.dosyalar)}</div>
                    <div class="mt-auto">${belgeButonu(a)}</div>
                </div>`).join('')}</div>` : `<div class="card">${emptyState('fa-folder-open', 'Size atanmış bir belge talebi bulunmuyor.')}</div>`}
        </div>`;
};

Pages.yukleModal = (id) => {
    const a = (App.myDocs || []).find(x => x.id === id);
    if (!a) return;
    Modal.open({
        title: 'Belge Yükle',
        body: `
            <div class="space-y-4">
                <div class="bg-slate-50 rounded-xl p-3 text-xs">
                    <p class="font-semibold text-sm text-slate-800">${esc(a.title)}</p>
                    <p class="text-slate-500 mt-1">Son tarih: <b>${fmtDT(a.dueDate)}</b> (${esc(kalanSure(a.dueDate))})</p>
                    ${a.dosyalar.length ? `<p class="text-slate-500 mt-1">Mevcut sürüm: v${a.dosyalar[0].version}. Yeni yükleme yeni sürüm olarak kaydedilir.</p>` : ''}
                </div>
                <div><label class="lbl">Dosya</label><input type="file" id="upFile" class="inp" accept="${App.meta.izinliUzantilar.join(',')}">
                    <p class="text-[11px] text-slate-500 mt-1">En fazla ${App.meta.maxDosyaBoyutuMb} MB · ${esc(App.meta.izinliUzantilar.join(' '))}</p></div>
                <div><label class="lbl">Açıklama (isteğe bağlı)</label><input id="upNote" class="inp" maxlength="500" placeholder="Örn. BM-304 ders dosyası"></div>
                <div id="upProg" class="hidden"><div class="prog"><span class="bg-indigo-600" style="width:0%"></span></div></div>
            </div>`,
        actions: [{
            label: '<i class="fa-solid fa-upload"></i> Yükle', onClick: async () => {
                const f = $('#upFile').files[0];
                if (!f) throw new Error('Lütfen bir dosya seçin.');
                if (f.size > App.meta.maxDosyaBoyutuMb * 1048576) throw new Error(`Dosya ${App.meta.maxDosyaBoyutuMb} MB'tan büyük olamaz.`);
                const fd = new FormData();
                fd.append('file', f);
                fd.append('note', $('#upNote').value);
                const r = await uploadWithProgress(`/api/documents/assignments/${id}/upload`, fd, p => {
                    $('#upProg').classList.remove('hidden');
                    $('#upProg span').style.width = p + '%';
                });
                Modal.close();
                toast(r.mesaj);
                await updateBadgeCounts();
                refresh();
            }
        }],
    });
};

/** İlerleme çubuklu dosya yükleme (XMLHttpRequest). */
function uploadWithProgress(url, formData, onProgress) {
    return new Promise((resolve, reject) => {
        const x = new XMLHttpRequest();
        x.open('POST', url);
        x.setRequestHeader('X-Requested-With', 'MudekApp');
        x.upload.onprogress = e => { if (e.lengthComputable) onProgress(Math.round(e.loaded * 100 / e.total)); };
        x.onload = () => {
            let d = null; try { d = JSON.parse(x.responseText); } catch { }
            if (x.status >= 200 && x.status < 300) resolve(d || {});
            else if (x.status === 401) { showLogin(); reject(new Error('Oturum sona erdi.')); }
            else reject(new Error((d && d.mesaj) || `Yükleme başarısız (${x.status}).`));
        };
        x.onerror = () => reject(new Error('Sunucuya ulaşılamadı.'));
        x.send(formData);
    });
}

// ===================================================================
// BELGE TALEPLERİ (yönetim)
// ===================================================================
Pages.talepler = async (root) => {
    const filtre = App.talepFiltre || '';
    const list = await api('/documents/requests' + (filtre ? `?criterion=${filtre}` : ''));
    const progress = (r) => {
        const seg = DURUM_SIRA.filter(k => r.durumlar[k]).map(k => `<span style="width:${r.durumlar[k] * 100 / r.toplam}%;background:${DURUM_HEX[DURUM_RENK[k]]}" title="${DURUM_AD[k]}: ${r.durumlar[k]}"></span>`).join('');
        return `<div class="prog">${seg}</div>`;
    };
    root.innerHTML = `
        <div class="space-y-5">
            <div class="flex flex-wrap gap-3 justify-between items-center">
                <div class="flex gap-2 items-center">
                    <select id="fCrit" class="inp !w-auto">${olcutOptions(filtre, 'Tüm MÜDEK ölçütleri')}</select>
                </div>
                <button class="btn btn-primary" onclick="Pages.talepForm()"><i class="fa-solid fa-plus"></i> Yeni Belge Talebi</button>
            </div>
            <div class="card overflow-x-auto">
                ${list.length ? `<table class="tbl">
                    <thead><tr><th>Belge Talebi</th><th>Ölçüt</th><th>Yükleme Penceresi</th><th class="w-56">Teslim Durumu</th><th></th></tr></thead>
                    <tbody>${list.map(r => `
                        <tr>
                            <td><p class="font-semibold">${esc(r.title)}</p><p class="text-xs text-slate-500">${esc(r.createdBy || '')} · ${fmtDate(r.createdAt)}</p></td>
                            <td class="text-xs">${esc(r.criterionName)}</td>
                            <td class="whitespace-nowrap">${badge(r.pencere.renk, r.pencere.etiket)}<p class="text-xs mt-1 text-slate-500">${fmtDate(r.startDate)} → <b class="${r.sureDoldu ? "text-rose-600" : "text-slate-700"}">${fmtDT(r.dueDate)}</b></p><p class="text-[11px] text-slate-500">${esc(new Date(r.startDate) > new Date() ? "Açılışa " + kalanSure(r.startDate) : kalanSure(r.dueDate))}</p></td>
                            <td>${r.toplam ? progress(r) : ''}<p class="text-xs text-slate-500 mt-1">${r.yuklenen} / ${r.toplam} yüklendi${r.durumlar.GECIKTI ? ` · <span class="text-rose-600 font-semibold">${r.durumlar.GECIKTI} gecikti</span>` : ''}</p></td>
                            <td class="text-right whitespace-nowrap">
                                <button class="btn btn-sm btn-primary" onclick="Pages.talepDetay(${r.id})"><i class="fa-solid fa-list-check"></i> Detay</button>
                                ${r.duzenleyebilir ? `<button class="btn btn-sm btn-light" onclick="Pages.talepForm(${r.id})" title="Düzenle"><i class="fa-solid fa-pen"></i></button>
                                <button class="btn btn-sm btn-light text-rose-600" onclick="Pages.talepSil(${r.id})" title="Sil"><i class="fa-solid fa-trash"></i></button>` : ''}
                            </td>
                        </tr>`).join('')}</tbody></table>` : emptyState('fa-folder-plus', 'Henüz belge talebi oluşturulmamış.')}
            </div>
        </div>`;
    $('#fCrit').onchange = e => { App.talepFiltre = e.target.value; refresh(); };
};

Pages.talepForm = async (id, olcutNo) => {
    const [kisiler, mevcut] = await Promise.all([api('/users/lookup'), id ? api(`/documents/requests/${id}`) : null]);
    const atanmis = new Set(mevcut ? mevcut.atamalar.map(a => a.assignee.assigneeId) : []);
    const bolumler = isYonetim() ? App.meta.bolumler : App.meta.bolumler.filter(b => b.id === App.user.departmentId);
    const varsayilan = new Date(); varsayilan.setDate(varsayilan.getDate() + 14); varsayilan.setHours(23, 59, 0, 0);
    const grup = {};
    kisiler.forEach(k => { (grup[k.departmentName || 'Yönetim'] ||= []).push(k); });

    Modal.open({
        title: id ? 'Belge Talebini Düzenle' : 'Yeni Belge Talebi',
        size: 'max-w-2xl',
        body: `
            <div class="space-y-4">
                <div><label class="lbl">Başlık *</label><input name="title" class="inp" maxlength="200" value="${esc(mevcut?.title || '')}" placeholder="Örn. Ders dosyaları (Güz dönemi)"></div>
                <div><label class="lbl">Açıklama / Yükleme talimatı</label><textarea name="description" class="inp" maxlength="2000">${esc(mevcut?.description || '')}</textarea></div>
                <div><label class="lbl">MÜDEK Ölçütü *</label><select name="criterionNo" class="inp">${olcutOptions(mevcut?.criterionNo ?? olcutNo ?? 5)}</select></div>
                <div class="grid sm:grid-cols-2 gap-4">
                    <div><label class="lbl">Yükleme açılış tarihi *</label><input name="startDate" type="datetime-local" class="inp" value="${toLocalInput(mevcut?.startDate || new Date())}"></div>
                    <div><label class="lbl">Son yükleme tarihi *</label><input name="dueDate" type="datetime-local" class="inp" value="${toLocalInput(mevcut?.dueDate || varsayilan)}"></div>
                </div>
                <p class="text-[11px] text-slate-500 -mt-2"><i class="fa-solid fa-circle-info"></i> Açılıştan önce yükleme kilitlidir (gri). Pencere en az ${App.meta.enKisaPencereGun} gün olmalıdır; son ${App.meta.yaklasmaGunu} gün sarı uyarı verilir, süre dolunca yükleme kilitlenir (kırmızı).</p>
                <div>
                    <label class="lbl">${id ? 'Eklenecek bölümler (tüm öğretim üyeleri)' : 'Bölümlere ata (bölümdeki tüm öğretim üyeleri)'}</label>
                    <div class="flex flex-wrap gap-2">${bolumler.map(b => `<label class="flex items-center gap-2 text-xs border rounded-lg px-3 py-2 cursor-pointer hover:bg-slate-50"><input type="checkbox" class="dep-cb" value="${b.id}"> ${esc(b.name)}</label>`).join('')}</div>
                </div>
                <div>
                    <label class="lbl">ve/veya kişileri seçin ${id ? '(işaretli olanlar zaten atanmış)' : ''}</label>
                    <div class="border rounded-xl max-h-56 overflow-y-auto divide-y">
                        ${Object.entries(grup).map(([g, l]) => `<div class="p-2"><p class="text-[11px] font-bold text-slate-500 uppercase px-1 mb-1">${esc(g)}</p>
                            ${l.map(k => `<label class="flex items-center gap-2 text-sm px-1 py-1 rounded hover:bg-slate-50 cursor-pointer"><input type="checkbox" class="usr-cb" value="${k.id}" ${atanmis.has(k.id) ? 'checked disabled' : ''}> ${esc(k.displayName)} <span class="text-xs text-slate-500">${esc(k.rolAdi)}</span></label>`).join('')}</div>`).join('')}
                    </div>
                </div>
            </div>`,
        actions: [{
            label: '<i class="fa-solid fa-floppy-disk"></i> Kaydet', onClick: async () => {
                const f = formData();
                const body = {
                    title: f.title, description: f.description, criterionNo: Number(f.criterionNo),
                    startDate: fromLocalInput(f.startDate), dueDate: fromLocalInput(f.dueDate),
                    assigneeIds: $$('.usr-cb:checked:not(:disabled)').map(x => Number(x.value)),
                    departmentIds: $$('.dep-cb:checked').map(x => Number(x.value)),
                };
                const r = id ? await api(`/documents/requests/${id}`, { method: 'PUT', body }) : await api('/documents/requests', { method: 'POST', body });
                Modal.close(); toast(r.mesaj || 'Kaydedildi.');
                if (r.uyari) toast(r.uyari, 'info');
                refresh();
            }
        }],
    });
};

Pages.talepSil = async (id) => {
    if (!await confirmBox('Belge talebini sil', 'Bu talep ve öğretim üyelerinin yüklediği TÜM dosyalar kalıcı olarak silinecek. Emin misiniz?', { okLabel: 'Kalıcı Olarak Sil' })) return;
    try { const r = await api(`/documents/requests/${id}`, { method: 'DELETE' }); toast(r.mesaj); refresh(); }
    catch (e) { toast(e.message, 'error'); }
};

Pages.talepDetay = async (id) => {
    const r = await api(`/documents/requests/${id}`);
    App.detay = r;
    // Bölüm başkanı kendi belgesini inceleyemez / kendine süre uzatamaz (sunucu da reddeder)
    const kendisi = a => a.assignee.assigneeId === App.user.id && !isYonetim();
    const satir = (a) => `
        <tr>
            <td><p class="font-medium">${esc(a.assignee.ad)}</p><p class="text-xs text-slate-500">${esc(a.assignee.bolum || '')}</p></td>
            <td>${badge(a.durum.renk, a.durum.etiket)}${a.uzatildi ? `<p class="text-[11px] text-indigo-600 mt-1">Uzatıldı: ${fmtDT(a.dueDate)}</p>` : ''}
                ${a.reviewNote ? `<p class="text-[11px] text-slate-500 mt-1" title="${esc(a.reviewNote)}">Not: ${esc(a.reviewNote.length > 40 ? a.reviewNote.slice(0, 40) + '…' : a.reviewNote)}</p>` : ''}</td>
            <td class="min-w-[220px]">${a.dosyalar.length ? dosyaListesi(a.dosyalar.slice(0, 1)) + (a.dosyalar.length > 1 ? `<p class="text-[11px] text-slate-500 mt-1">+${a.dosyalar.length - 1} eski sürüm</p>` : '') : '<span class="text-xs text-slate-500">—</span>'}</td>
            <td class="text-right whitespace-nowrap">
                ${kendisi(a) ? '<span class="text-[11px] text-slate-500 mr-1">Kendi belgeniz</span>' : ''}
                ${!kendisi(a) && a.dosyalar.length && a.reviewStatus !== 'Onaylandi' ? `<button class="btn btn-sm btn-success" onclick="Pages.incele(${a.id},'onayla')" title="Onayla"><i class="fa-solid fa-check"></i></button>` : ''}
                ${!kendisi(a) && a.dosyalar.length ? `<button class="btn btn-sm st-mor" onclick="Pages.incele(${a.id},'revizyon')" title="Revizyon iste"><i class="fa-solid fa-rotate-left"></i></button>` : ''}
                ${!kendisi(a) && a.reviewStatus !== 'Incelenmedi' ? `<button class="btn btn-sm btn-light" onclick="Pages.incele(${a.id},'sifirla')" title="İncelemeyi geri al"><i class="fa-solid fa-eraser"></i></button>` : ''}
                ${kendisi(a) ? '' : `<button class="btn btn-sm btn-light" onclick="Pages.sureUzat(${a.id})" title="Süre uzat"><i class="fa-solid fa-clock-rotate-left"></i></button>`}
                ${r.duzenleyebilir ? `<button class="btn btn-sm btn-light text-rose-600" onclick="Pages.atamaSil(${a.id})" title="Atamayı kaldır"><i class="fa-solid fa-user-minus"></i></button>` : ''}
            </td>
        </tr>`;
    Modal.open({
        title: r.title,
        size: 'max-w-5xl',
        body: `
            <div class="space-y-4">
                <div class="flex flex-wrap gap-4 text-xs bg-slate-50 rounded-xl p-3">
                    <span><b>Ölçüt:</b> ${esc(r.criterionName)}</span>
                    <span><b>Yükleme penceresi:</b> ${fmtDT(r.startDate)} → ${fmtDT(r.dueDate)} (${esc(kalanSure(r.dueDate))})</span>
                    <span><b>Oluşturan:</b> ${esc(r.createdBy || '')}</span>
                </div>
                ${r.description ? `<p class="text-sm text-slate-600">${esc(r.description)}</p>` : ''}
                <div class="overflow-x-auto border rounded-xl"><table class="tbl"><thead><tr><th>Öğretim Üyesi</th><th>Durum</th><th>Son Yüklenen Dosya</th><th class="text-right">İşlem</th></tr></thead>
                <tbody>${r.atamalar.map(satir).join('') || '<tr><td colspan="4">' + emptyState('fa-users', 'Atama yok.') + '</td></tr>'}</tbody></table></div>
            </div>`,
        actions: [{
            label: '<i class="fa-solid fa-file-zipper"></i> Tümünü ZIP İndir', cls: 'btn-light', onClick: () => download(`/documents/archive/zip?requestId=${r.id}`)
        }],
        closeLabel: 'Kapat',
    });
};

Pages.incele = (atamaId, karar) => {
    const baslik = { onayla: 'Belgeyi Onayla', revizyon: 'Revizyon İste', sifirla: 'İncelemeyi Geri Al' }[karar];
    const reqId = App.detay?.id;
    Modal.open({
        title: baslik,
        body: `<label class="lbl">${karar === 'revizyon' ? 'Düzeltme açıklaması *' : 'Not (isteğe bağlı)'}</label><textarea id="revNot" class="inp" maxlength="1000"></textarea>
               ${karar === 'revizyon' ? '<p class="text-xs text-slate-500 mt-2">Öğretim üyesi son tarihe kadar yeni sürüm yükleyebilir. Son tarih geçmişse düzeltme için otomatik olarak 7 gün süre tanınır.</p>' : ''}`,
        onCancel: reqId ? () => Pages.talepDetay(reqId) : null,
        actions: [{
            label: baslik, cls: karar === 'onayla' ? 'btn-success' : 'btn-primary', onClick: async () => {
                const r = await api(`/documents/assignments/${atamaId}/review`, { method: 'POST', body: { karar, not: $('#revNot').value } });
                toast(r.mesaj);
                if (reqId) Pages.talepDetay(reqId); else Modal.close();
            }
        }],
    });
};

Pages.sureUzat = (atamaId) => {
    const reqId = App.detay?.id;
    const a = App.detay?.atamalar.find(x => x.id === atamaId);
    // Varsayılan: talebin asıl son tarihinden ve bugünden 3 gün sonrası (uzatma asıl tarihten önce olamaz)
    const v = new Date(Math.max(Date.now(), new Date(a?.originalDueDate || 0).getTime())); v.setDate(v.getDate() + 3); v.setHours(23, 59, 0, 0);
    Modal.open({
        title: 'Süre Uzat',
        onCancel: reqId ? () => Pages.talepDetay(reqId) : null,
        body: `<p class="mb-3 text-sm">${esc(a?.assignee.ad || '')} için kişiye özel son tarih belirleyin. Süre uzatımıyla yapılan teslimler "Geç Yüklendi" (turuncu) olarak işaretlenir.</p>
               <label class="lbl">Yeni son tarih</label><input id="uzatTarih" type="datetime-local" class="inp" value="${toLocalInput(v)}">`,
        actions: [
            ...(a?.uzatildi ? [{ label: 'Uzatımı Kaldır', cls: 'btn-light', onClick: async () => { const r = await api(`/documents/assignments/${atamaId}/extend`, { method: 'POST', body: { yeniSonTarih: null } }); toast(r.mesaj); Pages.talepDetay(reqId); } }] : []),
            { label: 'Süreyi Uzat', onClick: async () => { const r = await api(`/documents/assignments/${atamaId}/extend`, { method: 'POST', body: { yeniSonTarih: fromLocalInput($('#uzatTarih').value) } }); toast(r.mesaj); Pages.talepDetay(reqId); } },
        ],
    });
};

Pages.atamaSil = async (atamaId) => {
    const reqId = App.detay?.id;
    if (!await confirmBox('Atamayı kaldır', 'Bu kişinin ataması ve yüklediği dosyalar silinecek. Emin misiniz?', { okLabel: 'Kaldır' })) { Pages.talepDetay(reqId); return; }
    try { const r = await api(`/documents/assignments/${atamaId}`, { method: 'DELETE' }); toast(r.mesaj); }
    catch (e) { toast(e.message, 'error'); }
    Pages.talepDetay(reqId);
};

// Modal kapandığında talep listesi güncel kalsın
(function () {
    const orig = Modal.close.bind(Modal);
    Modal.close = function () { orig(); if (App.page === 'talepler' && App.detay) { App.detay = null; refresh(); } };
})();

// ===================================================================
// BELGE ARŞİVİ
// ===================================================================
Pages.arsiv = async (root) => {
    const f = App.arsivFiltre ||= { criterion: '', departmentId: '', q: '' };
    const qs = new URLSearchParams(Object.entries(f).filter(([, v]) => v)).toString();
    const list = await api('/documents/archive' + (qs ? '?' + qs : ''));
    const rev = { Onaylandi: badge('yesil', 'Onaylandı'), RevizyonIstendi: badge('mor', 'Revizyon'), Incelenmedi: badge('gri', 'İncelenmedi') };
    root.innerHTML = `
        <div class="space-y-5">
            <div class="card p-4 flex flex-wrap gap-3 items-end">
                <div><label class="lbl">MÜDEK Ölçütü</label><select id="aCrit" class="inp">${olcutOptions(f.criterion, 'Tümü')}</select></div>
                ${isYonetim() ? `<div><label class="lbl">Bölüm</label><select id="aDep" class="inp">${deptOptions(f.departmentId, 'Tümü')}</select></div>` : ''}
                <div class="flex-1 min-w-[200px]"><label class="lbl">Ara</label><input id="aQ" class="inp" value="${esc(f.q)}" placeholder="Dosya, talep veya öğretim üyesi adı"></div>
                <button class="btn btn-light" id="aSearch"><i class="fa-solid fa-magnifying-glass"></i> Filtrele</button>
                <button class="btn btn-primary" id="aZip"><i class="fa-solid fa-file-zipper"></i> ZIP olarak indir</button>
            </div>
            <p class="text-xs text-slate-500">Her belgenin en güncel sürümü listelenir. ZIP arşivi ÖDR kanıt klasör yapısında (Ölçüt / Talep / Öğretim üyesi) oluşturulur.</p>
            <div class="card overflow-x-auto">
                ${list.length ? `<table class="tbl"><thead><tr><th>Dosya</th><th>Belge Talebi</th><th>Öğretim Üyesi</th><th>Yüklenme</th><th>İnceleme</th><th></th></tr></thead>
                <tbody>${list.map(x => `<tr>
                    <td><p class="font-medium">${esc(x.originalName)}</p><p class="text-xs text-slate-500">v${x.version} · ${fmtSize(x.size)}</p></td>
                    <td><p>${esc(x.requestTitle)}</p><p class="text-xs text-indigo-600">${esc(x.criterionName)}</p></td>
                    <td><p>${esc(x.assignee)}</p><p class="text-xs text-slate-500">${esc(x.department || '')}</p></td>
                    <td class="whitespace-nowrap text-xs">${fmtDT(x.uploadedAt)}</td>
                    <td>${rev[x.reviewStatus] || ''}</td>
                    <td class="text-right whitespace-nowrap">
                        ${x.contentType === 'application/pdf' || (x.contentType || '').startsWith('image/') ? `<a class="btn btn-sm btn-light" href="/api/documents/files/${x.id}?inline=true" target="_blank" rel="noopener" title="Görüntüle"><i class="fa-solid fa-eye"></i></a>` : ''}
                        <button class="btn btn-sm btn-light" onclick="download('/documents/files/${x.id}')" title="İndir"><i class="fa-solid fa-download"></i></button>
                    </td></tr>`).join('')}</tbody></table>` : emptyState('fa-box-open', 'Kriterlere uygun belge bulunamadı.')}
            </div>
        </div>`;
    const oku = () => { f.criterion = $('#aCrit').value; f.departmentId = $('#aDep')?.value || ''; f.q = $('#aQ').value.trim(); };
    $('#aSearch').onclick = () => { oku(); refresh(); };
    $('#aQ').onkeydown = e => { if (e.key === 'Enter') { oku(); refresh(); } };
    $('#aZip').onclick = () => { oku(); const p = new URLSearchParams(); if (f.criterion) p.set('criterion', f.criterion); if (f.departmentId) p.set('departmentId', f.departmentId); download('/documents/archive/zip?' + p); };
};

// ===================================================================
// LABORATUVAR & KAPASİTE (Ölçüt 7)
// ===================================================================
Pages.altyapi = async (root) => {
    const sekme = App.altyapiSekme || 'analiz';
    const yon = isYonetici();
    const [kap, inv, crs, plan] = await Promise.all([api('/capacity'), api('/inventory'), api('/courses'),
        sekme === 'plan' && yon ? api('/capacity/plan') : null]);
    App.inv = inv; App.crs = crs;
    const tab = (id, label) => `<button class="px-4 py-2 text-sm font-semibold border-b-2 whitespace-nowrap ${sekme === id ? 'border-indigo-600 text-indigo-700' : 'border-transparent text-slate-500 hover:text-slate-700'}" data-tab="${id}">${label}</button>`;
    const eksikToplam = kap.reduce((s, x) => s + x.eksikCihaz, 0);
    const maliyet = kap.reduce((s, x) => s + x.tahminiMaliyet, 0);
    const optimum = kap.reduce((s, x) => s + x.optimumMaliyet, 0);

    let icerik = '';
    if (sekme === 'analiz') {
        icerik = `
            <div class="flex flex-wrap gap-3 justify-between items-start mb-4">
                <div class="text-xs text-slate-600 space-y-1">
                    <p>S<sub>oturum</sub> = ⌈Öğrenci / Şube⌉ · N<sub>gereken</sub> = ⌈S<sub>oturum</sub> / G⌉ · N<sub>eksik</sub> = max(0, N<sub>gereken</sub> − N<sub>aktif</sub>) · M = N<sub>eksik</sub> × C<sub>birim</sub></p>
                    <p>Onarım yenilemeden ucuzsa önce arızalı cihazlar onarılır: M<sub>opt</sub> = N<sub>onarım</sub> × C<sub>onarım</sub> + N<sub>alım</sub> × C<sub>birim</sub></p>
                </div>
                ${yon ? `<button class="btn btn-primary" id="btnAuto"><i class="fa-solid fa-wand-magic-sparkles"></i> Eksikler için ihtiyaç talebi oluştur</button>` : ''}
            </div>
            <div class="grid sm:grid-cols-2 lg:grid-cols-4 gap-4 mb-4">
                <div class="bg-slate-50 rounded-xl p-4"><p class="text-xs text-slate-600">Analiz edilen ders</p><p class="text-xl font-bold">${kap.length}</p></div>
                <div class="bg-rose-50 rounded-xl p-4"><p class="text-xs text-rose-700">Toplam eksik cihaz</p><p class="text-xl font-bold text-rose-700">${eksikToplam}</p></div>
                <div class="bg-amber-50 rounded-xl p-4"><p class="text-xs text-amber-800">Yenileme maliyeti (M)</p><p class="text-xl font-bold text-amber-800">${tl(maliyet)}</p></div>
                <div class="bg-emerald-50 rounded-xl p-4"><p class="text-xs text-emerald-800">Onarım dahil optimum (M<sub>opt</sub>)</p><p class="text-xl font-bold text-emerald-800">${tl(optimum)}</p>
                    ${maliyet - optimum > 0 ? `<p class="text-[11px] text-emerald-800">Tasarruf: ${tl(maliyet - optimum)}</p>` : ''}</div>
            </div>
            <div class="overflow-x-auto">${kap.length ? `<table class="tbl"><thead><tr><th>Ders</th><th>Laboratuvar / Cihaz</th><th>Öğrenci</th><th>Standart</th><th>Aktif / Gereken</th><th>Eksik</th><th>Öneri</th><th>Maliyet</th><th>MÜDEK Durumu</th></tr></thead>
                <tbody>${kap.map(x => `<tr>
                    <td><p class="font-semibold">${esc(x.dersKodu)}</p><p class="text-xs text-slate-600">${esc(x.dersAdi)}</p></td>
                    <td><p>${esc(x.laboratuvar)}</p><p class="text-xs text-slate-600">${esc(x.cihazAdi)}</p></td>
                    <td>${x.ogrenciSayisi}${x.subeSayisi > 1 ? `<p class="text-[11px] text-slate-600">${x.subeSayisi} şube × ${x.oturumOgrenci}</p>` : ''}</td>
                    <td class="text-xs whitespace-nowrap">${x.grupBuyuklugu} öğr. / 1 cihaz</td>
                    <td><b class="${x.yeterli ? 'text-emerald-700' : 'text-rose-700'}">${x.aktifCihaz}</b> / ${x.gerekenCihaz}${x.arizaliCihaz ? `<p class="text-[11px] text-slate-600">${x.arizaliCihaz} arızalı</p>` : ''}</td>
                    <td class="font-bold ${x.eksikCihaz ? 'text-rose-700' : 'text-emerald-700'}">${x.eksikCihaz}</td>
                    <td class="text-xs whitespace-nowrap">${x.eksikCihaz === 0 ? '—' : [x.onarilacakAdet ? `<span class="text-emerald-700 font-semibold">${x.onarilacakAdet} onarım</span>` : '', x.satinAlinacakAdet ? `${x.satinAlinacakAdet} alım` : ''].filter(Boolean).join(' + ')}</td>
                    <td class="whitespace-nowrap">${tl(x.optimumMaliyet)}${x.tasarruf > 0 ? `<p class="text-[11px] text-slate-600 line-through">${tl(x.tahminiMaliyet)}</p>` : ''}</td>
                    <td>${x.yeterli ? badge('yesil', 'Yeterli') : badge('kirmizi', 'Yetersiz')}${!x.yeterli && x.acikTalepVar ? `<p class="text-[11px] text-indigo-700 mt-1">Açık talep var</p>` : ''}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-flask', 'Ders gereksinimi tanımlanmamış.')}</div>`;
    } else if (sekme === 'plan') {
        icerik = !plan ? emptyState('fa-lock', 'Yatırım planını yalnızca yöneticiler görebilir.') : `
            <div class="grid sm:grid-cols-3 gap-4 mb-4">
                <div class="bg-slate-50 rounded-xl p-4"><p class="text-xs text-slate-600">${plan.yil} kullanılabilir bütçe</p><p class="text-xl font-bold">${tl(plan.kullanilabilirButce)}</p>
                    <p class="text-[11px] text-slate-600">Donanım/Teçhizat + Bakım/Onarım kalan ödeneği (onaylı talepler düşülmüş)</p></div>
                <div class="bg-amber-50 rounded-xl p-4"><p class="text-xs text-amber-800">Toplam ihtiyaç (optimum)</p><p class="text-xl font-bold text-amber-800">${tl(plan.toplamIhtiyac)}</p></div>
                <div class="bg-emerald-50 rounded-xl p-4"><p class="text-xs text-emerald-800">Bu bütçeyle karşılanabilen</p><p class="text-xl font-bold text-emerald-800">${tl(plan.fonlananTutar)}</p>
                    <p class="text-[11px] text-emerald-800">${plan.kalemler.filter(k => k.fonlanir).length} / ${plan.kalemler.length} kalem</p></div>
            </div>
            <p class="text-xs text-slate-600 mb-3"><i class="fa-solid fa-circle-info"></i> Öncelik sırası: açık oranı (N<sub>eksik</sub> / N<sub>gereken</sub>) büyük olan önce; eşitlikte öğrenci başına maliyeti düşük olan önce. Bütçeye sığmayan kalem atlanır, daha küçük kalemlerle devam edilir.</p>
            <div class="overflow-x-auto">${plan.kalemler.length ? `<table class="tbl"><thead><tr><th>Sıra</th><th>Cihaz / Bölüm</th><th>Dersler</th><th>Açık</th><th>Etkilenen öğrenci</th><th>Öneri</th><th>Maliyet</th><th>Kümülatif</th><th>Karar</th></tr></thead>
                <tbody>${plan.kalemler.map(k => `<tr class="${k.fonlanir ? '' : 'opacity-70'}">
                    <td class="font-bold">${k.sira}</td>
                    <td><p class="font-medium">${esc(k.cihazAdi)}</p><p class="text-xs text-slate-600">${esc(k.departmentName)} · ${esc(k.laboratuvar)}</p></td>
                    <td class="text-xs">${esc(k.dersler)}</td>
                    <td class="whitespace-nowrap"><b>%${k.acikOrani.toLocaleString('tr-TR')}</b><p class="text-[11px] text-slate-600">${k.eksik} / ${k.gereken} cihaz</p></td>
                    <td>${k.etkilenenOgrenci}</td>
                    <td class="text-xs whitespace-nowrap">${[k.onarilacakAdet ? `${k.onarilacakAdet} onarım` : '', k.satinAlinacakAdet ? `${k.satinAlinacakAdet} alım` : ''].filter(Boolean).join(' + ')}</td>
                    <td class="whitespace-nowrap">${tl(k.maliyet)}</td>
                    <td class="whitespace-nowrap text-xs">${k.fonlanir ? tl(k.kumulatifMaliyet) : '—'}</td>
                    <td>${k.fonlanir ? badge('yesil', 'Bütçe yeterli') : badge('kirmizi', 'Bütçe yetersiz')}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-circle-check', 'Kapasite açığı yok; yatırım gerekmiyor.')}</div>`;
    } else if (sekme === 'envanter') {
        icerik = `
            ${yon ? `<div class="flex flex-wrap justify-end gap-2 mb-4">
                <button class="btn btn-light" onclick="Pages.iceAktar('envanter')"><i class="fa-solid fa-file-import"></i> Excel'den Aktar</button>
                <button class="btn btn-primary" onclick="Pages.envanterForm()"><i class="fa-solid fa-plus"></i> Envanter Ekle</button></div>` : ''}
            <div class="overflow-x-auto">${inv.length ? `<table class="tbl"><thead><tr><th>Laboratuvar</th><th>Cihaz</th><th>Bölüm</th><th>Aktif</th><th>Arızalı</th><th>Yenileme</th><th>Onarım</th><th><span class="sr-only">İşlemler</span></th></tr></thead>
                <tbody>${inv.map(x => `<tr>
                    <td>${esc(x.labName)} ${x.isSharedFaculty ? badge('mavi', 'Fakülte ortak') : ''}</td>
                    <td><p>${esc(x.itemName)}</p><p class="text-xs text-slate-600">${esc(x.category)}</p></td>
                    <td class="text-xs">${esc(x.departmentName)}</td>
                    <td class="font-semibold text-emerald-700">${x.activeCount}</td>
                    <td class="font-semibold ${x.faultyCount ? 'text-rose-700' : ''}">${x.faultyCount}</td>
                    <td class="whitespace-nowrap">${tl(x.unitReplacementCost)}</td>
                    <td class="whitespace-nowrap">${x.unitRepairCost ? tl(x.unitRepairCost) : '<span class="text-xs text-slate-500">—</span>'}</td>
                    <td class="text-right whitespace-nowrap">${x.duzenleyebilir ? `<button class="btn btn-sm btn-light" onclick="Pages.envanterForm(${x.id})" title="Düzenle"><i class="fa-solid fa-pen"></i></button>
                        <button class="btn btn-sm btn-light text-rose-600" onclick="Pages.sil('/inventory/${x.id}','Envanter kalemi silinsin mi?')" title="Sil"><i class="fa-solid fa-trash"></i></button>` : ''}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-boxes-stacked', 'Envanter kaydı yok.')}</div>`;
    } else {
        icerik = `
            ${yon ? `<div class="flex justify-end mb-4"><button class="btn btn-primary" onclick="Pages.dersForm()"><i class="fa-solid fa-plus"></i> Ders Gereksinimi Ekle</button></div>` : ''}
            <div class="overflow-x-auto">${crs.length ? `<table class="tbl"><thead><tr><th>Ders</th><th>Bölüm</th><th>Kayıtlı Öğrenci</th><th>Şube</th><th>Öğrenci / Cihaz</th><th>Kullanılan Envanter</th><th><span class="sr-only">İşlemler</span></th></tr></thead>
                <tbody>${crs.map(x => `<tr>
                    <td><p class="font-semibold">${esc(x.courseCode)}</p><p class="text-xs text-slate-600">${esc(x.courseName)}</p></td>
                    <td class="text-xs">${esc(x.departmentName)}</td><td>${x.enrolledStudents}</td><td>${x.sectionCount}</td><td>${x.studentsPerGroup}</td>
                    <td class="text-xs">${esc(x.inventoryName)}</td>
                    <td class="text-right whitespace-nowrap">${x.duzenleyebilir ? `<button class="btn btn-sm btn-light" onclick="Pages.dersForm(${x.id})" title="Düzenle"><i class="fa-solid fa-pen"></i></button>
                        <button class="btn btn-sm btn-light text-rose-600" onclick="Pages.sil('/courses/${x.id}','Ders gereksinimi silinsin mi?')" title="Sil"><i class="fa-solid fa-trash"></i></button>` : ''}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-book', 'Ders gereksinimi yok.')}</div>`;
    }

    root.innerHTML = `<div class="card p-5"><div class="flex gap-1 border-b mb-5 overflow-x-auto" role="tablist">${tab('analiz', 'Kapasite Analizi')}${yon ? tab('plan', 'Yatırım Planı') : ''}${tab('envanter', 'Laboratuvar Envanteri')}${tab('dersler', 'Ders Gereksinimleri')}</div>${icerik}</div>`;
    $$('[data-tab]').forEach(b => b.onclick = () => { App.altyapiSekme = b.dataset.tab; refresh(); });
    const auto = $('#btnAuto');
    if (auto) auto.onclick = async () => {
        auto.disabled = true;
        try { const r = await api('/capacity/create-needs', { method: 'POST' }); toast(r.mesaj, r.olusan ? 'success' : 'info'); refresh(); }
        catch (e) { toast(e.message, 'error'); auto.disabled = false; }
    };
};

/** Genel silme yardımcısı. */
Pages.sil = async (path, soru) => {
    if (!await confirmBox('Silme onayı', soru, { okLabel: 'Sil' })) return;
    try { const r = await api(path, { method: 'DELETE' }); toast(r.mesaj || 'Silindi.'); refresh(); }
    catch (e) { toast(e.message, 'error'); }
};

const kendiBolumleri = () => isYonetim() ? App.meta.bolumler : App.meta.bolumler.filter(b => b.id === App.user.departmentId);

Pages.envanterForm = (id) => {
    const x = id ? App.inv.find(i => i.id === id) : {};
    Modal.open({
        title: id ? 'Envanter Düzenle' : 'Envanter Ekle', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div><label class="lbl">Bölüm *</label><select name="departmentId" class="inp">${options(kendiBolumleri(), x.departmentId, { value: d => d.id, label: d => d.name })}</select></div>
            <div><label class="lbl">Kategori</label><select name="category" class="inp">${options(App.meta.ihtiyacKategorileri, x.category || 'Donanım/Teçhizat')}</select></div>
            <div><label class="lbl">Laboratuvar adı *</label><input name="labName" class="inp" maxlength="150" value="${esc(x.labName || '')}"></div>
            <div><label class="lbl">Cihaz / Ekipman adı *</label><input name="itemName" class="inp" maxlength="150" value="${esc(x.itemName || '')}"></div>
            <div><label class="lbl">Aktif (çalışır) adet</label><input name="activeCount" type="number" min="0" class="inp" value="${x.activeCount ?? 0}"></div>
            <div><label class="lbl">Arızalı adet</label><input name="faultyCount" type="number" min="0" class="inp" value="${x.faultyCount ?? 0}"></div>
            <div><label class="lbl">Birim yenileme maliyeti (₺)</label><input name="unitReplacementCost" type="number" min="0" step="0.01" class="inp" value="${x.unitReplacementCost ?? 0}"></div>
            <div><label class="lbl">Birim onarım maliyeti (₺, bilinmiyorsa 0)</label><input name="unitRepairCost" type="number" min="0" step="0.01" class="inp" value="${x.unitRepairCost ?? 0}"></div>
            <label class="flex items-center gap-2 text-sm sm:col-span-2"><input name="isSharedFaculty" type="checkbox" ${x.isSharedFaculty ? 'checked' : ''}> Fakülte ortak kullanımı</label>
            <p class="sm:col-span-2 text-[11px] text-slate-600">Onarım maliyeti yenilemeden düşükse kapasite analizi arızalı cihazların önce onarılmasını önerir.</p>
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData(); f.departmentId = Number(f.departmentId);
                f.activeCount ??= 0; f.faultyCount ??= 0; f.unitReplacementCost ??= 0; f.unitRepairCost ??= 0;
                await api(id ? `/inventory/${id}` : '/inventory', { method: id ? 'PUT' : 'POST', body: f });
                Modal.close(); toast('Envanter kaydedildi.'); refresh();
            }
        }],
    });
};

Pages.dersForm = (id) => {
    const x = id ? App.crs.find(i => i.id === id) : { studentsPerGroup: 2, sectionCount: 1 };
    Modal.open({
        title: id ? 'Ders Gereksinimi Düzenle' : 'Ders Gereksinimi Ekle', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div><label class="lbl">Bölüm *</label><select name="departmentId" class="inp">${options(kendiBolumleri(), x.departmentId, { value: d => d.id, label: d => d.name })}</select></div>
            <div><label class="lbl">Ders kodu *</label><input name="courseCode" class="inp" maxlength="20" value="${esc(x.courseCode || '')}"></div>
            <div class="sm:col-span-2"><label class="lbl">Ders adı *</label><input name="courseName" class="inp" maxlength="150" value="${esc(x.courseName || '')}"></div>
            <div><label class="lbl">Kayıtlı öğrenci</label><input name="enrolledStudents" type="number" min="0" class="inp" value="${x.enrolledStudents ?? 0}"></div>
            <div><label class="lbl">Şube / oturum sayısı</label><input name="sectionCount" type="number" min="1" max="50" class="inp" value="${x.sectionCount ?? 1}"></div>
            <div><label class="lbl">Cihaz başına öğrenci (MÜDEK standardı)</label><input name="studentsPerGroup" type="number" min="1" class="inp" value="${x.studentsPerGroup ?? 2}"></div>
            <div><label class="lbl">Kullanılan envanter *</label><select name="inventoryId" class="inp">${options(App.inv, x.inventoryId, { value: i => i.id, label: i => `${i.labName} / ${i.itemName} (${i.departmentName})` })}</select></div>
            <p class="sm:col-span-2 text-[11px] text-slate-600">Ders farklı saatlerde birden fazla şubede yapılıyorsa öğrenciler şubelere bölünür ve aynı anda gereken cihaz sayısı azalır.</p>
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData(); f.departmentId = Number(f.departmentId); f.inventoryId = Number(f.inventoryId);
                f.enrolledStudents ??= 0; f.studentsPerGroup ??= 1; f.sectionCount ??= 1;
                await api(id ? `/courses/${id}` : '/courses', { method: id ? 'PUT' : 'POST', body: f });
                Modal.close(); toast('Ders gereksinimi kaydedildi.'); refresh();
            }
        }],
    });
};

/** Excel/CSV'den toplu aktarım: şablon indir → dosya seç → önizle (hatalar satır satır) → kaydet. */
Pages.iceAktar = (tur) => {
    const ayar = {
        envanter: { baslik: 'Envanteri Excel/CSV\'den Aktar', uc: '/import/inventory', sablon: '/import/template/envanter' },
        kullanici: { baslik: 'Kullanıcıları Excel/CSV\'den Aktar', uc: '/import/users', sablon: '/import/template/kullanici' },
    }[tur];
    const gonder = async (kaydet) => {
        const f = $('#iaDosya').files[0];
        if (!f) throw new Error('Lütfen bir CSV dosyası seçin.');
        const fd = new FormData();
        fd.append('file', f);
        if (tur === 'kullanici') fd.append('geciciSifre', $('#iaSifre').value);
        const r = await api(`${ayar.uc}?kaydet=${kaydet}`, { method: 'POST', form: fd });
        if (r.kaydedildi) { Modal.close(); toast(r.mesaj); refresh(); return; }
        const sonuc = $('#iaSonuc');
        const satirlar = r.onizleme || [];
        sonuc.innerHTML = `
            ${r.hatalar.length ? `<div class="bg-rose-50 border border-rose-200 rounded-xl p-3 text-xs text-rose-800" role="alert">
                <p class="font-semibold mb-1">${r.hatalar.length} satırda hata var; düzeltip tekrar yükleyin (hiçbir kayıt eklenmedi):</p>
                <ul class="list-disc ml-5 space-y-0.5 max-h-40 overflow-y-auto">${r.hatalar.map(h => `<li>Satır ${h.satir}: ${esc(h.mesaj)}</li>`).join('')}</ul></div>`
                : `<div class="bg-emerald-50 border border-emerald-200 rounded-xl p-3 text-xs text-emerald-800">${r.gecerli} satır hatasız. Kaydetmek için "Kaydet" düğmesine basın.</div>`}
            ${r.sifreHatasi ? `<p class="text-xs text-rose-700 mt-2" role="alert">${esc(r.sifreHatasi)}</p>` : ''}
            ${satirlar.length ? `<div class="border rounded-xl overflow-x-auto mt-3 max-h-56"><table class="tbl"><thead><tr>${Object.keys(satirlar[0]).map(k => `<th>${esc(k)}</th>`).join('')}</tr></thead>
                <tbody>${satirlar.map(s => `<tr>${Object.values(s).map(v => `<td class="text-xs">${esc(typeof v === 'boolean' ? (v ? 'Evet' : 'Hayır') : v)}</td>`).join('')}</tr>`).join('')}</tbody></table></div>` : ''}`;
    };
    Modal.open({
        title: ayar.baslik, size: 'max-w-3xl',
        body: `<div class="space-y-4">
            <ol class="list-decimal ml-5 text-sm text-slate-700 space-y-1">
                <li><button type="button" class="text-indigo-700 font-semibold hover:underline" id="iaSablon">Şablonu indirin</button> ve Excel'de doldurun.</li>
                <li>Excel'de <b>Farklı Kaydet → CSV</b> seçerek kaydedin (Türkçe karakterler korunur).</li>
                <li>Dosyayı seçip önizleyin; hata yoksa kaydedin. Tek bir hatalı satır varsa hiçbir kayıt eklenmez.</li>
            </ol>
            <div><label class="lbl">CSV dosyası</label><input id="iaDosya" type="file" accept=".csv,.txt" class="inp"></div>
            ${tur === 'kullanici' ? `<div><label class="lbl">Tüm yeni kullanıcılar için geçici şifre</label><input id="iaSifre" type="text" class="inp" autocomplete="new-password">
                <p class="text-[11px] text-slate-600 mt-1">Kullanıcılar ilk girişte kendi şifrelerini belirlemek zorundadır. Listede rektör/dekan varsa en az 10 karakter gerekir.</p></div>` : ''}
            <div id="iaSonuc"></div>
        </div>`,
        onOpen: () => { $('#iaSablon').onclick = () => download(ayar.sablon); },
        actions: [
            { label: '<i class="fa-solid fa-magnifying-glass"></i> Önizle', cls: 'btn-light', onClick: () => gonder(false) },
            { label: '<i class="fa-solid fa-floppy-disk"></i> Kaydet', onClick: () => gonder(true) },
        ],
    });
};

// ===================================================================
// İHTİYAÇ TALEPLERİ
// ===================================================================
Pages.ihtiyaclar = async (root) => {
    const f = App.ihtiyacFiltre ||= { year: new Date().getFullYear(), status: '', departmentId: '' };
    const qs = new URLSearchParams(Object.entries(f).filter(([, v]) => v !== '' && v != null)).toString();
    const list = await api('/needs?' + qs);
    App.needs = list;
    const toplam = list.filter(n => n.status !== 'Reddedildi').reduce((s, n) => s + n.total, 0);
    const kararBtn = (n) => {
        const b = [];
        if (n.islemler.includes('bolum_onay')) b.push(`<button class="btn btn-sm btn-success" onclick="Pages.karar(${n.id},'bolum_onay')" title="Bölüm onayı"><i class="fa-solid fa-check"></i> Bölüm</button>`);
        if (n.islemler.includes('dekan_onay')) b.push(`<button class="btn btn-sm btn-success" onclick="Pages.karar(${n.id},'dekan_onay')" title="Dekanlık onayı"><i class="fa-solid fa-check-double"></i> Onayla</button>`);
        if (n.islemler.includes('tamamla')) b.push(`<button class="btn btn-sm btn-primary" onclick="Pages.karar(${n.id},'tamamla')" title="Satın alındı"><i class="fa-solid fa-flag-checkered"></i></button>`);
        if (n.islemler.includes('reddet')) b.push(`<button class="btn btn-sm btn-light text-rose-600" onclick="Pages.karar(${n.id},'reddet')" title="Reddet"><i class="fa-solid fa-xmark"></i></button>`);
        if (n.islemler.includes('geri_al')) b.push(`<button class="btn btn-sm btn-light" onclick="Pages.karar(${n.id},'geri_al')" title="Başa al"><i class="fa-solid fa-rotate-left"></i></button>`);
        if (n.islemler.includes('duzenle')) b.push(`<button class="btn btn-sm btn-light" onclick="Pages.ihtiyacForm(${n.id})" title="Düzenle"><i class="fa-solid fa-pen"></i></button>`);
        if (n.islemler.includes('sil')) b.push(`<button class="btn btn-sm btn-light text-rose-600" onclick="Pages.sil('/needs/${n.id}','Talep silinsin mi?')" title="Sil"><i class="fa-solid fa-trash"></i></button>`);
        return b.join(' ');
    };
    root.innerHTML = `
        <div class="space-y-5">
            <div class="card p-4 flex flex-wrap gap-3 items-end">
                <div><label class="lbl">Mali yıl</label><input id="nYear" type="number" class="inp !w-28" value="${esc(f.year)}"></div>
                <div><label class="lbl">Durum</label><select id="nStatus" class="inp">${options(Object.keys(NEED_DURUM), f.status, { label: k => NEED_DURUM[k][1], empty: 'Tümü' })}</select></div>
                ${isYonetim() ? `<div><label class="lbl">Bölüm</label><select id="nDep" class="inp">${deptOptions(f.departmentId, 'Tümü')}</select></div>` : ''}
                <button class="btn btn-light" id="nFilter"><i class="fa-solid fa-filter"></i> Filtrele</button>
                <div class="flex-1"></div>
                <button class="btn btn-primary" onclick="Pages.ihtiyacForm()"><i class="fa-solid fa-plus"></i> Yeni İhtiyaç Talebi</button>
            </div>
            <div class="card p-4 text-xs text-slate-600 flex flex-wrap gap-x-6 gap-y-2 items-center">
                <span><b>Onay akışı:</b> Öğretim üyesi talep eder → ${badge('gri', 'Bölüm Onayı')} → ${badge('sari', 'Dekanlık Onayı')} → ${badge('mavi', 'Satın Alma')} → ${badge('yesil', 'Tamamlandı')}</span>
                <span class="ml-auto">Listelenen toplam (red hariç): <b class="text-slate-800">${tl(toplam)}</b></span>
            </div>
            <div class="card overflow-x-auto">${list.length ? `<table class="tbl"><thead><tr><th>Talep</th><th>Bölüm</th><th>Adet × Birim</th><th>Toplam</th><th>Öncelik</th><th>Durum</th><th class="text-right">İşlem</th></tr></thead>
                <tbody>${list.map(n => `<tr>
                    <td class="max-w-sm"><p class="font-semibold">${esc(n.title)} ${n.autoGenerated ? '<span class="badge bd-mavi">Otomatik</span>' : ''}</p>
                        <p class="text-xs text-slate-500 line-clamp-2" title="${esc(n.justification)}">${esc(n.justification)}</p>
                        <p class="text-[11px] text-slate-500 mt-1">${esc(n.requestedBy || '')} · ${fmtDate(n.createdAt)} · ${esc(n.category)}</p></td>
                    <td class="text-xs">${esc(n.departmentName)}</td>
                    <td class="whitespace-nowrap text-xs">${n.quantity} × ${tl(n.unitCost)}</td>
                    <td class="whitespace-nowrap font-semibold">${tl(n.total)}</td>
                    <td class="text-xs">${n.priority === 'Kritik (MÜDEK)' ? badge('kirmizi', n.priority) : esc(n.priority)}</td>
                    <td>${badge(...NEED_DURUM[n.status])}${n.decisionNote ? `<p class="text-[11px] text-slate-500 mt-1" title="${esc(n.decisionNote)}">${esc(n.decidedBy || '')}: ${esc(n.decisionNote.length > 50 ? n.decisionNote.slice(0, 50) + '…' : n.decisionNote)}</p>` : ''}</td>
                    <td class="text-right whitespace-nowrap">${kararBtn(n)}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-cart-shopping', 'Bu kriterlere uygun ihtiyaç talebi yok.')}</div>
        </div>`;
    $('#nFilter').onclick = () => { f.year = $('#nYear').value; f.status = $('#nStatus').value; f.departmentId = $('#nDep')?.value || ''; refresh(); };
};

Pages.ihtiyacForm = (id) => {
    const x = id ? App.needs.find(n => n.id === id) : { departmentId: App.user.departmentId, criterionNo: 7, priority: 'Orta', quantity: 1, unitCost: 0, fiscalYear: new Date().getFullYear() };
    Modal.open({
        title: id ? 'İhtiyaç Talebini Düzenle' : 'Yeni İhtiyaç Talebi', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div class="sm:col-span-2"><label class="lbl">Talep başlığı *</label><input name="title" class="inp" maxlength="200" value="${esc(x.title || '')}" placeholder="Örn. Dijital osiloskop"></div>
            <div><label class="lbl">Bölüm *</label><select name="departmentId" class="inp">${options(kendiBolumleri(), x.departmentId, { value: d => d.id, label: d => d.name })}</select></div>
            <div><label class="lbl">Kategori *</label><select name="category" class="inp">${options(App.meta.ihtiyacKategorileri, x.category)}</select></div>
            <div><label class="lbl">Adet *</label><input name="quantity" type="number" min="1" class="inp" value="${x.quantity}"></div>
            <div><label class="lbl">Birim maliyet (₺) *</label><input name="unitCost" type="number" min="0" step="0.01" class="inp" value="${x.unitCost}"></div>
            <div><label class="lbl">Öncelik</label><select name="priority" class="inp">${options(App.meta.oncelikler, x.priority)}</select></div>
            <div><label class="lbl">İlgili MÜDEK ölçütü</label><select name="criterionNo" class="inp">${olcutOptions(x.criterionNo)}</select></div>
            <div><label class="lbl">Mali yıl</label><input name="fiscalYear" type="number" class="inp" value="${x.fiscalYear}"></div>
            <div class="flex items-end"><p class="text-sm">Toplam: <b id="nTotal">${tl(x.quantity * x.unitCost)}</b></p></div>
            <div class="sm:col-span-2"><label class="lbl">Gerekçe (akreditasyon ilişkisi) *</label><textarea name="justification" class="inp" maxlength="2000" placeholder="Hangi ders / program çıktısı için, kaç öğrenciyi etkiliyor?">${esc(x.justification || '')}</textarea></div>
        </div>`,
        onOpen: () => {
            const upd = () => { const f = formData(); $('#nTotal').textContent = tl((f.quantity || 0) * (f.unitCost || 0)); };
            $$('#modalBody [name=quantity], #modalBody [name=unitCost]').forEach(i => i.oninput = upd);
        },
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData(); f.departmentId = Number(f.departmentId); f.criterionNo = Number(f.criterionNo);
                f.quantity ??= 0; f.unitCost ??= 0;
                const r = await api(id ? `/needs/${id}` : '/needs', { method: id ? 'PUT' : 'POST', body: f });
                Modal.close(); toast(r.mesaj || 'Kaydedildi.'); refresh();
            }
        }],
    });
};

Pages.karar = (id, karar) => {
    const n = App.needs.find(x => x.id === id);
    const ad = { bolum_onay: 'Bölüm Onayı Ver', dekan_onay: 'Dekanlık Onayı Ver', reddet: 'Talebi Reddet', tamamla: 'Tamamlandı Olarak İşaretle', geri_al: 'Talebi Başa Al' }[karar];
    Modal.open({
        title: ad,
        body: `<p class="mb-3"><b>${esc(n.title)}</b> · ${tl(n.total)}</p>
               <label class="lbl">${karar === 'reddet' ? 'Ret gerekçesi *' : 'Not (isteğe bağlı)'}</label><textarea id="kNot" class="inp" maxlength="1000"></textarea>`,
        actions: [{
            label: ad, cls: karar === 'reddet' ? 'btn-danger' : 'btn-primary', onClick: async () => {
                // beklenenDurum: bu arada başka bir yönetici karar verdiyse sunucu işlemi reddeder
                const r = await api(`/needs/${id}/decision`, { method: 'POST', body: { karar, not: $('#kNot').value, beklenenDurum: n.status } });
                Modal.close(); toast(r.mesaj); refresh();
            }
        }],
    });
};

// ===================================================================
// BÜTÇE & GİDERLER (Ölçüt 8)
// ===================================================================
Pages.butce = async (root) => {
    const yil = App.butceYil ||= new Date().getFullYear();
    const [ozet, giderler, odenekler] = await Promise.all([
        api(`/budget/summary?year=${yil}`), api(`/expenses?year=${yil}`), api(`/budget/allocations?year=${yil}`)]);
    App.odenekler = odenekler;
    const yon = isYonetim();
    const kalan = ozet.toplamOdenek - ozet.toplamHarcanan;
    const kart = (t, v, c) => `<div class="card p-4"><p class="text-xs text-slate-500">${t}</p><p class="text-xl font-bold text-${c}-700 mt-1">${tl(v)}</p></div>`;

    root.innerHTML = `
        <div class="space-y-6">
            <div class="flex flex-wrap gap-3 items-end justify-between">
                <div class="flex gap-2 items-end"><div><label class="lbl">Mali yıl</label><input id="bYil" type="number" class="inp !w-28" value="${yil}"></div><button class="btn btn-light" id="bGo">Göster</button></div>
                <div class="flex gap-2">
                    <button class="btn btn-light" onclick="download('/budget/report.csv?year=${yil}')"><i class="fa-solid fa-file-csv"></i> ÖDR Ölçüt 8 Tablosu (Excel uyumlu CSV)</button>
                    ${yon ? `<button class="btn btn-primary" onclick="Pages.giderForm()"><i class="fa-solid fa-plus"></i> Gider Ekle</button>` : ''}
                </div>
            </div>
            <div class="grid grid-cols-2 lg:grid-cols-5 gap-4">
                ${kart('Toplam Ödenek', ozet.toplamOdenek, 'slate')}${kart('Harcanan', ozet.toplamHarcanan, 'indigo')}
                ${kart('Kalan', kalan, kalan < 0 ? 'rose' : 'emerald')}${kart('Onaylı Talep (alınacak)', ozet.toplamOnayliTalep, 'amber')}${kart('Onay Bekleyen Talep', ozet.toplamBekleyenTalep, 'slate')}
            </div>
            <div class="grid lg:grid-cols-3 gap-6">
                <div class="card p-5 lg:col-span-2 overflow-x-auto">
                    <div class="flex justify-between items-center mb-3"><h3 class="font-bold">Kategori Bazında Bütçe</h3>${yon ? `<button class="btn btn-sm btn-light" onclick="Pages.odenekYonet()"><i class="fa-solid fa-sliders"></i> Ödenekleri Yönet</button>` : ''}</div>
                    <table class="tbl"><thead><tr><th>Kategori</th><th>Ödenek</th><th>Harcanan</th><th>Kalan</th><th class="w-40">Kullanım</th><th>Onaylı Talep</th></tr></thead>
                    <tbody>${ozet.kategoriler.map(k => `<tr><td class="font-medium">${esc(k.kategori)}</td><td class="whitespace-nowrap">${tl(k.odenek)}</td><td class="whitespace-nowrap">${tl(k.harcanan)}</td>
                        <td class="whitespace-nowrap ${k.kalan < 0 ? 'text-rose-600 font-semibold' : ''}">${tl(k.kalan)}</td>
                        <td>${k.kullanimOrani == null ? '<span class="text-xs text-slate-500">ödenek yok</span>' : `<div class="prog"><span style="width:${Math.min(100, k.kullanimOrani)}%;background:${k.kullanimOrani > 90 ? '#e11d48' : k.kullanimOrani > 70 ? '#f59e0b' : '#059669'}"></span></div><p class="text-[11px] text-slate-500 mt-0.5">%${k.kullanimOrani.toLocaleString('tr-TR')}</p>`}</td>
                        <td class="whitespace-nowrap">${tl(k.onayliTalep)}</td></tr>`).join('') || `<tr><td colspan="6">${emptyState('fa-coins', 'Bu yıl için bütçe verisi yok.')}</td></tr>`}</tbody></table>
                </div>
                <div class="card p-5"><h3 class="font-bold">Aylık Harcama</h3><div class="h-64 mt-3"><canvas id="chMonthly"></canvas></div></div>
            </div>
            ${ozet.bolumler.length ? `<div class="card p-5 overflow-x-auto"><h3 class="font-bold mb-3">Bölüm Bazında</h3><table class="tbl"><thead><tr><th>Bölüm</th><th>Harcanan</th><th>Onaylı Talep</th><th>Onay Bekleyen</th></tr></thead>
                <tbody>${ozet.bolumler.map(b => `<tr><td>${esc(b.bolum)}</td><td>${tl(b.harcanan)}</td><td>${tl(b.onayliTalep)}</td><td>${tl(b.bekleyenTalep)}</td></tr>`).join('')}</tbody></table></div>` : ''}
            <div class="card p-5 overflow-x-auto"><h3 class="font-bold mb-3">Gider Kayıtları</h3>
                ${giderler.length ? `<table class="tbl"><thead><tr><th>Tarih</th><th>Gider</th><th>Bölüm</th><th>Kategori</th><th>Tedarikçi / Fatura</th><th>Tutar</th><th></th></tr></thead>
                <tbody>${giderler.map(e => `<tr>
                    <td class="whitespace-nowrap text-xs">${fmtDate(e.expenseDate)}</td>
                    <td><p class="font-medium">${esc(e.title)}</p>${e.needTitle ? `<p class="text-[11px] text-indigo-600">Talep: ${esc(e.needTitle)}</p>` : ''}${e.description ? `<p class="text-[11px] text-slate-500">${esc(e.description)}</p>` : ''}</td>
                    <td class="text-xs">${esc(e.departmentName)}</td><td class="text-xs">${esc(e.category)}</td>
                    <td class="text-xs">${esc(e.supplier || '-')}<br><span class="text-slate-500">${esc(e.invoiceNo || '')}</span></td>
                    <td class="whitespace-nowrap font-semibold">${tl(e.amount)}</td>
                    <td class="text-right whitespace-nowrap">${e.faturaVar ? `<button class="btn btn-sm btn-light" onclick="download('/expenses/${e.id}/invoice')" title="Fatura"><i class="fa-solid fa-paperclip"></i></button>` : ''}
                        ${yon ? `<button class="btn btn-sm btn-light text-rose-600" onclick="Pages.sil('/expenses/${e.id}','Gider kaydı silinsin mi?')"><i class="fa-solid fa-trash"></i></button>` : ''}</td>
                </tr>`).join('')}</tbody></table>` : emptyState('fa-receipt', 'Bu yıl için gider kaydı yok.')}
            </div>
        </div>`;
    $('#bGo').onclick = () => { App.butceYil = Number($('#bYil').value) || new Date().getFullYear(); refresh(); };
    chart('chMonthly', {
        type: 'bar',
        data: { labels: ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'], datasets: [{ label: 'Harcama', data: ozet.aylik.map(a => a.tutar), backgroundColor: '#6366f1', borderRadius: 6 }] },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false }, tooltip: { callbacks: { label: c => tl(c.raw) } } }, scales: { y: { ticks: { callback: v => (v / 1000).toLocaleString('tr-TR') + ' bin' } } } },
    });
};

Pages.giderForm = async () => {
    const yil = App.butceYil || new Date().getFullYear();
    const talepler = (await api(`/needs?year=${yil}`)).filter(n => n.status === 'DekanlikOnayli' || n.status === 'Tamamlandi');
    Modal.open({
        title: 'Gider Ekle', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div class="sm:col-span-2"><label class="lbl">Gider başlığı *</label><input name="title" class="inp" maxlength="200"></div>
            <div><label class="lbl">Kategori *</label><select name="category" class="inp">${options(App.meta.ihtiyacKategorileri)}</select></div>
            <div><label class="lbl">Bölüm</label><select name="departmentId" class="inp">${deptOptions('', 'Fakülte geneli')}</select></div>
            <div><label class="lbl">Tutar (₺) *</label><input name="amount" type="number" min="0.01" step="0.01" class="inp"></div>
            <div><label class="lbl">Gider tarihi *</label><input name="expenseDate" type="date" class="inp" value="${toDateInput(new Date())}"></div>
            <div><label class="lbl">Tedarikçi</label><input name="supplier" class="inp" maxlength="150"></div>
            <div><label class="lbl">Fatura no</label><input name="invoiceNo" class="inp" maxlength="50"></div>
            <div class="sm:col-span-2"><label class="lbl">Bağlı ihtiyaç talebi (onaylı)</label><select name="needRequestId" class="inp">${options(talepler, '', { value: n => n.id, label: n => `${n.title} - ${n.departmentName} (${tl(n.total)})`, empty: 'Bağlantı yok' })}</select>
                <p class="text-[11px] text-slate-500 mt-1">Bağlanan onaylı talep otomatik olarak "Tamamlandı" durumuna geçer.</p></div>
            <div class="sm:col-span-2"><label class="lbl">Açıklama</label><input name="description" class="inp" maxlength="1000"></div>
            <div class="sm:col-span-2"><label class="lbl">Fatura / belge (isteğe bağlı)</label><input type="file" id="gFatura" class="inp" accept="${App.meta.izinliUzantilar.join(',')}"></div>
            <input type="hidden" name="fiscalYear" value="${yil}">
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const fd = new FormData();
                for (const el of $$('#modalBody [name]')) fd.append(el.name, el.value);
                const file = $('#gFatura').files[0];
                if (file) fd.append('invoice', file);
                const r = await api('/expenses', { method: 'POST', form: fd });
                Modal.close(); toast(r.mesaj); refresh();
            }
        }],
    });
};

Pages.odenekYonet = () => {
    const yil = App.butceYil;
    const rows = App.odenekler.map(a => `<tr><td class="text-xs">${esc(a.departmentName)}</td><td>${esc(a.category)}</td><td class="whitespace-nowrap">${tl(a.amount)}</td><td class="text-xs text-slate-500">${esc(a.description || '')}</td>
        <td class="text-right"><button class="btn btn-sm btn-light text-rose-600" onclick="Pages.odenekSil(${a.id})"><i class="fa-solid fa-trash"></i></button></td></tr>`).join('');
    Modal.open({
        title: `${yil} Ödenekleri`, size: 'max-w-3xl',
        body: `<div class="space-y-4">
            <div class="border rounded-xl overflow-x-auto"><table class="tbl"><thead><tr><th>Birim</th><th>Kategori</th><th>Tutar</th><th>Açıklama</th><th></th></tr></thead><tbody>${rows || `<tr><td colspan="5" class="text-center text-slate-500">Ödenek yok</td></tr>`}</tbody></table></div>
            <div class="bg-slate-50 rounded-xl p-4 grid sm:grid-cols-4 gap-3 items-end">
                <div><label class="lbl">Birim</label><select name="departmentId" class="inp">${deptOptions('', 'Fakülte geneli')}</select></div>
                <div><label class="lbl">Kategori</label><select name="category" class="inp">${options(App.meta.ihtiyacKategorileri)}</select></div>
                <div><label class="lbl">Tutar (₺)</label><input name="amount" type="number" min="0" step="0.01" class="inp"></div>
                <div><label class="lbl">Açıklama</label><input name="description" class="inp" maxlength="500"></div>
            </div>
        </div>`,
        actions: [{
            label: '<i class="fa-solid fa-plus"></i> Ödenek Ekle', onClick: async () => {
                const f = formData();
                if (f.amount == null || f.amount <= 0) throw new Error('Ödenek tutarını girin.');
                await api('/budget/allocations', { method: 'POST', body: { fiscalYear: yil, departmentId: f.departmentId ? Number(f.departmentId) : null, category: f.category, amount: f.amount, description: f.description } });
                toast('Ödenek eklendi.');
                App.odenekler = await api(`/budget/allocations?year=${yil}`);
                Pages.odenekYonet();
            }
        }],
    });
};
Pages.odenekSil = async (id) => {
    const a = App.odenekler.find(x => x.id === id);
    const onay = await confirmBox('Ödeneği sil', `${a ? `${a.departmentName} · ${a.category} · ${tl(a.amount)}` : 'Bu ödenek'} silinsin mi?`, { okLabel: 'Sil' });
    if (!onay) { Pages.odenekYonet(); return; }
    try {
        await api(`/budget/allocations/${id}`, { method: 'DELETE' });
        toast('Ödenek silindi.');
        App.odenekler = await api(`/budget/allocations?year=${App.butceYil}`);
        Pages.odenekYonet();
    } catch (e) { toast(e.message, 'error'); }
};
// Ödenek penceresi kapanınca bütçe sayfası yenilensin
(function () {
    const orig = Modal.close;
    Modal.close = function () { const wasBudget = $('#modalTitle').textContent.endsWith('Ödenekleri'); orig(); if (wasBudget && App.page === 'butce') refresh(); };
})();

// ===================================================================
// DERS PROGRAMI
// ===================================================================
const GUNLER = ['Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];
const TUR_RENK = { Teorik: 'bg-indigo-50 border-indigo-300 text-indigo-900', Uygulama: 'bg-amber-50 border-amber-300 text-amber-900', Laboratuvar: 'bg-emerald-50 border-emerald-300 text-emerald-900' };

Pages.program = async (root) => {
    const f = App.programFiltre ||= {
        departmentId: App.user.departmentId || (App.meta.bolumler[0]?.id ?? ''),
        mine: App.user.role === 'OgretimUyesi', semester: '', sinif: ''
    };
    const qs = new URLSearchParams();
    if (f.mine) qs.set('mine', 'true'); else if (f.departmentId) qs.set('departmentId', f.departmentId);
    if (f.semester) qs.set('semester', f.semester);
    const d = await api('/schedule?' + qs);
    if (!f.semester && d.donemler.length) { f.semester = d.donemler[0]; }
    let dersler = d.dersler.filter(x => !f.semester || x.semester === f.semester);
    if (f.sinif) dersler = dersler.filter(x => String(x.classYear) === String(f.sinif));
    App.program = dersler;
    const yon = isYonetici();

    const saatler = [];
    for (let h = 8; h <= 18; h++) saatler.push(h);
    const gunSayisi = dersler.some(x => x.dayOfWeek === 6) ? 6 : 5;
    const dk = s => { const [h, m] = s.split(':').map(Number); return h * 60 + m; };
    const top = 8 * 60, px = 1.1; // dakika başına piksel

    const sutun = (g) => {
        const gunDers = dersler.filter(x => x.dayOfWeek === g);
        return `<div class="relative border-l" style="height:${(19 * 60 - top) * px}px">
            ${saatler.map(h => `<div class="absolute left-0 right-0 border-t border-slate-100" style="top:${(h * 60 - top) * px}px"></div>`).join('')}
            ${gunDers.map(x => `<div class="absolute left-1 right-1 rounded-lg border-l-4 border p-1.5 text-[11px] overflow-hidden ${TUR_RENK[x.courseType] || TUR_RENK.Teorik} ${x.duzenleyebilir ? 'cursor-pointer hover:shadow-md' : ''}"
                    style="top:${(dk(x.startTime) - top) * px}px;height:${(dk(x.endTime) - dk(x.startTime)) * px - 2}px" ${x.duzenleyebilir ? `onclick="Pages.programForm(${x.id})"` : ''} title="${esc(x.courseCode + ' ' + x.courseName)}">
                <p class="font-bold truncate">${esc(x.courseCode)} <span class="font-normal">${esc(x.startTime)}-${esc(x.endTime)}</span></p>
                <p class="truncate">${esc(x.courseName)}</p>
                <p class="truncate opacity-75"><i class="fa-solid fa-location-dot"></i> ${esc(x.room)}${x.instructor ? ' · ' + esc(x.instructor) : ''}</p>
            </div>`).join('')}
        </div>`;
    };

    root.innerHTML = `
        <div class="space-y-5">
            <div class="card p-4 flex flex-wrap gap-3 items-end">
                <label class="flex items-center gap-2 text-sm"><input type="checkbox" id="pMine" ${f.mine ? 'checked' : ''}> Yalnızca benim derslerim</label>
                <div><label class="lbl">Bölüm</label><select id="pDep" class="inp" ${f.mine ? 'disabled' : ''}>${deptOptions(f.departmentId)}</select></div>
                <div><label class="lbl">Dönem</label><select id="pSem" class="inp">${options(d.donemler, f.semester, { empty: d.donemler.length ? undefined : '—' })}</select></div>
                <div><label class="lbl">Sınıf</label><select id="pSinif" class="inp">${options([1, 2, 3, 4], f.sinif, { label: s => s + '. sınıf', empty: 'Tümü' })}</select></div>
                <div class="flex-1"></div>
                <div class="flex gap-2 text-xs items-center">${Object.entries(TUR_RENK).map(([t, c]) => `<span class="px-2 py-1 rounded border ${c}">${t}</span>`).join('')}</div>
                <button class="btn btn-light no-print" onclick="window.print()"><i class="fa-solid fa-print"></i> Yazdır</button>
                ${yon ? `<button class="btn btn-primary no-print" onclick="Pages.programForm()"><i class="fa-solid fa-plus"></i> Ders Ekle</button>` : ''}
            </div>
            <div class="card p-4 overflow-x-auto">
                <div class="grid min-w-[760px]" style="grid-template-columns:56px repeat(${gunSayisi}, minmax(130px,1fr))">
                    <div></div>${GUNLER.slice(0, gunSayisi).map(g => `<div class="text-center text-xs font-bold text-slate-600 pb-2">${g}</div>`).join('')}
                    <div class="relative" style="height:${(19 * 60 - top) * px}px">${saatler.map(h => `<div class="absolute right-2 text-[10px] text-slate-500" style="top:${(h * 60 - top) * px - 6}px">${pad(h)}:00</div>`).join('')}</div>
                    ${Array.from({ length: gunSayisi }, (_, i) => sutun(i + 1)).join('')}
                </div>
                ${dersler.length ? '' : '<p class="text-center text-sm text-slate-500 mt-4">Bu filtrede ders bulunmuyor.</p>'}
            </div>
        </div>`;
    $('#pMine').onchange = e => { f.mine = e.target.checked; refresh(); };
    $('#pDep').onchange = e => { f.departmentId = e.target.value; f.semester = ''; refresh(); };
    $('#pSem').onchange = e => { f.semester = e.target.value; refresh(); };
    $('#pSinif').onchange = e => { f.sinif = e.target.value; refresh(); };
};

Pages.programForm = async (id) => {
    const x = id ? App.program.find(p => p.id === id) : {
        departmentId: App.programFiltre.departmentId || App.user.departmentId, semester: App.programFiltre.semester || '',
        courseType: 'Teorik', dayOfWeek: 1, startTime: '09:00', endTime: '11:00', classYear: 1
    };
    const kisiler = await api('/users/lookup');
    Modal.open({
        title: id ? 'Ders Programını Düzenle' : 'Programa Ders Ekle', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div><label class="lbl">Bölüm *</label><select name="departmentId" class="inp">${options(kendiBolumleri(), x.departmentId, { value: d => d.id, label: d => d.name })}</select></div>
            <div><label class="lbl">Dönem *</label><input name="semester" class="inp" maxlength="50" value="${esc(x.semester)}" placeholder="2026-2027 Güz"></div>
            <div><label class="lbl">Ders kodu *</label><input name="courseCode" class="inp" maxlength="20" value="${esc(x.courseCode || '')}"></div>
            <div><label class="lbl">Ders türü</label><select name="courseType" class="inp">${options(App.meta.dersTurleri, x.courseType)}</select></div>
            <div class="sm:col-span-2"><label class="lbl">Ders adı *</label><input name="courseName" class="inp" maxlength="150" value="${esc(x.courseName || '')}"></div>
            <div><label class="lbl">Öğretim üyesi</label><select name="instructorId" class="inp">${options(kisiler, x.instructorId, { value: k => k.id, label: k => k.displayName, empty: '— Seçilmedi —' })}</select></div>
            <div><label class="lbl">Derslik / Laboratuvar *</label><input name="room" class="inp" maxlength="80" value="${esc(x.room || '')}"></div>
            <div><label class="lbl">Gün</label><select name="dayOfWeek" class="inp">${options(GUNLER.map((g, i) => ({ g, i: i + 1 })), x.dayOfWeek, { value: o => o.i, label: o => o.g })}</select></div>
            <div><label class="lbl">Sınıf</label><select name="classYear" class="inp">${options([1, 2, 3, 4], x.classYear, { label: s => s + '. sınıf' })}</select></div>
            <div><label class="lbl">Başlangıç</label><input name="startTime" type="time" step="300" class="inp" value="${esc(x.startTime)}"></div>
            <div><label class="lbl">Bitiş</label><input name="endTime" type="time" step="300" class="inp" value="${esc(x.endTime)}"></div>
            <p class="sm:col-span-2 text-[11px] text-slate-500">Kaydederken aynı dönem/gün/saatte derslik ve öğretim üyesi çakışması otomatik kontrol edilir.</p>
        </div>`,
        actions: [
            ...(id ? [{ label: '<i class="fa-solid fa-trash"></i> Sil', cls: 'btn-danger', onClick: async () => { await api(`/schedule/${id}`, { method: 'DELETE' }); Modal.close(); toast('Ders programdan kaldırıldı.'); refresh(); } }] : []),
            {
                label: 'Kaydet', onClick: async () => {
                    const f = formData();
                    const body = { ...f, departmentId: Number(f.departmentId), dayOfWeek: Number(f.dayOfWeek), classYear: Number(f.classYear), instructorId: f.instructorId ? Number(f.instructorId) : null };
                    await api(id ? `/schedule/${id}` : '/schedule', { method: id ? 'PUT' : 'POST', body });
                    App.programFiltre.semester = body.semester;
                    Modal.close(); toast('Ders programı kaydedildi.'); refresh();
                }
            }],
    });
};

// ===================================================================
// FAKÜLTE TAKVİMİ
// ===================================================================
const ETK_RENK = { 'Toplantı': 'indigo', 'MÜDEK Ziyareti': 'rose', 'Sınav Dönemi': 'amber', 'Son Tarih': 'orange', 'Akademik Takvim': 'emerald', 'Diğer': 'slate' };

Pages.takvim = async (root) => {
    const ay = App.takvimAy ||= (() => { const n = new Date(); return new Date(n.getFullYear(), n.getMonth(), 1); })();
    const bas = new Date(ay.getFullYear(), ay.getMonth(), 1), bit = new Date(ay.getFullYear(), ay.getMonth() + 1, 0, 23, 59);
    const list = await api(`/events?from=${bas.toISOString()}&to=${bit.toISOString()}`);
    const ilkGun = (bas.getDay() + 6) % 7; // Pazartesi=0
    const gunSayisi = bit.getDate();
    const ayniGun = (a, b) => a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
    const gunEtkinlik = (gun) => {
        const g0 = new Date(ay.getFullYear(), ay.getMonth(), gun), g1 = new Date(ay.getFullYear(), ay.getMonth(), gun, 23, 59, 59);
        return list.filter(e => new Date(e.startDate) <= g1 && new Date(e.endDate || e.startDate) >= g0);
    };
    let hucreler = '';
    for (let i = 0; i < ilkGun; i++) hucreler += '<div class="bg-slate-50/60 min-h-[96px]"></div>';
    for (let g = 1; g <= gunSayisi; g++) {
        const bugun = ayniGun(new Date(), new Date(ay.getFullYear(), ay.getMonth(), g));
        hucreler += `<div class="bg-white min-h-[96px] p-1.5 ${bugun ? 'ring-2 ring-indigo-500 ring-inset' : ''}">
            <div class="text-xs font-semibold ${bugun ? 'text-indigo-600' : 'text-slate-500'}">${g}</div>
            ${gunEtkinlik(g).slice(0, 3).map(e => `<div class="mt-1 text-[10px] leading-tight px-1.5 py-0.5 rounded bg-${ETK_RENK[e.type] || 'slate'}-100 text-${ETK_RENK[e.type] || 'slate'}-800 truncate" title="${esc(e.title)}">${esc(e.title)}</div>`).join('')}
            ${gunEtkinlik(g).length > 3 ? `<div class="text-[10px] text-slate-500 mt-0.5">+${gunEtkinlik(g).length - 3} daha</div>` : ''}
        </div>`;
    }
    const ayAdi = ay.toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' });
    root.innerHTML = `
        <div class="grid xl:grid-cols-3 gap-6">
            <div class="card p-5 xl:col-span-2">
                <div class="flex flex-wrap items-center justify-between gap-2 mb-4">
                    <div class="flex items-center gap-2">
                        <button class="btn btn-light btn-sm" id="tPrev"><i class="fa-solid fa-chevron-left"></i></button>
                        <h3 class="font-bold text-lg capitalize w-44 text-center">${esc(ayAdi)}</h3>
                        <button class="btn btn-light btn-sm" id="tNext"><i class="fa-solid fa-chevron-right"></i></button>
                        <button class="btn btn-light btn-sm" id="tToday">Bugün</button>
                    </div>
                    ${isYonetici() ? `<button class="btn btn-primary" onclick="Pages.etkinlikForm()"><i class="fa-solid fa-plus"></i> Etkinlik</button>` : ''}
                </div>
                <div class="grid grid-cols-7 gap-px bg-slate-200 border rounded-xl overflow-hidden">
                    ${['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'].map(g => `<div class="bg-slate-50 text-center text-xs font-bold text-slate-500 py-2">${g}</div>`).join('')}
                    ${hucreler}
                </div>
            </div>
            <div class="card p-5">
                <h3 class="font-bold mb-3">Bu Ayın Etkinlikleri</h3>
                ${list.length ? list.map(e => `<div class="py-2.5 border-b last:border-0 flex gap-3">
                    <span class="w-2 rounded-full bg-${ETK_RENK[e.type] || 'slate'}-500 shrink-0"></span>
                    <div class="flex-1 min-w-0">
                        <p class="font-medium text-sm">${esc(e.title)}</p>
                        <p class="text-xs text-slate-500">${fmtDT(e.startDate)}${e.endDate ? ' – ' + fmtDT(e.endDate) : ''}</p>
                        <p class="text-xs text-slate-500">${esc(e.type)}${e.location ? ' · ' + esc(e.location) : ''}</p>
                        ${e.description ? `<p class="text-xs text-slate-500 mt-1">${esc(e.description)}</p>` : ''}
                    </div>
                    ${e.silinebilir ? `<button class="btn btn-sm btn-light text-rose-600 self-start" onclick="Pages.sil('/events/${e.id}','Etkinlik silinsin mi?')"><i class="fa-solid fa-trash"></i></button>` : ''}
                </div>`).join('') : emptyState('fa-calendar-xmark', 'Bu ay etkinlik yok.')}
            </div>
        </div>`;
    $('#tPrev').onclick = () => { App.takvimAy = new Date(ay.getFullYear(), ay.getMonth() - 1, 1); refresh(); };
    $('#tNext').onclick = () => { App.takvimAy = new Date(ay.getFullYear(), ay.getMonth() + 1, 1); refresh(); };
    $('#tToday').onclick = () => { App.takvimAy = null; refresh(); };
};

Pages.etkinlikForm = () => {
    const v = new Date(); v.setDate(v.getDate() + 1); v.setHours(10, 0, 0, 0);
    Modal.open({
        title: 'Takvime Etkinlik Ekle',
        body: `<div class="grid gap-4">
            <div><label class="lbl">Başlık *</label><input name="title" class="inp" maxlength="200"></div>
            <div><label class="lbl">Tür</label><select name="type" class="inp">${options(App.meta.etkinlikTurleri)}</select></div>
            <div class="grid grid-cols-2 gap-3">
                <div><label class="lbl">Başlangıç *</label><input name="startDate" type="datetime-local" class="inp" value="${toLocalInput(v)}"></div>
                <div><label class="lbl">Bitiş</label><input name="endDate" type="datetime-local" class="inp"></div>
            </div>
            <div><label class="lbl">Yer</label><input name="location" class="inp" maxlength="150"></div>
            <div><label class="lbl">Açıklama</label><textarea name="description" class="inp" maxlength="1000"></textarea></div>
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData();
                await api('/events', { method: 'POST', body: { ...f, startDate: fromLocalInput(f.startDate), endDate: fromLocalInput(f.endDate) } });
                Modal.close(); toast('Etkinlik eklendi.'); refresh();
            }
        }],
    });
};

// ===================================================================
// ÖDR RAPORLARI
// ===================================================================
Pages.raporlar = async (root) => {
    const yil = new Date().getFullYear();
    const kart = (icon, color, title, desc, btns) => `
        <div class="card p-5 flex flex-col gap-3">
            <div class="w-11 h-11 rounded-xl bg-${color}-50 text-${color}-600 flex items-center justify-center text-lg"><i class="fa-solid ${icon}"></i></div>
            <div><h3 class="font-bold">${title}</h3><p class="text-xs text-slate-500 mt-1">${desc}</p></div>
            <div class="mt-auto flex flex-wrap gap-2">${btns}</div>
        </div>`;
    root.innerHTML = `
        <div class="grid sm:grid-cols-2 xl:grid-cols-3 gap-5">
            ${kart('fa-print', 'indigo', 'ÖDR Özet Raporu', 'Ölçüt 7 kapasite analizi, Ölçüt 8 bütçe tablosu ve belge teslim durumunu tek sayfada yazdırın veya PDF olarak kaydedin.',
                `<button class="btn btn-primary" onclick="Pages.odrRapor()"><i class="fa-solid fa-file-pdf"></i> Raporu Oluştur</button>`)}
            ${kart('fa-file-csv', 'emerald', 'Ölçüt 8 Bütçe Tablosu', 'Kategori ve bölüm bazında ödenek, harcama ve talepler (Excel ile açılır).',
                `<button class="btn btn-light" onclick="download('/budget/report.csv?year=${yil}')"><i class="fa-solid fa-download"></i> ${yil}</button><button class="btn btn-light" onclick="download('/budget/report.csv?year=${yil - 1}')">${yil - 1}</button>`)}
            ${kart('fa-list-check', 'amber', 'Belge Teslim Durum Raporu', 'Tüm belge talepleri için öğretim üyesi bazında teslim durumu ve inceleme notları.',
                `<button class="btn btn-light" onclick="download('/documents/report.csv')"><i class="fa-solid fa-download"></i> CSV İndir</button>`)}
            ${kart('fa-file-zipper', 'rose', 'Kanıt Belgeleri Arşivi', 'Yüklenen tüm kanıt belgelerini ölçüt klasörlerine ayrılmış ZIP olarak indirin.',
                `<button class="btn btn-light" onclick="download('/documents/archive/zip')"><i class="fa-solid fa-download"></i> Tümü</button>
                 <select class="inp !w-auto !py-1.5 text-xs" onchange="if(this.value){download('/documents/archive/zip?criterion='+this.value);this.value=''}">${olcutOptions('', 'Ölçüt seç…')}</select>`)}
        </div>`;
};

Pages.odrRapor = async () => {
    const yil = new Date().getFullYear();
    // Pencere, tıklamanın hemen ardından açılır (veri beklendikten sonra açılırsa tarayıcı açılır pencere engelleyicisine takılır)
    const w = window.open('', '_blank');
    if (!w) { toast('Açılır pencere engellendi. Tarayıcı izinlerini kontrol edin.', 'error'); return; }
    w.document.write('<p style="font-family:Arial;padding:32px">Rapor hazırlanıyor…</p>');
    let kap, ozet, talepler;
    try {
        [kap, ozet, talepler] = await Promise.all([api('/capacity'), api(`/budget/summary?year=${yil}`), api('/documents/requests')]);
    } catch (e) { w.close(); throw e; }
    w.document.open();
    const th = 'style="border:1px solid #999;padding:4px 6px;background:#eee;text-align:left"', td = 'style="border:1px solid #999;padding:4px 6px"';
    const tablo = (bas, satirlar) => `<table style="border-collapse:collapse;width:100%;font-size:11px;margin-bottom:16px"><thead><tr>${bas.map(b => `<th ${th}>${b}</th>`).join('')}</tr></thead><tbody>${satirlar.map(s => `<tr>${s.map(c => `<td ${td}>${c}</td>`).join('')}</tr>`).join('')}</tbody></table>`;
    w.document.write(`<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8"><title>MÜDEK ÖDR Özet Raporu ${yil}</title>
        <style>body{font-family:Arial,sans-serif;margin:32px;color:#111}h1{font-size:18px}h2{font-size:14px;margin-top:24px;border-bottom:2px solid #333;padding-bottom:4px}p{font-size:12px}@media print{button{display:none}}</style></head><body>
        <button onclick="print()" style="float:right;padding:6px 14px">Yazdır / PDF</button>
        <h1>MÜDEK Özdeğerlendirme Raporu – Altyapı ve Parasal Kaynaklar Özeti</h1>
        <p>Teknoloji Fakültesi · Oluşturulma: ${esc(fmtDT(new Date()))} · Hazırlayan: ${esc(App.user.displayName)}</p>
        <h2>Ölçüt 7 – Altyapı: Laboratuvar Kapasite Analizi</h2>
        ${tablo(['Ders', 'Laboratuvar / Cihaz', 'Öğrenci', 'Öğr./Cihaz', 'Gereken', 'Aktif', 'Eksik', 'Tahmini Maliyet', 'Durum'],
            kap.map(x => [esc(x.dersKodu + ' ' + x.dersAdi), esc(x.laboratuvar + ' / ' + x.cihazAdi), x.ogrenciSayisi, x.grupBuyuklugu, x.gerekenCihaz, x.aktifCihaz, x.eksikCihaz, tl(x.tahminiMaliyet), x.yeterli ? 'Yeterli' : 'Yetersiz']))}
        <p><b>Toplam eksik cihaz:</b> ${kap.reduce((s, x) => s + x.eksikCihaz, 0)} · <b>Toplam tahmini yatırım:</b> ${tl(kap.reduce((s, x) => s + x.tahminiMaliyet, 0))}</p>
        <h2>Ölçüt 8 – Kurum Desteği ve Parasal Kaynaklar (${yil})</h2>
        ${tablo(['Kategori', 'Ödenek', 'Harcanan', 'Kalan', 'Kullanım %', 'Onaylı Talep', 'Bekleyen Talep'],
            ozet.kategoriler.map(k => [esc(k.kategori), tl(k.odenek), tl(k.harcanan), tl(k.kalan), k.kullanimOrani == null ? '-' : '%' + k.kullanimOrani, tl(k.onayliTalep), tl(k.bekleyenTalep)])
                .concat([['<b>TOPLAM</b>', `<b>${tl(ozet.toplamOdenek)}</b>`, `<b>${tl(ozet.toplamHarcanan)}</b>`, `<b>${tl(ozet.toplamOdenek - ozet.toplamHarcanan)}</b>`, '', `<b>${tl(ozet.toplamOnayliTalep)}</b>`, `<b>${tl(ozet.toplamBekleyenTalep)}</b>`]]))}
        <h2>Kanıt Belgeleri Teslim Durumu</h2>
        ${tablo(['Ölçüt', 'Belge Talebi', 'Son Tarih', 'Teslim', 'Geciken'],
            talepler.map(r => [esc(r.criterionName), esc(r.title), esc(fmtDT(r.dueDate)), `${r.yuklenen} / ${r.toplam}`, r.durumlar.GECIKTI || 0]))}
        <p style="margin-top:32px;font-size:9px;color:#999;text-align:right">MÜDEK Otomasyonu v${esc(App.meta.hakkinda.surum)} · Geliştiren: ${esc(App.meta.hakkinda.gelistirici)}</p>
        </body></html>`);
    w.document.close();
};

// ===================================================================
// KULLANICILAR & BÖLÜMLER
// ===================================================================
Pages.kullanicilar = async (root) => {
    const [list, sis, ep] = await Promise.all([api('/users'), api('/admin/system'), api('/admin/email-status')]);
    App.users = list;
    const yedekGun = sis.sonYedek ? Math.floor((Date.now() - new Date(sis.sonYedek)) / 86400000) : null;
    const yedekUyari = yedekGun === null || yedekGun > 7;
    root.innerHTML = `
        <div class="space-y-6">
            <div class="card card-accent p-5">
                <div class="flex flex-wrap justify-between items-center gap-4">
                    <div>
                        <h3 class="font-bold">Sistem ve Yedekleme</h3>
                        <p class="text-xs text-slate-500 mt-1">Sürüm ${esc(sis.surum)} · ${esc(sis.ortam)} · ${sis.kullanici} aktif kullanıcı · ${sis.belgeTalebi} belge talebi · ${sis.dosyaSayisi} dosya (${sis.depolamaMb} MB)</p>
                        <p class="text-xs mt-1 ${yedekUyari ? 'text-rose-600 font-semibold' : 'text-emerald-600'}">
                            <i class="fa-solid ${yedekUyari ? 'fa-triangle-exclamation' : 'fa-circle-check'}"></i>
                            ${sis.sonYedek ? `Son yedek: ${fmtDT(sis.sonYedek)} (${yedekGun} gün önce)` : 'Henüz yedek alınmadı'}${yedekUyari ? ' — haftada en az bir yedek alınması önerilir.' : ''}</p>
                    </div>
                    <button class="btn btn-primary" id="yedekBtn"><i class="fa-solid fa-cloud-arrow-down"></i> Tam Yedek İndir</button>
                </div>
                <div class="flex flex-wrap justify-between items-center gap-4 mt-4 pt-4 border-t">
                    <div>
                        <p class="text-sm font-semibold"><i class="fa-solid fa-envelope text-indigo-600"></i> E-posta bildirimleri:
                            ${ep.hazir ? badge('yesil', 'Açık') : ep.etkin ? badge('sari', 'Ayarlar eksik') : badge('gri', 'Kapalı')}</p>
                        <p class="text-xs text-slate-600 mt-1">${ep.hazir
                            ? `${esc(ep.smtpSunucu)}:${ep.port} üzerinden ${esc(ep.gonderenAdres)} adresinden gönderiliyor${ep.sifreTanimli ? '' : ' (şifre tanımlı değil)'}.`
                            : 'Açmak için SMTP ayarlarını yapılandırın (bkz. CANLIYA_ALMA.md → "E-posta bildirimleri").'}</p>
                    </div>
                    ${ep.hazir ? `<button class="btn btn-light" id="testEpostaBtn"><i class="fa-solid fa-paper-plane"></i> Kendime test e-postası gönder</button>` : ''}
                </div>
            </div>
            <div class="card p-5 overflow-x-auto">
                <div class="flex justify-between items-center mb-4"><h3 class="font-bold">Kullanıcılar (${list.length})</h3><div class="flex flex-wrap gap-2"><button class="btn btn-light" onclick="Pages.iceAktar('kullanici')"><i class="fa-solid fa-file-import"></i> Excel'den Aktar</button><button class="btn btn-primary" onclick="Pages.kullaniciForm()"><i class="fa-solid fa-user-plus"></i> Kullanıcı Ekle</button></div></div>
                <table class="tbl"><thead><tr><th>Ad Soyad</th><th>E-posta</th><th>Rol</th><th>Bölüm</th><th>Son Giriş</th><th>Durum</th><th></th></tr></thead>
                <tbody>${list.map(u => `<tr class="${u.isActive ? '' : 'opacity-50'}">
                    <td class="font-medium">${esc(u.displayName)}</td><td class="text-xs">${esc(u.email)}</td>
                    <td>${badge(u.role === 'Rektor' || u.role === 'Dekan' ? 'mavi' : u.role === 'BolumBaskani' ? 'mor' : 'gri', u.rolAdi)}</td>
                    <td class="text-xs">${esc(u.departmentName || '—')}</td><td class="text-xs">${fmtDT(u.lastLoginAt)}</td>
                    <td>${u.isActive ? badge('yesil', 'Aktif') : badge('kirmizi', 'Pasif')}</td>
                    <td class="text-right whitespace-nowrap"><button class="btn btn-sm btn-light" onclick="Pages.kullaniciForm(${u.id})"><i class="fa-solid fa-pen"></i></button>
                        <button class="btn btn-sm btn-light" onclick="Pages.sifreSifirla(${u.id})" title="Şifre sıfırla"><i class="fa-solid fa-key"></i></button>
                        ${u.id === App.user.id ? '' : `<button class="btn btn-sm btn-light text-rose-600" onclick="Pages.kullaniciSil(${u.id})" title="Kullanıcıyı sil"><i class="fa-solid fa-user-xmark"></i></button>`}</td>
                </tr>`).join('')}</tbody></table>
            </div>
            <div class="card p-5 overflow-x-auto">
                <div class="flex justify-between items-center mb-4"><h3 class="font-bold">Bölümler</h3><button class="btn btn-light" onclick="Pages.bolumForm()"><i class="fa-solid fa-plus"></i> Bölüm Ekle</button></div>
                <table class="tbl"><thead><tr><th>Kod</th><th>Bölüm</th><th>Kontenjan</th><th></th></tr></thead>
                <tbody>${App.meta.bolumler.map(b => `<tr><td class="font-semibold">${esc(b.code)}</td><td>${esc(b.name)}</td><td>${b.studentQuota}</td>
                    <td class="text-right"><button class="btn btn-sm btn-light" onclick="Pages.bolumForm(${b.id})"><i class="fa-solid fa-pen"></i></button></td></tr>`).join('') || `<tr><td colspan="4">${emptyState('fa-sitemap', 'Henüz bölüm yok. Kullanıcı eklemeden önce bölümleri tanımlayın.')}</td></tr>`}</tbody></table>
            </div>
        </div>`;
    const testBtn = $('#testEpostaBtn');
    if (testBtn) testBtn.onclick = async () => {
        testBtn.disabled = true;
        try { const r = await api('/admin/test-email', { method: 'POST' }); toast(r.mesaj); }
        catch (e) { toast(e.message, 'error'); }
        finally { testBtn.disabled = false; }
    };
    $('#yedekBtn').onclick = async () => {
        const b = $('#yedekBtn');
        b.disabled = true; b.innerHTML = '<i class="fa-solid fa-spinner fa-spin"></i> Yedek hazırlanıyor...';
        await download('/admin/backup');
        refresh();
    };
};

Pages.kullaniciForm = (id) => {
    const u = id ? App.users.find(x => x.id === id) : { role: 'OgretimUyesi', isActive: true };
    Modal.open({
        title: id ? 'Kullanıcı Düzenle' : 'Kullanıcı Ekle', size: 'max-w-2xl',
        body: `<div class="grid sm:grid-cols-2 gap-4">
            <div><label class="lbl">Unvan</label><input name="title" class="inp" maxlength="50" value="${esc(u.title || '')}" placeholder="Dr. Öğr. Üyesi"></div>
            <div><label class="lbl">Ad Soyad *</label><input name="fullName" class="inp" maxlength="150" value="${esc(u.fullName || '')}"></div>
            <div class="sm:col-span-2"><label class="lbl">E-posta *</label><input name="email" type="email" class="inp" maxlength="200" value="${esc(u.email || '')}"></div>
            <div><label class="lbl">Rol *</label><select name="role" class="inp">${options(App.meta.roller, u.role, { value: r => r.kod, label: r => r.ad })}</select></div>
            <div><label class="lbl">Bölüm (Rektör/Dekan için gerekmez)</label><select name="departmentId" class="inp">${deptOptions(u.departmentId, '—')}</select></div>
            ${id ? '' : '<div class="sm:col-span-2"><label class="lbl">Geçici şifre * (en az 8 karakter, harf ve rakam)</label><input name="sifre" type="text" class="inp" autocomplete="new-password"><p class="text-[11px] text-slate-500 mt-1">Kullanıcı ilk girişte şifresini değiştirmek zorundadır.</p></div>'}
            <label class="flex items-center gap-2 text-sm"><input name="isActive" type="checkbox" ${u.isActive ? 'checked' : ''}> Hesap aktif</label>
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData(); f.departmentId = f.departmentId ? Number(f.departmentId) : null;
                await api(id ? `/users/${id}` : '/users', { method: id ? 'PUT' : 'POST', body: f });
                Modal.close(); toast('Kullanıcı kaydedildi.'); refresh();
            }
        }],
    });
};

/**
 * Kullanıcı silme: kaydı olmayan hesap kalıcı silinir. Kaydı olan hesap (belge, talep, atama…) MÜDEK kanıt geçmişi
 * korunsun diye silinemez; bu durumda hesabı pasif yapma seçeneği sunulur.
 */
Pages.kullaniciSil = async (id) => {
    const u = App.users.find(x => x.id === id);
    if (!u) return;
    if (!await confirmBox('Kullanıcıyı sil', `${u.displayName} (${u.email}) kalıcı olarak silinsin mi? Bu işlem geri alınamaz.`, { okLabel: 'Kalıcı Olarak Sil' })) return;
    try {
        const r = await api(`/users/${id}`, { method: 'DELETE' });
        toast(r.mesaj); refresh();
    } catch (e) {
        if (e.status !== 409) { toast(e.message, 'error'); return; }
        Modal.open({
            title: 'Kullanıcı silinemiyor',
            body: `<div class="space-y-3">
                <p class="text-sm">${esc(e.message)}</p>
                ${u.isActive ? '<p class="text-xs text-slate-600">Pasif hesap sisteme giriş yapamaz, yeni görev atanamaz ve seçim listelerinde görünmez; yüklediği belgeler ve geçmiş kayıtları korunur. Gerekirse daha sonra yeniden aktif yapılabilir.</p>'
                    : '<p class="text-xs text-slate-600">Bu hesap zaten pasif.</p>'}
            </div>`,
            actions: u.isActive ? [{
                label: '<i class="fa-solid fa-user-slash"></i> Pasif Yap', cls: 'btn-danger', onClick: async () => {
                    await api(`/users/${id}`, { method: 'PUT', body: { fullName: u.fullName, title: u.title, email: u.email, role: u.role, departmentId: u.departmentId, isActive: false } });
                    Modal.close(); toast(`${u.displayName} pasif yapıldı.`); refresh();
                }
            }] : [],
        });
    }
};

Pages.sifreSifirla = (id) => {
    const u = App.users.find(x => x.id === id);
    Modal.open({
        title: 'Şifre Sıfırla',
        body: `<p class="mb-3">${esc(u.displayName)} için yeni geçici şifre belirleyin. Kullanıcı ilk girişte değiştirmek zorunda olacak.</p>
               <label class="lbl">Yeni geçici şifre</label><input id="rsSifre" type="text" class="inp" autocomplete="new-password">`,
        actions: [{ label: 'Sıfırla', onClick: async () => { const r = await api(`/users/${id}/reset-password`, { method: 'POST', body: { yeniSifre: $('#rsSifre').value } }); Modal.close(); toast(r.mesaj); } }],
    });
};

Pages.bolumForm = (id) => {
    const b = id ? App.meta.bolumler.find(x => x.id === id) : { studentQuota: 60 };
    Modal.open({
        title: id ? 'Bölüm Düzenle' : 'Bölüm Ekle',
        body: `<div class="grid gap-4">
            <div><label class="lbl">Bölüm adı *</label><input name="name" class="inp" maxlength="150" value="${esc(b.name || '')}"></div>
            <div class="grid grid-cols-2 gap-3"><div><label class="lbl">Kod *</label><input name="code" class="inp" maxlength="10" value="${esc(b.code || '')}"></div>
            <div><label class="lbl">Öğrenci kontenjanı</label><input name="studentQuota" type="number" min="0" class="inp" value="${b.studentQuota}"></div></div>
        </div>`,
        actions: [{
            label: 'Kaydet', onClick: async () => {
                const f = formData(); f.studentQuota ??= 0;
                await api(id ? `/departments/${id}` : '/departments', { method: id ? 'PUT' : 'POST', body: f });
                App.meta = await api('/auth/meta');
                Modal.close(); toast('Bölüm kaydedildi.'); refresh();
            }
        }],
    });
};

// ===================================================================
// İŞLEM GEÇMİŞİ
// ===================================================================
Pages.gecmis = async (root) => {
    const sayfa = App.gecmisSayfa || 1;
    const d = await api(`/audit?sayfa=${sayfa}`);
    const sayfaSayisi = Math.max(1, Math.ceil(d.toplam / d.sayfaBoyutu));
    root.innerHTML = `
        <div class="card overflow-x-auto">
            <table class="tbl"><thead><tr><th>Zaman</th><th>Kullanıcı</th><th>İşlem</th><th>Kayıt</th><th>Ayrıntı</th><th>IP</th></tr></thead>
            <tbody>${d.kayitlar.map(a => `<tr><td class="whitespace-nowrap text-xs">${fmtDT(a.createdAt)}</td><td class="text-xs">${esc(a.userName)}</td>
                <td class="font-medium text-xs ${a.action.startsWith('Başarısız') ? 'text-rose-600' : ''}">${esc(a.action)}</td><td class="text-xs">${esc(a.entity)}${a.entityId ? ' #' + a.entityId : ''}</td>
                <td class="text-xs text-slate-500 max-w-md">${esc(a.details || '')}</td><td class="text-[11px] text-slate-500">${esc(a.ipAddress || '')}</td></tr>`).join('') || `<tr><td colspan="6">${emptyState('fa-clock-rotate-left', 'Henüz kayıtlı işlem yok.')}</td></tr>`}</tbody></table>
            <div class="flex justify-between items-center p-4 text-xs text-slate-500">
                <span>Toplam ${d.toplam} kayıt · Sayfa ${d.sayfa} / ${sayfaSayisi}</span>
                <span class="flex gap-2"><button class="btn btn-sm btn-light" ${sayfa <= 1 ? 'disabled' : ''} id="gPrev">Önceki</button><button class="btn btn-sm btn-light" ${sayfa >= sayfaSayisi ? 'disabled' : ''} id="gNext">Sonraki</button></span>
            </div>
        </div>`;
    $('#gPrev').onclick = () => { App.gecmisSayfa = sayfa - 1; refresh(); };
    $('#gNext').onclick = () => { App.gecmisSayfa = sayfa + 1; refresh(); };
};

// ===================================================================
// PROFİL / ŞİFRE
// ===================================================================
Pages.hakkinda = () => {
    const h = App.meta.hakkinda;
    Modal.open({
        title: 'Hakkında',
        body: `<div class="text-center space-y-3">
            <div class="w-14 h-14 mx-auto rounded-2xl bg-gradient-to-br from-indigo-600 to-violet-600 text-white flex items-center justify-center text-2xl"><i class="fa-solid fa-graduation-cap"></i></div>
            <div><p class="font-bold text-slate-800">MÜDEK Akreditasyon Karar Destek Otomasyonu</p><p class="text-xs text-slate-500">Sürüm ${esc(h.surum)}</p></div>
            <div class="bg-slate-50 rounded-xl p-4 text-sm space-y-1">
                <p><span class="text-slate-500">Geliştiren:</span> <b>${esc(h.gelistirici)}</b> <span class="text-slate-500">(${esc(h.ogrenciNo)})</span></p>
                <p><span class="text-slate-500">Danışman:</span> ${esc(h.danisman)}</p>
                <p class="text-xs text-slate-500">${esc(h.kurum)}</p>
            </div>
            <p class="text-[11px] text-slate-500">© ${h.yil} ${esc(h.gelistirici)}. Tüm hakları saklıdır.</p>
        </div>`,
    });
};

Pages.sifreModal = (zorunlu) => {
    const u = App.user;
    Modal.open({
        title: zorunlu ? 'Şifrenizi Değiştirin' : 'Profil',
        body: `<div class="space-y-4">
            ${zorunlu ? '<div class="text-xs bg-amber-50 border border-amber-200 text-amber-800 rounded-xl p-3">Hesabınız geçici şifre ile oluşturuldu. Devam etmeden önce yeni bir şifre belirleyin.</div>' : `
            <div class="bg-slate-50 rounded-xl p-4 text-sm"><p class="font-bold">${esc(u.displayName)}</p><p class="text-slate-500">${esc(u.email)}</p><p class="text-slate-500">${esc(u.rolAdi)}${u.departmentName ? ' · ' + esc(u.departmentName) : ''}</p></div>`}
            <div><label class="lbl">Mevcut şifre</label><input id="pwOld" type="password" class="inp" autocomplete="current-password"></div>
            <div><label class="lbl">Yeni şifre (en az ${['Rektor', 'Dekan'].includes(u.role) ? 10 : 8} karakter, harf ve rakam)</label><input id="pwNew" type="password" class="inp" autocomplete="new-password"></div>
            <div><label class="lbl">Yeni şifre (tekrar)</label><input id="pwNew2" type="password" class="inp" autocomplete="new-password"></div>
            ${zorunlu ? '' : '<p class="text-[11px] text-slate-600">Şifreniz değişince diğer cihazlardaki oturumlarınız sonlandırılır.</p>'}
        </div>`,
        kilitli: zorunlu,
        actions: [
            ...(zorunlu ? [{ label: 'Çıkış Yap', cls: 'btn-light', onClick: () => $('#logoutBtn').click() }] : []),
            {
                label: 'Şifreyi Değiştir', onClick: async () => {
                    if ($('#pwNew').value !== $('#pwNew2').value) throw new Error('Yeni şifreler eşleşmiyor.');
                    const r = await api('/auth/change-password', { method: 'POST', body: { mevcutSifre: $('#pwOld').value, yeniSifre: $('#pwNew').value } });
                    App.user.mustChangePassword = false;
                    Modal.close(); toast(r.mesaj);
                    if (zorunlu) await startApp(App.user);   // geçici şifre değişti: uygulamaya devam
                }
            }],
    });
};
