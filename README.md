# 2DMMO

HD-2D tarzında (3D dünya + pixel-art sprite'lar) bir aksiyon RPG / MMO denemesi.

## Gereksinimler
- Unity **6000.6.8f1** (URP)
- Python 3 (yalnız `Tools/pixelart` art pipeline'ı için)

## Açmak
1. Repoyu klonla, Unity Hub'dan klasörü proje olarak ekle.
2. İlk açılışta `Library/` yeniden üretilir, biraz sürer.

## Klasörler
| Klasör | İçerik |
|---|---|
| `Assets/Game/Rules` | Saf oyun kuralları (savaş, eşya, meslekler, crafting, kayıt) |
| `Assets/Game/Scripts` | MonoBehaviour'lar: oyuncu, düşman, boss, UI, istasyonlar |
| `Assets/Game/Editor` | Sahne/asset kurucuları ve import araçları |
| `Assets/Game/Tests` | Unity Test Framework testleri |
| `Tools/pixelart` | Sprite'ları üreten Python pipeline'ı |

## Testler
Unity'de **Window > General > Test Runner** üzerinden çalıştırılır.
