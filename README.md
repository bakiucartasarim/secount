# SeCount

GstarCAD 2019 için aydınlatma keşif (sayım) aracı. Çizimdeki armatür bloklarını bölge bölge sayar, acil kitleri en yakın
armatüre bağlar ve biçimli Excel verir. Çizime hiçbir şey yazmaz.

## Derleme

`derle.bat` çalıştırılır; `SeCount.dll` oluşur. GstarCAD 2019 (`C:\Program Files\Gstarsoft\GstarCAD2019`) ve
.NET Framework 4 gerekir, Excel çıktısı için Excel kurulu olmalıdır.

## Kullanım

1. `NETLOAD` → `SeCount.dll`
2. `KESIF` yazın: panel sola yapışır, sürükleyip sağa alınabilir ya da yüzdürülebilir. (`KESIFP`: ayrı pencere)
3. **+ Bölge ekle** ya da **Çokgen** ile bölgeyi çerçeveleyip adını yazın (Enter = otomatik ad).
4. **Excel'e aktar**

- **Çizimde seç:** seçili pozun ürünlerini bağlı kitleriyle seçer.
- **Şüpheliye git:** armatüre bağlanamayan kiti, yakınındaki ürünü ve kitini seçer.
- **HS / HSE:** örnek nesnelerin benzerlerini / gösterilen iki bloğun benzerlerini birlikte seçer (LISP gerekmez).
- **Mükerrer → Sıradakine git / Fazlaları seç:** üst üste binen blokları gösterir / fazlaları seçer (silmez).
- **Sayımdan düş, Farklı katman dahil, Tolerans:** mükerrer sayım seçenekleri (dişli düğmesiyle açılır).
- **Armatür tanıt / Kit tanıt:** tıklanan bloğun adı o türde sayılır. Kit blok yerine yazı (aynı metin) ya da
  çizgi/daire (aynı tip, renk, katman, uzunluk) de olabilir; aynı armatürdeki yazı ve şekil tek kit sayılır. **Blok listesi:** bütün bloklar; Armatür, Kendinden kitli,
  Kit, Ek, Sayma seçilir. Çizimde tanınan blok yoksa liste kendiliğinden açılır. Tanımlar `%APPDATA%\SeCount\tanimlar.txt` dosyasında saklanır.
- **Yeniden oku:** çizim değiştiyse blokları tekrar okur.

## Kurallar

- Tanıtılmamış bloklarda: armatür blokları adı `L<no>` veya `ÖZ<no>` ile başlayanlardır; kit bloğu adında `ACİL AYD` ve `KİT` geçendir.
- Kit–armatür en fazla merkez uzaklığı 150 birimdir (`Motor.cs`, `Mesafe`).
- L2 kitliler "sensörlü kitli" sayılır; varlık sensörü toplamından düşülür.

## LISP yardımcıları

- `HizliBenzer.lsp`: `HS` (benzerleri seç), `HSE` (iki bloğun benzerlerini birlikte seç)
- `KESIF.lsp`: panelin LISP yedeği, komut `KESIFL`
