# Affixary

**Path of Exile 2'de eşyayı kopyala, takıp takmayacağını bir saniyede öğren.**

[Windows için indir](https://github.com/sXdeha/affixary/releases/latest) · [English](README.md)

![Affixary bir çizme için kararı yeşil cam kürenin içinde, değişen statları iki yanında gösteriyor](docs/images/home.png)

Eşyanın üzerinde **Ctrl+C**'ye bas. Affixary onu üzerindekiyle karşılaştırır, build'ine bakar ve cevabı oyundan çıkmadan ekrana getirir.

## Ne yapar?

- **Net cevap verir.** *Tak* ya da eşyayla ne yapacağını söyler: *Salvage et*, *Disenchant et* veya *Sat*.
- **Ne kazanıp ne kaybedeceğini gösterir.** Cap'in altına düşecek Resistance'ları da belirtir.
- **Hayatta kalmana etkisini söyler.** Değişimden önce ve sonra dayanabildiğin en büyük vuruşu gösterir. Life, Energy Shield ve Resistance değerlerinden tahmin edilir.
- **Eşyaları birlikte düşünür.** Bir eşyanın düşürdüğü Resistance veya attribute açığını yeni bulduğun başka bir eşya kapatıyorsa kart "Birlikte tak" der ve onu yazar.
- **Mod tier'larını okur.** Ayrıntıları açınca hangi modun T1 olduğunu görürsün.
- **Geliştirmeye değer eşyayı ayırır.** Build'ine uyan iyi modları ve boş yeri olan eşyayı Geliştirilebilir diye işaretler, sıradaki adımı da yazar.
- **Sınıfını ve Spirit'ini bilir.** Kaç buff'a daha yer açıldığını veya hangisinin kapanacağını söyler.
- **Karakterini tanır.** Ekipmanını, Level'ını, Resistance'larını ve build hedefini her karakter için ayrı hatırlar.
- **Build rehberini izler.** Maxroll veya Mobalytics rehberini içe aktarabilir ya da Path of Building 2 kodunu yapıştırabilirsin.
- **En zayıf parçanı bulur.** Build sayfası sırada hangi parçanın olduğunu ve üzerinde ne araman gerektiğini söyler, satıcının arama kutusuna yapıştıracağın metni de kopyalar.
- **Satıcı eşyalarını karşılaştırır.** Birkaçını art arda kopyala, hangisinin altına değdiğini gör.

![Bir yüzük için Equip together kartı, düşen Fire Resistance'ı kapatan çizme ve aynı kartın açık hâlinde dayanabildiğin en büyük vuruş](docs/images/pair.png)

Bu örnekte yüzük 30% Fire Resistance düşürüyor, biraz önce kopyalanan çizme onu geri getiriyor. Sağdaki açık kart, iki değişimden sonra ne kadar vuruşa dayanacağını gösteriyor. Görseller İngilizce, uygulama Türkçe de çalışır.

## Üç görünüm

Yukarıdaki görseller **Obsidyen** görünümüdür, yeni kurulumlar onunla açılır. Demir, para ve cam seslerini uygulama kendisi üretir. **Ayarlar → Genel → Tema** bölümünde iki görünüm daha var: OLED ekranlar için sade **Siyah** ve 2000'lerin sonundaki parlak cam havasını özleyenler için **Aero**. Sayfalar ve düğmeler aynı yerde kalır, oyundaki kart da görünümle değişir.

![Aynı karar Siyah görünümde ve mavi gökyüzü, çimen ve baloncuklarla Aero görünümünde](docs/images/looks.png)

## Başlarken

Windows 10 veya 11 (64 bit) ve ücretsiz [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (**Desktop Runtime**, **x64**) gerekir.

1. [Son sürümden](https://github.com/sXdeha/affixary/releases/latest) **AffixarySetup** dosyasını indirip çalıştır.
2. Uygulama İngilizce açılır. Sağ üstten **Türkçe**'yi seç. Sonradan **Ayarlar → Genel** bölümünden de değiştirebilirsin.
3. İlk ekranda **Ücretsiz anahtarı kur**'a bas. Önerdiğimiz seçenek Gemini Decision 2'dir: hızlı cevap verir ve Google ona ücretsiz kota tanır. Ayrıntısı [Gemini ile ücretsiz karar](#gemini-ile-ücretsiz-karar) bölümünde.
4. Oyunda üzerindeki her parçaya gelip **Ctrl+C**'ye bas. Affixary artık ekipmanını biliyor.
5. **Build** sayfasında Resistance, Life ve Energy Shield değerlerini bir kez gir. Bunlar olmadan Affixary cap için uyaramaz, en büyük vuruşu hesaplayamaz ve birlikte takılacak eşyaları bulamaz.
6. Bulduğun eşyayı kopyala. Karar oyunun üzerinde görünür.

### Gemini ile ücretsiz karar

1. Açılan pencerede **API anahtarı oluştur**'a bas. Tarayıcıda Google AI Studio açılır. Google hesabınla giriş yapıp bir anahtar oluştur.
2. Anahtarı Affixary'ye yapıştır ve **Modelleri getir**'e bas. **gemini-decision-2** seçili gelir.
3. **Bu modeli kullan**'a bas. Artık kopyaladığın her eşya kendiliğinden değerlendirilir.

Ücretsiz derken:

- Kotayı Google belirler ve değiştirebilir. Dolduğunda Affixary haber verir, sonra devam edebilirsin. Bir eşya genelde iki soru harcar, umut veren bir ikili en fazla dört soru daha. [Güncel kotalar](https://aistudio.google.com/docs/rate-limits).
- O Google projesinde faturalandırmayı açma. Açarsan Google kullanım için ücret alabilir.
- Ücretsiz kotada Google, gönderdiğin eşya ve build metnini ürünlerini geliştirmek için kullanabilir ve bu metinleri insanlar okuyabilir.
- [Google'ın koşulları](https://aistudio.google.com/docs/terms) API'yi 18 yaş ve üzeri kişilere, profesyonel kullanım için sunar. Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de kullanılan uygulamalar için ücretli plan ister.

### Diğer yollar

- **Anahtarla ChatGPT veya Claude.** **Ayarlar → Eşya analizi** bölümünden seçilir. Bu anahtarlar kullandıkça ücretlidir.
- **Anahtarsız.** Affixary soruyu hazırlar, sen kullandığın sohbete yapıştırır ve yanıtı geri kopyalarsın.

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
- Bir karar yanlış görünüyorsa **Diğer → Bu karar yanlış** seçeneğine bas. Kayıt yalnız bilgisayarında durur, sonra bakabilir veya hata bildirimine ekleyebilirsin.
- "Birlikte tak" son 30 dakikada kopyaladıklarına bakar ve eşyaları ikişer dener. Birini sattıysan Affixary bunu göremez.
- En büyük vuruş bir tahmindir, Armour, Evasion ve Block hesaba katılmaz.
- Affixary ticaret fiyatlarını bilmez. Nadir bir şeyi Salvage etmeden önce fiyatına bak.

Hata mı buldun? [Bildir](https://github.com/sXdeha/affixary/issues) ve eşya metnini ekle.

Mod tier'ları MIT lisanslı [RePoE](https://github.com/repoe-fork/poe2) verisinden gelir.

---

Telif hakkı © 2026 sXdeha. Tüm hakları saklıdır. Affixary'nin Grinding Gear Games ile bağlantısı yoktur.
