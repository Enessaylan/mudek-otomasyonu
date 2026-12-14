'use strict';
/* =====================================================================
   MÜDEK Otomasyonu - Belge Takvimi
   Kanıt belgelerinin yükleme pencerelerini zaman çizelgesi ve aylık takvim
   üzerinde gösterir. Renkler zaman ilerledikçe otomatik değişir:
     Gri   : yükleme henüz açılmadı      Mavi    : yükleme açık
     Sarı  : son N gün (yaklaşıyor)      Kırmızı : süre doldu
     Yeşil : teslim edildi / tamamlandı  Turkuaz : onaylandı
   ===================================================================== */

const FAZLAR = [
    { kod: 'PLANLANDI', renk: 'gri', ad: 'Henüz açılmadı', acik: 'Açılış tarihinden önce yükleme kilitlidir.' },
    { kod: 'ACIK', renk: 'mavi', ad: 'Yükleme açık', acik: 'Pencere açık, yeterli süre var.' },
    { kod: 'YAKLASIYOR', renk: 'sari', ad: 'Son tarih yaklaşıyor', acik: () => `Son ${App.meta.yaklasmaGunu} gün; öğretim üyesi uyarılır.` },
    { kod: 'GECIKTI', renk: 'kirmizi', ad: 'Süre doldu', acik: 'Yükleme kilitlendi; yalnızca yönetim süre uzatabilir.' },
    { kod: 'YUKLENDI', renk: 'yesil', ad: 'Teslim edildi', acik: 'Zamanında yüklendi / tüm atananlar teslim etti.' },
    { kod: 'ONAYLANDI', renk: 'turkuaz', ad: 'Onaylandı', acik: 'Kanıt kesinleşti, değiştirilemez.' },
    { kod: 'GEC_YUKLENDI', renk: 'turuncu', ad: 'Geç yüklendi', acik: 'Süre uzatımıyla teslim edildi.' },
    { kod: 'REVIZYON', renk: 'mor', ad: 'Revizyon', acik: 'Yönetim düzeltme istedi.' },
];

const MUDEK_KURALLARI = [
    'Her kanıt talebi bir MÜDEK ölçütüne bağlanır; 9 ölçütün her biri için kanıt toplanması hedeflenir.',
    'Yükleme penceresi açılış tarihinde açılır; öncesinde yükleme kilitlidir (gri).',
    () => `Pencere en az ${App.meta.enKisaPencereGun} gün olmalıdır; açık pencere mavi görünür.`,
    () => `Son ${App.meta.yaklasmaGunu} günde renk sarıya döner ve uyarı verilir.`,
    'Son tarih geçince yükleme kilitlenir (kırmızı). Kişiye özel süre uzatımı yalnızca yönetim tarafından verilir ve teslim "geç yüklendi" (turuncu) olarak kayda geçer.',
    'Yüklenen belge yeşil olur; yönetim onayından sonra turkuaz ve değiştirilemez, revizyon istenirse mor olur.',
    'Son tarih planlanmış MÜDEK ziyaretinden sonraya düşerse sistem uyarır (kanıtlar ziyaretten önce hazır olmalıdır).',
    'Her yükleme yeni sürüm olarak saklanır; tüm işlemler işlem geçmişine kaydedilir.',
];

const val = v => typeof v === 'function' ? v() : v;
const gunEkle = (d, n) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
const ayniGun = (a, b) => a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();

