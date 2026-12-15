# 2DMMO — Proje Talimatları

Bu dosya kullanıcının kalıcı talimatlarıdır. Silinmez, sadece kullanıcı isterse değiştirilir.

## İşleyiş kalıbı: süreç işin boyutuna göre (kullanıcı kuralı, 2026-12-10, Karar #210)
v1.7.1'de bir orta-büyük özellik ~2M token harcadı; çoğu tekrar okuma, gereksiz inceleme ve doküman tekrarıydı. Bundan sonra her işin başında boyutunu söyle ("Bu iş: Orta") ve o satırın sürecini uygula.

| Boyut | Ne demek | Süreç |
|---|---|---|
| **Küçük** | bug, ayar, sayı değişimi, tek dosya | Direkt yap. Röportaj, spec, plan, inceleme yok. Test + commit. |
| **Orta** | v1.6.1, v1.7 boyu: mevcut kalıba yeni içerik | Kısa röportaj (1–2 tur) → kısa spec. Plan sadece arayüzler, sayılar ve görev sırası (kodun ne yapacağını yazmaz, implementer bulur). Ben inline uygularım (`superpowers:executing-plans`), sonda tek bir inceleme. |
| **Büyük** | yeni sistem, birden çok alt sisteme dokunan iş | Röportaj + spec + plan + `superpowers:subagent-driven-development`. Görev incelemesi sadece **mevcut koda dokunan riskli görevlere**; yalnız yeni dosya ekleyen ve testlerle korunan görevler incelemesiz geçer. Sonda tek son inceleme. |

- **Boyutu ben söylerim:** işin başında "Bu iş: Orta" yazıp başlarım; kullanıcı katılmazsa düzeltir. Kararsızsam sorarım. Kullanıcı bir işi "direkt yap" derse Küçük sayılır.
- **Son inceleme:** Orta işte tek bir kısa Sonnet incelemesi (diff + spec, ~15 araç çağrısı). Büyük işte Opus.
- **Plugin'ler:** bu projede pstack kapalı (`.claude/settings.local.json`); süreç superpowers'tan, "az kod" disiplini ponytail'den.
- **Modeller:** implementer ve reviewer varsayılanı Sonnet. Opus sadece çizim/tasarım ağırlıklı işte ya da son incelemede.
- **Subagent ne zaman:** paralel koşabilen bağımsız işler, benim bağlamımı şişirecek büyük okumalar, Büyük işlerin görevleri. Her kullanımda nedenini bir satırla yaz; kullanmadığın yerde de (2026-12-01 talimatı sürüyor). Bu proje "kullanıcı istemedikçe subagent açma" varsayılanının yerine geçer.
- **Play kontrolü:** agent CLI ile oynamaz; testler + kullanıcının oynaması yeter. Agent sadece sahnenin kurulduğunu ve hata olmadığını kontrol eder (ekran görüntüsü en fazla 1–2).
- **Doküman:** her özellikte yalnız **spec** (kararlar ve sonuç) ve **Durum** (tek satır) güncellenir. Karar Günlüğü'ne sadece birden çok sürümü etkileyen kararlar girer. Yol Haritası ve Meslekler sadece sürüm sırası değişince. Ledger kalır (bağlam sıkıştırmasına dayanır).
- **Plan için kod okuma:** planı yazarken sadece arayüzlere bak, gövdeleri okuma; ayrıntıyı implementer okur.

## Dokümantasyon
- Bütün dokümanlar (GDD, spec, plan, ilerleme, karar günlüğü, araştırma) Obsidian vault'unda: `/Users/heath/Documents/2DMMO`. Unity projesinin içinde doküman tutulmaz.
- Yapı: `GDD/00 2DMMO GDD.md` (ana not), konu notları, `GDD/v1/…Spec.md`, `Planlar/v1/` (planlar ve `v1 İlerleme.md`), `Karar Günlüğü.md` (numaralı kararlar, yeni karar en alta).
- İş ilerledikçe hangi notların güncelleneceği "İşleyiş kalıbı"ndaki Doküman maddesinde (Karar #210).

## Proje
- Bu proje v1 HD-2D oyunun asıl projesi (URP 3D, Unity 6000.6.8f1), 2026-12-01'de açıldı (Karar #29).
- Eski 2D prototip `/Users/heath/UnityProjects/2DExp` ayrı bir proje olarak olduğu gibi duruyor. Buraya kod taşınmaz, sadece referans.
- Git (Karar #41, 2026-12-03; GitHub 2026-12-15'ten beri): uzak depo `origin` = https://github.com/Lyahx/2DMMO.git, çalışma dalı `dev`. Push sadece kullanıcı isteyince. `.superpowers/`, `Screenshots/`, `Tools/` repoya girmez, yerelde kalır. Her görev bitince bir commit atılır. İlerleme ayrıca ledger'larda tutulur: `.superpowers/sdd/<plan>/progress.md`.
- Editör Unity CLI ile sürülür. İki editör açık olabilir: her komutta `--project-path /Users/heath/UnityProjects/2DMMO` ver.
