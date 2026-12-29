<p align="center"><img src="docs/images/banner.png" alt="Affixary" width="840"></p>

<h3 align="center">Path of Exile 2'de eşyayı kopyala, takıp takmayacağını bir saniyede öğren.</h3>

<p align="center">
  <a href="https://github.com/sXdeha/affixary/releases/latest"><b>Windows için indir</b></a> &nbsp;·&nbsp;
  <a href="#başlarken">Başlarken</a> &nbsp;·&nbsp;
  <a href="#kısayollar">Kısayollar</a> &nbsp;·&nbsp;
  <a href="README.md">English</a>
</p>

<p align="center">Ücretsiz, Windows 10 ve 11 için. Oyunun İngilizce sürümüyle çalışır.</p>

<p align="center"><img src="docs/images/verdict.png" alt="Oyundaki kart sırayla Equip, Salvage ve Upgradable kararlarını gösteriyor" width="840"></p>

Yerden bir Rare aldın ve hesap başladı. 34 Life, giden Cold Resistance'a değer mi? Cap'in bozuluyor mu? Build'in bunu istiyor mu?

Eşyanın üzerinde **Ctrl+C**'ye bas. Affixary onu üzerindekiyle karşılaştırır, build'ine bakar ve cevabı oyundan çıkmadan ekrana getirir.

Stat hesabını uygulama yapar, kararı bir yapay zekâ modeli verir. Bunun için kendi anahtarını kullanırsın, Gemini'nin ücretsiz kotası var. Path of Building kurman gerekmez.

*Görseller İngilizce, uygulama Türkçe de çalışır.*

## Net cevap

![Ana ekranda yeşil cam kürenin içinde Equip kararı, iki yanında değişen statlar](docs/images/home.png)

- **Önce tek kelime.** *Tak* ya da eşyayla ne yapacağın: *Salvage et*, *Disenchant et*, *Sat* veya biraz currency'ye değiyorsa *Geliştirilebilir*.
- **Sonra takas.** Üzerindekine göre kazandığın ve kaybettiğin en önemli statlar. Geri kalanı için **F8**'e bas: cap'in altına düşen Resistance'lar, mod tier'ları ve modelin ne kadar emin olduğu.
- **Neyi bozacağını da söyler.** Değişim bir skill'i veya eşyayı gereken attribute'ten yoksun bırakıyorsa kart ne kadar eksik kaldığını ve ne zaman takabileceğini yazar.

## İki eşya, tek yükseltme

