# Gen Flow

Kişiye özel, **sunucuda dosya tutmayan** dosya aktarım portalı + Windows (WinUI 3) kurulum sihirbazı.

Dosyalar **WebRTC ile tarayıcıdan tarayıcıya doğrudan** gider: yerel ağda da internette de saniyeler içinde, uçtan uca şifreli. Sunucu yalnızca bağlantı kurulum mesajlarını (SDP/ICE) taşır; oda kayıtları **7 gün sonra otomatik silinir**.

## Nasıl çalışır?

1. **Gen Flow (Windows, WinUI 3)** sihirbazını çalıştırın: portal adı → tema → dosya sınırı → alan adı / platform.
2. Sihirbaz masaüstüne hazır bir **ZIP** üretir.
3. ZIP'i **Vercel** veya **Netlify**'a sürükleyin. Portalınız kendi alan adınızda yayında.
4. Gönderenler portalda dosya seçip bir **gönderim kodu** üretir; siz **Gelen Kutusu** sekmesinden indirirsiniz. Dosya hiçbir sunucuya yazılmaz — siz çevrimiçiyken doğrudan cihazınıza akar.
5. Kurulum bitince uygulamanın ana ekranı **Gelen Dosyalar** panelidir: site adresine yerel HTTP ile bağlanır, sunucunun açık olup olmadığını ve bekleyen aktarımları (dosya adları, boyutlar, saat) yerel WinUI listesinde gösterir; web gönderen tarafı da "Alıcı çevrimiçi" göstergesini bu bağlantıdan görür. **İndir** dediğinizde WebRTC motoru (WebView2) aktarımı klasörünüze indirir. Sihirbazın son adımı **İnternetten alım**: yayınladığınız sitenin linkini verin, isterseniz **masaüstüne 'Gen Flow Alım' kısayolu** eklenir (uygulamayı doğrudan alım modunda, sitenize bağlı açar). **İsterseniz tarayıcı bile açmayın:** Windows uygulamasındaki **İnternetten Doğrudan Al** ekranına portal adresinizi bir kez girin. Gelen kutusu uygulamanın içinde (WebView2) açık kalır; biri size dosya gönderdiğinde indirme otomatik olarak seçtiğiniz klasöre düşer ve C++ katmanıyla CRC-32 parmak izi doğrulanır.

## Yapı

| Yol | İçerik |
|---|---|
| `apps/desktop/GenFlow/` | WinUI 3 / C# kurulum sihirbazı (Windows 10 19041+) |
| `portal/` | Vercel + Netlify uyumlu portal (statik sayfa + `/api/signal`) |
| `portal/public/index.html` | Gönder + Gelen Kutusu arayüzü (P2P WebRTC, çok kanallı) |
| `portal/api/signal.js` | Yalnızca sinyal mesajları; dosya baytı geçmez, 7 günde temizlenir |
| `tools/generate-package.mjs` | Komut satırından aynı paketi üretir (sihirbazsız) |
| `scripts/build-windows.ps1` | Windows'ta tek komutla `.exe` derler |
| `native/genflow-core/` | **Rust** çekirdek: chunk/lane planı, slug ve limit kuralları (C ABI → C#) |
| `native/genflow-native/` | **C++** katman: akışlı CRC-32/FNV dosya parmak izi (`genflow_native.dll`) |
| `.agents/skills/ui-unslop/` | Vendored **ui-unslop** becerisi — tüm UI çalışmalarında uyulur |
| `.github/workflows/build-windows.yml` | Windows runner'da `GenFlow.exe` üretir (artifact) |
| `.github/workflows/release.yml` | Etiket/`workflow_dispatch` ile GitHub Release yayınlar |

## Tasarım (ui-unslop)

Arayüzler [.agents/skills/ui-unslop](.agents/skills/ui-unslop/SKILL.md) kurallarına göre tasarlanır:
her görsel karar ürünün işinden (hızlı, doğrudan, saklamasız aktarım), içerikten,
bir etkileşimden veya markadan gerekçelenmelidir. Degrade, cam efekti, parlama,
emoji-ikon ve tek tip kart ızgarası gerekçesiz kullanılmaz. Masaüstünde bu,
gerçek WinUI 3 kabuğu demektir: Mica + özel başlık çubuğu + `NavigationView`,
sistem vurgu rengi ve yerel `InfoBar` geri bildirimi.

## Release

GitHub → Actions → *Release Gen Flow* → `v1.0.0` ile çalıştırın (veya `v*` etiketi itin).
Release'e `GenFlow-Windows-x64.zip` ve `genflow-portal.zip` eklenir.

## Hızlı başlangıç

**Hazır exe:** GitHub → Actions → *Build Gen Flow (Windows)* → `GenFlow-Windows-x64` artifact'ini indirin.

**Windows'ta kendiniz derleyin** (.NET 8 SDK gerekir):
```powershell
.\scripts\build-windows.ps1
# Çıktı: publish\GenFlow\GenFlow.exe
```

**Uygulamasız paket üretin:**
```bash
node tools/generate-package.mjs --name "Portalı" --slug portalim --maxMB 250 --out ./dist/portalim
# dist/portalim klasörünü Vercel'e veya Netlify'a yükleyin
```

## Notlar

- Gönderen ve alıcı **aynı anda çevrimiçi** olmalıdır (dosya bekletilmez).
- Zor NAT arkasında TURN gerekebilir; varsayılan STUN sunucuları çoğu ev/ofis ağında yeterlidir.
- Yerel ağda iki tarayıcı doğrudan bağlanır; trafik internete hiç çıkmaz.
