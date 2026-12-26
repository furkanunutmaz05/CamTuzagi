# Cam Tuzağı

## Hangi soruna çözüm arıyor?

Kuşlar camı göremez. Camdaki gökyüzü ve ağaç yansımasını gerçek sanır, tam hızla çarparlar. Yalnızca ABD'de her yıl tahminen 365–988 milyon kuş binalara çarparak ölüyor ([Loss ve ark., 2014](https://www.bioone.org/doi/10.1650/CONDOR-13-090.1)). Çarpan kuşların çoğu hemen uçup gittiği için sorun çoğu zaman fark edilmiyor.

Oysa çözüm basit ve ucuz olabilir: sık aralıklı desenler, UV çıkartmalar, tenteler ve eğimli camlar yansımayı azaltır ya da camı kuş için görünür kılar.

**Cam Tuzağı**, bu sorunu ve çözümlerini yaşatarak anlatan 3B bir Unity oyunudur. Oyuncu önce bir güvercin olarak camın neden tuzak olduğunu görür, sonra bir mimar olarak sınırlı bütçeyle camları güvenli hâle getirir ve kaç kuşun kurtulduğunu simülasyonda izler.

## Oynanış

1. **Kuş modu:** Güvercini parlayan halkaya uçur. Yoldaki camlar, çevreyi yansıttığı için açık geçit gibi görünür.
2. **Önlemsiz simülasyon:** Yapay kuşlar aynı bölgeden geçer. Çarptıkları camlarda iz kalır.
3. **Mimar modu:** Sınırlı bütçeyle tehlikeli camlara önlem yerleştir.
4. **Önlemli simülasyon:** Aynı kuşlar aynı başlangıç koşullarıyla yeniden uçar. Sonuç ekranı çarpmaların ne kadar azaldığını gösterir (%50, %75 ve %90 azalma için birer yıldız).

| Bölüm                       | Konu                                       |
| --------------------------- | ------------------------------------------ |
| Eğitim: Bahçedeki pencere   | Kontroller ve oyunun amacı (sesli anlatım) |
| 1: Park kenarındaki ofis    | Ağaçları yansıtan büyük camlar             |
| 2: Sabah ve akşam           | Güneşin yönüne göre değişen risk           |
| 3: Gökdelen ve köşe camları | Köşede birleşen camlar                     |

**Önlemler:** sık nokta deseni, şerit perde, UV çıkartma, tente, eğimli cam ve bilerek yetersiz bırakılmış tek şahin çıkartması.

Parktaki karakterlerle yazışarak konuşulabilir. Sordukları sorulara doğru cevap bütçe kazandırır (+3), yanlış cevap azaltır (−1).

## Kontroller

| Kuş modu     |                                                     |
| ------------ | --------------------------------------------------- |
| W / S, A / D | Burun aşağı-yukarı, dönüş (yerde yürüme)            |
| Space        | Kanat çırpma (yerden kalkmak için art arda iki kez) |
| Shift        | Süzülme                                             |
| Q            | Kuş gözü görünümü                                   |
| T            | Yakındaki kişiyle konuşma                           |
| Esc          | Duraklatma                                          |

| Mimar modu            |                                         |
| --------------------- | --------------------------------------- |
| 1–6 veya kartlar      | Önlem seçme                             |
| Sol tık / sağ tık     | Yerleştirme / kaldırma                  |
| F                     | Bütün cephe / tek cam                   |
| R                     | Risk haritası                           |
| W A S D, Space / Ctrl | Kamerayı kaydırma, yükseltme / alçaltma |
| Q / E, tekerlek       | Döndürme, yakınlaştırma                 |

## Grafik teknikleri

