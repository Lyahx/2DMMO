# 2DMMO — Proje Talimatları

Bu dosya kullanıcının kalıcı talimatlarıdır. Silinmez, sadece kullanıcı isterse değiştirilir.

## Subagent kullanımı (kullanıcı talimatı, 2026-12-01)
- Mantıklı bulduğun her yerde `superpowers:subagent-driven-development` skill'ini kullanarak işi subagent'lara dağıt. Kullanıcı bunu mümkün olduğunca istiyor.
- "Mantıklı" demek: bağımsız görevler, birbirinden ayrı dosyalara dokunan işler, büyük ama tanımı net uygulama adımları, inceleme.
- Subagent kullanıp kullanmamakta **kararsız kalırsan kullanıcıya sor**: "Burada subagent kullanayım mı?"
- Her subagent kullanımında kullanıcıya neden mantıklı olduğunu bir satırla yaz. Subagent kullanılabilecekken kullanmadığında da nedenini yaz (kullanıcı talimatı, 2026-12-01).
- Bu talimat Claude Code'un "kullanıcı istemedikçe subagent açma" varsayılanının yerine geçer: bu projede kullanıcı istemiş sayılır.

## Dokümantasyon
- Bütün dokümanlar (GDD, spec, plan, ilerleme, karar günlüğü, araştırma) Obsidian vault'unda: `/Users/heath/Documents/2DMMO`. Unity projesinin içinde doküman tutulmaz.
- Yapı: `GDD/00 2DMMO GDD.md` (ana not), konu notları, `GDD/v1/…Spec.md`, `Planlar/v1/` (planlar ve `v1 İlerleme.md`), `Karar Günlüğü.md` (numaralı kararlar, yeni karar en alta).
- İş ilerledikçe ilerleme notunu ve karar günlüğünü güncelle.

## Proje
- Bu proje v1 HD-2D oyunun asıl projesi (URP 3D, Unity 6000.6.8f1), 2026-12-01'de açıldı (Karar #29).
- Eski 2D prototip `/Users/heath/UnityProjects/2DExp` ayrı bir proje olarak olduğu gibi duruyor. Buraya kod taşınmaz, sadece referans.
- Yerel git (Karar #41, 2026-12-03): uzak depo yok, push yok. Her görev bitince bir commit atılır. İlerleme ayrıca ledger'larda tutulur: `.superpowers/sdd/<plan>/progress.md`.
- Editör Unity CLI ile sürülür. İki editör açık olabilir: her komutta `--project-path /Users/heath/UnityProjects/2DMMO` ver.