Pages.belgeTakvimi = async (root) => {
    const bugun = new Date(); bugun.setHours(0, 0, 0, 0);
    const kaydir = App.btKaydir || 0;                         // 4 haftalık adımlar
    const bas = gunEkle(bugun, -((bugun.getDay() + 6) % 7) - 14 + kaydir * 28); // 2 hafta önceki pazartesi
    const GUN = 70;                                           // 10 haftalık zaman çizelgesi
    const bit = gunEkle(bas, GUN);
    const ay = App.btAy || new Date(bugun.getFullYear(), bugun.getMonth(), 1);
    const ayBas = new Date(ay.getFullYear(), ay.getMonth(), 1), ayBit = new Date(ay.getFullYear(), ay.getMonth() + 1, 0, 23, 59, 59);
    const from = new Date(Math.min(bas, ayBas)), to = new Date(Math.max(bit, ayBit));

    const yonetici = isYonetici();
    const [cal, kapsam, my] = await Promise.all([
        api(`/documents/calendar?from=${from.toISOString()}&to=${to.toISOString()}`),
        yonetici ? api('/documents/coverage') : null,
        yonetici ? null : api('/documents/my'),
    ]);
    if (my) App.myDocs = my;
    const talepler = cal.talepler;
    App.btTalepler = talepler;

    // ---------------- Özet sayaçları ----------------
    const say = k => talepler.filter(t => t.durum.kod === k).length;
    const ozet = [
        ['PLANLANDI', 'gri', 'fa-lock', 'Henüz açılmadı'],
        ['ACIK', 'mavi', 'fa-lock-open', 'Yükleme açık'],
        ['YAKLASIYOR', 'sari', 'fa-hourglass-half', 'Yaklaşıyor'],
        ['GECIKTI', 'kirmizi', 'fa-circle-exclamation', 'Süresi doldu'],
    ].map(([k, r, i, ad]) => `
        <div class="card p-4 flex items-center gap-3 border-l-4" style="border-left-color:${DURUM_HEX[r]}">
            <div class="w-10 h-10 rounded-xl flex items-center justify-center text-white" style="background:${DURUM_HEX[r]}"><i class="fa-solid ${i}"></i></div>
            <div><p class="text-2xl font-bold leading-none">${say(k)}</p><p class="text-xs text-slate-500 mt-1">${ad}</p></div>
        </div>`).join('');

    // ---------------- Zaman çizelgesi (Gantt) ----------------
    const pct = t => (new Date(t) - bas) * 100 / (bit - bas);
    const haftalar = Array.from({ length: GUN / 7 }, (_, i) => gunEkle(bas, i * 7));
    const izgara = haftalar.map(h => `<div class="absolute top-0 bottom-0 border-l border-slate-200/70" style="left:${pct(h)}%"></div>`).join('');
    const bugunCizgisi = bugun >= bas && bugun < bit ? `<div class="gantt-today" style="left:${pct(new Date())}%"></div>` : '';
    const kilometre = cal.kilometreTaslari.filter(m => new Date(m.startDate) >= bas && new Date(m.startDate) < bit);

    const cubuk = (t) => {
        const sol = pct(t.startDate), sag = pct(t.dueDate);
        if (sag < 0 || sol > 100) return '';
        const toplam = new Date(t.dueDate) - new Date(t.startDate);
        const mavi = Math.max(0, Math.min(100, (new Date(t.yaklasmaBaslangici) - new Date(t.startDate)) * 100 / toplam));
        const gecen = Math.max(0, Math.min(100, (Date.now() - new Date(t.startDate)) * 100 / toplam));
        const k = t.durum.kod;
        let ic;
        if (['GECIKTI', 'TAMAMLANDI', 'YUKLENDI', 'ONAYLANDI', 'GEC_YUKLENDI', 'REVIZYON'].includes(k))
            ic = `<span style="width:100%;background:${DURUM_HEX[t.durum.renk]}"></span>`;
        else
            ic = `<span style="width:${mavi}%;background:${DURUM_HEX.mavi}"></span><span style="width:${100 - mavi}%;background:${DURUM_HEX.sari}"></span>`;
        const planli = k === 'PLANLANDI';
        const etiket = planli ? `<i class="fa-solid fa-lock mr-1"></i> ${fmtDate(t.startDate)} açılır`
            : t.kisisel ? esc(t.durum.etiket) : `${t.yuklenen}/${t.toplam} teslim${t.geciken ? ` · ${t.geciken} gecikti` : ''}`;
        const tik = t.kisisel ? (t.durum.yuklemeAcik ? `Pages.yukleModal(${t.atamaId})` : `go('belgelerim')`) : `Pages.talepDetay(${t.id})`;
        return `<div class="gantt-bar ${planli ? 'planli' : ''}" style="left:${sol}%;width:${Math.max(sag - sol, 0.8)}%" onclick="${tik}"
                    title="${esc(t.title)} — ${esc(fmtDT(t.startDate))} → ${esc(fmtDT(t.dueDate))}">
                ${ic}${planli ? '<span class="absolute inset-0 planned-stripes opacity-60"></span>' : `<span class="elapsed" style="width:${gecen}%"></span>`}
                <span class="lbl-in">${etiket}</span></div>`;
    };

    const gorunen = talepler.filter(t => pct(t.dueDate) >= 0 && pct(t.startDate) <= 100);
    const satirlar = gorunen.map(t => `
        <div class="py-2 pr-3 border-b border-dashed border-slate-200 min-w-0 flex flex-col justify-center" style="height:46px">
            <p class="text-xs font-semibold truncate" title="${esc(t.title)}">${esc(t.title)}</p>
            <p class="text-[10px] text-slate-500 truncate">${esc(t.criterionName)} · ${badge(t.durum.renk, t.durum.etiket).replace('class="badge', 'class="badge !py-0 !text-[9px]')}</p>
        </div>
        <div class="gantt-track">${cubuk(t)}</div>`).join('');

    const gantt = `
        <div class="overflow-x-auto"><div class="min-w-[760px]">
            <div class="grid" style="grid-template-columns:220px 1fr">
                <div class="text-[11px] font-bold text-slate-500 uppercase pb-6">Belge talebi</div>
                <div class="relative h-10">
                    ${haftalar.map(h => `<div class="absolute text-[10px] text-slate-500 -translate-x-1/2" style="left:${pct(h)}%"><b>${h.getDate()}</b> ${h.toLocaleDateString('tr-TR', { month: 'short' })}</div>`).join('')}
                    ${kilometre.map(m => `<div class="absolute top-5 text-[10px] font-semibold text-violet-700 whitespace-nowrap" style="left:${pct(m.startDate)}%"><i class="fa-solid fa-flag"></i> ${esc(m.title)}</div>`).join('')}
                </div>
            </div>
            <div class="grid relative" style="grid-template-columns:220px 1fr">
                ${satirlar || `<div class="col-span-2">${emptyState('fa-calendar', 'Bu aralıkta yükleme penceresi yok.')}</div>`}
                <div class="absolute top-0 bottom-0 right-0 pointer-events-none" style="left:220px">${izgara}${bugunCizgisi}
                    ${kilometre.map(m => `<div class="gantt-milestone" style="left:${pct(m.startDate)}%"></div>`).join('')}</div>
            </div>
        </div></div>`;

    // ---------------- Aylık takvim ----------------
    const ilk = (ayBas.getDay() + 6) % 7;
    const gunEnAcil = (gun) => {
        // Gün, açık bir pencerenin içindeyse en acil fazın açık tonu ile boyanır
        const g = new Date(gun), gSon = new Date(gun); gSon.setHours(23, 59, 59);
        if (gSon < bugun) return null; // geçmiş günler boyanmaz; renk bugünden sonrasını öngörür
        let enAcil = null;
        for (const t of talepler) {
            if (['TAMAMLANDI', 'YUKLENDI', 'ONAYLANDI', 'GEC_YUKLENDI'].includes(t.durum.kod)) continue;
            const s = new Date(t.startDate), d = new Date(t.dueDate), y = new Date(t.yaklasmaBaslangici);
            if (gSon < s || g > d) continue;
            const faz = gSon >= y ? 'sari' : 'mavi';
            if (!enAcil || faz === 'sari') enAcil = faz;
        }
        return enAcil;
    };
    let hucre = '';
    for (let i = 0; i < ilk; i++) hucre += '<div class="bg-slate-50/50 min-h-[104px]"></div>';
    for (let g = 1; g <= ayBit.getDate(); g++) {
        const gun = new Date(ay.getFullYear(), ay.getMonth(), g);
        const ton = gunEnAcil(gun);
        const bg = ton === 'sari' ? 'background:rgba(245,158,11,.16)' : ton === 'mavi' ? 'background:rgba(59,130,246,.10)' : 'background:#fff';
        const acilan = talepler.filter(t => ayniGun(new Date(t.startDate), gun));
        const biten = talepler.filter(t => ayniGun(new Date(t.dueDate), gun));
        const ziyaret = cal.kilometreTaslari.filter(m => ayniGun(new Date(m.startDate), gun));
        const tik = t => t.kisisel ? (t.durum.yuklemeAcik ? `Pages.yukleModal(${t.atamaId})` : `go('belgelerim')`) : `Pages.talepDetay(${t.id})`;
        hucre += `<div class="min-h-[104px] p-1.5 ${ayniGun(gun, bugun) ? 'ring-2 ring-rose-500 ring-inset' : ''}" style="${bg}">
            <div class="text-xs font-semibold ${ayniGun(gun, bugun) ? 'text-rose-600' : 'text-slate-500'}">${g}</div>
            ${ziyaret.map(m => `<span class="cal-chip" style="background:#7c3aed" title="${esc(m.title)}"><i class="fa-solid fa-flag"></i> ${esc(m.title)}</span>`).join('')}
            ${acilan.map(t => `<span class="cal-chip" style="background:${DURUM_HEX[new Date(t.startDate) > new Date() ? 'gri' : 'mavi']}" onclick="${tik(t)}" title="Yükleme açılışı: ${esc(t.title)}"><i class="fa-solid fa-lock-open"></i> ${esc(t.title)}</span>`).join('')}
            ${biten.map(t => `<span class="cal-chip" style="background:${DURUM_HEX[t.durum.renk]}" onclick="${tik(t)}" title="Son tarih: ${esc(t.title)} (${esc(t.durum.etiket)})"><i class="fa-solid fa-hourglass-end"></i> ${esc(t.title)}</span>`).join('')}
        </div>`;
    }

    // ---------------- MÜDEK ölçüt kanıt kapsamı (yöneticiler) ----------------
    const SEVIYE = { yok: ['gri', 'Kanıt talebi yok'], devam: ['mavi', 'Toplanıyor'], risk: ['kirmizi', 'Geciken var'], tam: ['yesil', 'Tamamlandı'] };
    const kapsamHtml = kapsam ? `
        <div class="card p-5">
            <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
                <div><h3 class="font-bold">MÜDEK Ölçüt Bazında Kanıt Kapsamı</h3><p class="text-xs text-slate-500">ÖDR için her ölçütte kanıt toplanmış olmalıdır.</p></div>
                ${kapsam.some(k => k.seviye === 'yok') ? `<span class="badge bd-kirmizi"><span class="dot"></span>${kapsam.filter(k => k.seviye === 'yok').length} ölçütte kanıt talebi yok</span>` : ''}
            </div>
            <div class="grid sm:grid-cols-2 xl:grid-cols-3 gap-3">${kapsam.map(k => `
                <div class="rounded-xl border p-3 bg-white/80" style="border-left:4px solid ${DURUM_HEX[SEVIYE[k.seviye][0]]}">
                    <div class="flex justify-between gap-2"><p class="text-sm font-semibold">${esc(k.ad)}</p>${badge(...SEVIYE[k.seviye])}</div>
                    <div class="prog mt-2"><span style="width:${k.oran}%;background:${DURUM_HEX[SEVIYE[k.seviye][0]]}"></span></div>
                    <p class="text-[11px] text-slate-500 mt-1">${k.talepSayisi} talep · ${k.teslim}/${k.atama} teslim · ${k.onayli} onaylı${k.geciken ? ` · <b class="text-rose-600">${k.geciken} gecikti</b>` : ''}${k.sonrakiSonTarih ? ` · Sıradaki: ${fmtDate(k.sonrakiSonTarih)}` : ''}</p>
                    ${k.seviye === 'yok' ? `<button class="btn btn-sm btn-light mt-2" onclick="Pages.talepForm(null, ${k.no})"><i class="fa-solid fa-plus"></i> Bu ölçüt için talep aç</button>` : ''}
                </div>`).join('')}</div>
        </div>` : '';

    const ayAdi = ay.toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' });
    root.innerHTML = `
        <div class="space-y-6">
            <div class="grid grid-cols-2 lg:grid-cols-4 gap-4">${ozet}</div>

            <div class="card p-5">
                <div class="flex flex-wrap justify-between items-center gap-3 mb-4">
                    <div><h3 class="font-bold">Yükleme Pencereleri Zaman Çizelgesi</h3>
                        <p class="text-xs text-slate-500">Çubuk açılıştan son tarihe uzanır: mavi kısım açık dönem, sarı kısım son ${cal.yaklasmaGunu} gün. Taralı alan geçen süreyi, kırmızı çizgi bugünü gösterir.</p></div>
                    <div class="flex gap-2 items-center">
                        <button class="btn btn-sm btn-light" id="gPrev"><i class="fa-solid fa-chevron-left"></i> 4 hafta</button>
                        <button class="btn btn-sm btn-light" id="gToday">Bugün</button>
                        <button class="btn btn-sm btn-light" id="gNext">4 hafta <i class="fa-solid fa-chevron-right"></i></button>
                        ${yonetici ? `<button class="btn btn-sm btn-primary" onclick="Pages.talepForm()"><i class="fa-solid fa-plus"></i> Belge talebi</button>` : ''}
                    </div>
                </div>
                ${gantt}
            </div>

            <div class="grid xl:grid-cols-3 gap-6">
                <div class="card p-5 xl:col-span-2">
                    <div class="flex flex-wrap items-center justify-between gap-2 mb-4">
                        <div class="flex items-center gap-2">
                            <button class="btn btn-light btn-sm" id="mPrev"><i class="fa-solid fa-chevron-left"></i></button>
                            <h3 class="font-bold text-lg capitalize w-44 text-center">${esc(ayAdi)}</h3>
                            <button class="btn btn-light btn-sm" id="mNext"><i class="fa-solid fa-chevron-right"></i></button>
                        </div>
                        <div class="flex gap-3 text-[11px] text-slate-500">
                            <span><span class="inline-block w-3 h-3 rounded align-middle" style="background:rgba(59,130,246,.25)"></span> Açık dönem</span>
                            <span><span class="inline-block w-3 h-3 rounded align-middle" style="background:rgba(245,158,11,.35)"></span> Son ${cal.yaklasmaGunu} gün</span>
                        </div>
                    </div>
                    <div class="grid grid-cols-7 gap-px bg-slate-200 border rounded-xl overflow-hidden">
                        ${['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'].map(g => `<div class="bg-slate-50 text-center text-xs font-bold text-slate-500 py-2">${g}</div>`).join('')}
                        ${hucre}
                    </div>
                    <p class="text-[11px] text-slate-500 mt-2"><i class="fa-solid fa-lock-open"></i> yükleme açılışı · <i class="fa-solid fa-hourglass-end"></i> son tarih (rengi güncel durumu gösterir) · <i class="fa-solid fa-flag"></i> MÜDEK ziyareti / ÖDR son tarihi</p>
                </div>

                <div class="space-y-6">
                    <div class="card p-5">
                        <h3 class="font-bold mb-3">Renk Kodları</h3>
                        <div class="grid gap-2">${FAZLAR.map(f => `<div class="phase-chip"><span class="sw" style="background:${DURUM_HEX[f.renk]}"></span><div><p class="text-sm font-semibold">${f.ad}</p><p class="text-[11px] text-slate-500">${esc(val(f.acik))}</p></div></div>`).join('')}</div>
                    </div>
                </div>
            </div>

            <div class="card p-5 card-accent">
                <h3 class="font-bold mb-3"><i class="fa-solid fa-scale-balanced text-indigo-600"></i> MÜDEK Kanıt Yükleme Kuralları</h3>
                <ol class="list-decimal ml-5 space-y-1.5 text-sm text-slate-700">${MUDEK_KURALLARI.map(k => `<li>${esc(val(k))}</li>`).join('')}</ol>
            </div>

            ${kapsamHtml}
        </div>`;

    $('#gPrev').onclick = () => { App.btKaydir = kaydir - 1; refresh(); };
    $('#gNext').onclick = () => { App.btKaydir = kaydir + 1; refresh(); };
    $('#gToday').onclick = () => { App.btKaydir = 0; App.btAy = null; refresh(); };
    $('#mPrev').onclick = () => { App.btAy = new Date(ay.getFullYear(), ay.getMonth() - 1, 1); refresh(); };
    $('#mNext').onclick = () => { App.btAy = new Date(ay.getFullYear(), ay.getMonth() + 1, 1); refresh(); };

    // Renkler zamana bağlı: sayfa açıkken her dakika yeniden hesaplanır (pencere açıkken yenilenmez)
    App.timer = setInterval(async () => {
        if (App.page !== 'belgeTakvimi' || !$('#modal').classList.contains('hidden')) return;
        const page = $('#page'), kaydirma = page.scrollTop;
        clearInterval(App.timer); App.timer = null;
        try { await Pages.belgeTakvimi(page); page.scrollTop = kaydirma; } catch { /* bir sonraki ziyarette tekrar denenir */ }
    }, 60000);
};