| Teknik                        | Kullanımı                                                                                                                               | Kod                                                                                      |
| ----------------------------- | --------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| **Planar yansıma**            | Kamera cam düzlemine göre aynalanır (`p' = p − 2(p·n − d)n`). Eğik kırpma düzlemi camın arkasını atar. Karede en fazla 3 cephe çizilir. | [`PlanarReflectionManager.cs`](Assets/_Project/Scripts/Glass/PlanarReflectionManager.cs) |
| **Fresnel (Schlick)**         | Cam dik bakışta saydam, yatık bakışta ayna gibidir: `F = F₀ + (1 − F₀)(1 − n·v)⁵`                                                       | [`Glass.shader`](Assets/_Project/Shaders/Glass.shader)                                   |
| **Reflection probe**          | Planar yansıma almayan camlar sokaklara yerleştirilen probe'ları kullanır.                                                              | [`StreetProbeBuilder.cs`](Assets/_Project/Scripts/Editor/StreetProbeBuilder.cs)          |
| **Alpha blend ve alpha test** | Cam `Transparent`, önlem desenleri `AlphaTest` kuyruğundadır. Desen dışı pikseller `clip()` ile atılır.                                 | [`MitigationOverlay.shader`](Assets/_Project/Shaders/MitigationOverlay.shader)           |
| **Post-processing**           | Çarpmada sersemleme efekti; kuş gözünde renk değişimi, geniş görüş açısı ve balık gözü bükülmesi.                                       | [`BirdEyeView.cs`](Assets/_Project/Scripts/Environment/BirdEyeView.cs)                   |

### Risk modeli

Her camın riski kurallarla hesaplanır:

```
risk = yansıma × (1 − desen koruması) × (1 − eğim koruması)
```

Yansıma, camın yansıtıcılığına ve güneşin yönüne bağlıdır. Her yapay kuş her cam için bir kez karar verir. Önlemsiz ve önlemli koşu aynı rastgele sayı tohumunu (seed) kullanır, bu yüzden aradaki fark önlemlerden gelir.

> Kurallar gerçek kuş-cam çarpışması bulgularından esinlenir, sayısal değerler ise oyun dengesi için seçildi. Kuş gözü görünümü de bilimsel bir ölçüm değil, görselleştirmedir.

## Kurulum

1. **Unity 6.6 (6000.6.3f1)** kur ve bu klasörü Unity Hub'dan aç.
2. `Assets/_Project/Scenes/CityBlock.unity` sahnesini açıp Play'e bas. Oyun açılış menüsünden başlar.

**İsteğe bağlı, karakterlerle konuşma:** Kendi Gemini API anahtarını proje kökündeki `gemini_api_key.txt` dosyasına (`Assets` klasörünün yanına) yaz veya `GEMINI_API_KEY` ortam değişkenine tanımla. Yazdığın mesajlar Google'ın Gemini servisine gönderilir. Dosya `.gitignore`'dadır, depoya ekleme. Anahtar olmadan da oyunun geri kalanı çalışır.

## Proje yapısı

```
Assets/_Project/
├─ Scenes/             Oyun sahneleri
├─ Scripts/
│  ├─ Bird/            Uçuş, çarpma, kamera, animasyon
│  ├─ Glass/           Cam panelleri, cepheler, planar yansıma
│  ├─ Architect/       Önlemler, bütçe, risk haritası
│  ├─ Simulation/      Yapay kuşlar ve önce/sonra koşuları
│  ├─ Core/            Oyun akışı, bölümler, puanlama
│  ├─ NPC/, LLM/       Karakterler ve Gemini bağlantısı
│  ├─ Audio/, UI/, Environment/
│  └─ Editor/          Şehir, cephe ve sahne kurulum araçları
├─ Shaders/            Cam ve önlem deseni shader'ları (HLSL)
└─ ScriptableObjects/  Bölüm ve önlem verileri
```

**Kullanılanlar:** Unity 6.6, URP 17.6, C#, HLSL, Input System, Cinemachine, AI Navigation

## Kaynaklar

- Loss, S. R. ve ark. (2014). "Bird–building collisions in the United States: Estimates of annual mortality and species vulnerability". _The Condor_, 116, 8–23.
- Şehir ve karakter modelleri: [Kenney](https://www.kenney.nl) (City Kit Commercial, Roads, Suburban; Animated Characters Protagonists), CC0
- Güvercin modeli: mujtaba-io, _Low poly 3D Pigeon model_, [OpenGameArt](https://opengameart.org), CC0
- Schlick, C. (1994). "An Inexpensive BRDF Model for Physically-based Rendering". _Computer Graphics Forum_, 13(3).
- Lengyel, E. (2005). "Oblique View Frustum Depth Projection and Clipping". _Journal of Game Development_, 1(2).

## Geliştirici

Furkan Unutmaz