![Bir yüzük için Equip together kartı ve düşen Fire Resistance'ı kapatan çizme. Kart açılınca dayanabildiğin en büyük vuruş görünüyor](docs/images/pair.png)

Bu yüzük 30% Fire Resistance düşürüyor, biraz önce kopyalanan çizme onu geri getiriyor. Kart bu yüzden ikisini birlikte takmanı söylüyor. Açınca değişimden önce ve sonra dayanabildiğin en büyük vuruşu da görürsün.

## Satıcıda alışveriş

![Satıcı modunda üç teklif, biri alınacak, ikisi bırakılacak](docs/images/vendor.png)

Oyunda **Ctrl+Shift+F7**'ye bas ve satıcıdaki eşyaları kopyala. Affixary teklifleri hem ekipmanınla hem birbiriyle karşılaştırır ve hangisinin altına değdiğini söyler. İşin bitince aynı tuşa tekrar bas.

## Build'ini tanır

![Eksikler sayfasında Resistance değerleri, sıradaki hedef ve kalan eksikler](docs/images/build.png)

- **En zayıf parçan.** Sırada hangi parçanın olduğunu ve üzerinde ne araman gerektiğini görürsün. Tek düğme, satıcının arama kutusuna yapıştıracağın metni kopyalar.
- **Rehberin.** Maxroll veya Mobalytics rehberini içe aktar ya da Path of Building 2 kodunu yapıştır. Eşyalar bulunduğun aşamada o plana göre değerlendirilir.
- **Skill'lerin ve Spirit'in.** Bir skill gem'i kopyala ve **Ctrl+Shift+F9** ile ekle. Affixary artık gereksinimlerini izler, kaç buff'a yer olduğunu da söyler.
- **Bütün karakterlerin.** Her birinin ekipmanı, Level'ı, hedefi ve geçmişi ayrı durur.

## Başlarken

Windows 10 veya 11 (64 bit) ve ücretsiz [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (**Desktop Runtime**, **x64**) gerekir.

1. [Son sürümden](https://github.com/sXdeha/affixary/releases/latest) **AffixarySetup** dosyasını indirip çalıştır.
2. Uygulama İngilizce açılır. Sağ üstten **Türkçe**'yi seç. Sonradan **Ayarlar → Genel** bölümünden de değiştirebilirsin.
3. İlk ekranda **Ücretsiz anahtarı kur**'a bas. Önerdiğimiz seçenek Gemini Decision 2'dir: hızlı cevap verir ve Google ona ücretsiz kota tanır. [Anahtar nasıl alınır?](#gemini-ile-ücretsiz-karar)
4. Oyunda üzerindeki her parçaya gelip **Ctrl+C**'ye bas. Affixary artık ekipmanını biliyor.
5. **Build → Karakter** sayfasında Resistance, Life ve Energy Shield değerlerini bir kez gir. Bunlar olmadan Affixary cap için uyaramaz, en büyük vuruşu hesaplayamaz ve birlikte takılacak eşyaları bulamaz.
6. Bulduğun eşyayı kopyala. Karar oyunun üzerinde görünür.

Oyunun dili İngilizce kalsın, Affixary İngilizce eşya metnini okur.

> **Windows "Bilgisayarınızı korudu" derse:** Kurulum dosyası kod imzalı değil, SmartScreen bu yüzden uyarır. Dosyayı bu sayfadan indirdiysen **Ek bilgi → Yine de çalıştır** seçeneğini kullan. Her sürümde dosyaların SHA-256 değeri yazar.

### Gemini ile ücretsiz karar

1. Açılan pencerede **API anahtarı oluştur**'a bas. Tarayıcıda Google AI Studio açılır. Google hesabınla giriş yapıp bir anahtar oluştur.
2. Anahtarı Affixary'ye yapıştır ve **Modelleri getir**'e bas. **gemini-decision-2** seçili gelir.
3. **Bu modeli kullan**'a bas. Artık kopyaladığın her eşya kendiliğinden değerlendirilir.

Google'ın koşulları 18 yaş ve üzeri, profesyonel kullanım içindir. Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de kullanılan uygulamalar için ücretli plan ister. [Buradan okuyabilirsin](https://aistudio.google.com/docs/terms).

<details>
<summary><b>Ücretsiz ne demek?</b></summary>

- Kotayı Google belirler ve değiştirebilir. Dolduğunda Affixary haber verir, sonra devam edebilirsin. Bir eşya genelde iki soru harcar, umut veren bir ikili en fazla dört soru daha. [Güncel kotalar](https://aistudio.google.com/docs/rate-limits).
- O Google projesinde faturalandırmayı açma. Açarsan Google kullanım için ücret alabilir.
- Ücretsiz kotada Google, gönderdiğin eşya ve build metnini ürünlerini geliştirmek için kullanabilir ve bu metinleri insanlar okuyabilir.

</details>

<details>
<summary><b>Anahtarlı ve anahtarsız diğer yollar</b></summary>

- **Anahtarla ChatGPT veya Claude.** **Ayarlar → Eşya analizi** bölümünden seçilir. Bu anahtarlar kullandıkça ücretlidir.
- **Anahtarsız.** Affixary soruyu hazırlar, sen kullandığın sohbete yapıştırır ve yanıtı geri kopyalarsın.

</details>

## Kısayollar

| Tuş | Ne yapar? |
| --- | --- |
| `Ctrl+C` | Eşyayı değerlendirir, üzerindeyse ekipmanına kaydeder |
| `F8` | Karttaki ayrıntıları açar veya kapatır |
| `Ctrl+Shift+F7` | Satıcı modunu açar veya kapatır |
| `Ctrl+Shift+F8` | Panodaki eşyayı değerlendirir |
| `Ctrl+Shift+F9` | Önerilen eşyayı takılı olarak kaydeder veya yeni kopyaladığın skill gem'i ekler |
| `Ctrl+F` | Affixary penceresinde geçmişteki eşyaları arar |

Oyunda çalışan tuşları **Ayarlar → Kısayollar** bölümünden değiştirebilirsin.

## Güncelleme

Yeni sürüm çıkınca pencerenin üstünde **Güncelle** düğmesi belirir. Bir kez basman yeter: Affixary güncellemeyi bu sayfadan indirir, doğrular ve yeniden açılır. Karakterlerin ve ayarların yerinde kalır. Otomatik denetimi **Ayarlar → Sistem** bölümünden kapatabilirsin.

## Gizlilik

- Affixary eşyaları Ctrl+C ile panoya gelen metinden okur. Oyunun belleğini okumaz, tuşa basmaz, oyunda senin yerine bir şey yapmaz.
- Karakterinin adını, seviyesini ve bulunduğu bölgeyi oyunun `Client.txt` günlüğünden okur. **Ayarlar**'dan kapatabilirsin.
- Çantandaki bir eşyayı kopyaladıktan sonra onu takıp takmadığını görmek için fareyi en fazla 12 saniye izler. Bunu da kapatabilirsin. Günlük ve fare hareketi hiçbir yere gönderilmez.
- Karakterlerin, ekipmanın ve geçmişin bilgisayarında kalır. API anahtarın Windows hesabına özel şifrelenir.
- Değerlendirme için eşya, ilgili ekipmanın ve build hedefin seçtiğin sağlayıcıya gider. Ücretsiz kullanımda bazı sağlayıcılar gönderilen metni ürünlerini geliştirmek için kullanabilir.
- Güncelleme denetimi GitHub'a yalnız en yeni sürüm numarasını sorar.

## Bilmen gerekenler

- Karar bir dil modelinin tavsiyesidir, Affixary okuyabildiği statlarla denetler. Özellikle sıra dışı Unique'lerde yanılabilir. Bir karar yanlış görünüyorsa **Karar yanlış mı?**'ya bas. Kayıt bilgisayarında kalır, istersen hata bildirimine eklersin.
- "Birlikte tak" son 30 dakikada kopyaladıklarına bakar ve eşyaları ikişer dener. Birini sattıysan Affixary bunu göremez.
- En büyük vuruş Life, Energy Shield ve Resistance değerlerinden tahmin edilir. Armour, Evasion ve Block hesaba katılmaz.
- Affixary DPS'ini hesaplamaz. Pahalı bir eşya almadan önce [Path of Building 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) ile bak.
- Affixary ticaret fiyatlarını bilmez. Nadir bir şeyi Salvage etmeden önce fiyatına bak.
- Affixary takılı eşyayı yeni bulduğundan farenin yerine bakarak ayırır. Bu, 16:10 ile 21:9 arası ekranlarda çalışır. 16:9 dışındakiler yeni ve gerçek bir ultrawide ekranda henüz denenmedi, ekipmanın kaydolmuyorsa lütfen bildir. 32:9 ekranda taktığın her parçayı kopyalayıp Affixary penceresinde **Diğer → Eşya inceleme → Takılı olarak kaydet**'e bas.

Hata mı buldun? [Bildir](https://github.com/sXdeha/affixary/issues) ve eşya metnini ekle.

Mod tier'ları MIT lisanslı [RePoE](https://github.com/repoe-fork/poe2) verisinden gelir. Seviyeye göre olağan düşman Accuracy ve hasar değerleri yine MIT lisanslı [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) projesindendir.

---

Telif hakkı © 2026 sXdeha. Tüm hakları saklıdır. Affixary'nin Grinding Gear Games ile bağlantısı yoktur.
