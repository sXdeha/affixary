# Affixary

**Path of Exile 2'de eşyayı kopyala, takıp takmayacağını bir saniyede öğren.**

[Windows için indir](https://github.com/sXdeha/affixary/releases/latest) · [English](README.md)

![Affixary bir çizme için kararı ve değişen statları gösteriyor](docs/images/home.png)

Eşyanın üzerinde **Ctrl+C**'ye bas. Affixary onu üzerindekiyle karşılaştırır, build'ine bakar ve cevabı oyundan çıkmadan ekrana getirir.

## Ne yapar?

- **Net cevap verir.** *Tak* ya da eşyayla ne yapacağını söyler: *Salvage et*, *Disenchant et* veya *Sat*.
- **Ne kazanıp ne kaybedeceğini gösterir.** Cap'in altına düşecek Resistance'ları da belirtir.
- **Karakterini tanır.** Ekipmanını, Level'ını, Resistance'larını ve build hedefini her karakter için ayrı hatırlar.
- **Build rehberini izler.** Maxroll veya Mobalytics rehberini içe aktarabilirsin.
- **En zayıf parçanı bulur.** Build sayfası sırada hangi parçanın olduğunu ve üzerinde ne araman gerektiğini söyler.
- **Satıcı eşyalarını karşılaştırır.** Birkaçını art arda kopyala, hangisinin altına değdiğini gör.

## Başlarken

Windows 10 veya 11 (64 bit) ve ücretsiz [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (**Desktop Runtime**, **x64**) gerekir.

1. [Son sürümden](https://github.com/sXdeha/affixary/releases/latest) **AffixarySetup** dosyasını indirip çalıştır.
2. Uygulama İngilizce açılır. Sağ üstten **Türkçe**'yi seç. Sonradan **Ayarlar → Genel** bölümünden de değiştirebilirsin.
3. Eşyaları kimin değerlendireceğini seç:
   - **API anahtarıyla.** **Ayarlar → Eşya analizi** bölümünde Gemini, ChatGPT veya Claude'u seç ve kendi anahtarını gir. Kopyaladığın her eşya kendiliğinden değerlendirilir. Sağlayıcının kota ve ücretleri geçerlidir.
   - **Anahtarsız.** Affixary soruyu hazırlar, sen kullandığın sohbete yapıştırır ve yanıtı geri kopyalarsın.
4. Oyunda üzerindeki her parçaya gelip **Ctrl+C**'ye bas. Affixary artık ekipmanını biliyor.
5. Bulduğun eşyayı kopyala. Karar oyunun üzerinde görünür.

Oyunun dili İngilizce kalsın, Affixary İngilizce eşya metnini okur.

> **Windows "Bilgisayarınızı korudu" derse:** Kurulum dosyası kod imzalı değil, SmartScreen bu yüzden uyarır. Dosyayı bu sayfadan indirdiysen **Ek bilgi → Yine de çalıştır** seçeneğini kullan. Her sürümde dosyaların SHA-256 değeri yazar.

## Güncelleme

Yeni sürüm çıkınca pencerenin üstünde **Güncelle** düğmesi belirir. Bir kez basman yeter: Affixary güncellemeyi bu sayfadan indirir, doğrular ve yeniden açılır. Karakterlerin ve ayarların yerinde kalır. Otomatik denetimi **Ayarlar → Genel → Sistem** bölümünden kapatabilirsin.

## Gizlilik

- Affixary yalnız Ctrl+C ile panoya gelen metni okur. Oyunun belleğini okumaz, tuşa basmaz, oyunda senin yerine bir şey yapmaz.
- Karakterlerin, ekipmanın ve geçmişin bilgisayarında kalır. API anahtarın Windows hesabına özel şifrelenir.
- Değerlendirme için eşya, ilgili ekipmanın ve build hedefin seçtiğin sağlayıcıya gider. Ücretsiz kullanımda bazı sağlayıcılar gönderilen metni ürünlerini geliştirmek için kullanabilir.
- Güncelleme denetimi GitHub'a yalnız en yeni sürüm numarasını sorar.

## Bilmen gerekenler

- Karar bir dil modelinin tavsiyesidir, Affixary okuyabildiği statlarla denetler. Özellikle sıra dışı Unique'lerde yanılabilir.
- Affixary ticaret fiyatlarını bilmez. Nadir bir şeyi Salvage etmeden önce fiyatına bak.

Hata mı buldun? [Bildir](https://github.com/sXdeha/affixary/issues) ve eşya metnini ekle.

---

Telif hakkı © 2026 sXdeha. Tüm hakları saklıdır. Affixary'nin Grinding Gear Games ile bağlantısı yoktur.
