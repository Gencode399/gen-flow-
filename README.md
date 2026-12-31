# Gen Flow

Kişiye özel, **sunucuda dosya tutmayan** dosya aktarım portalı + Windows (WinUI 3) kurulum sihirbazı.

Dosyalar **WebRTC ile tarayıcıdan tarayıcıya doğrudan** gider: yerel ağda da internette de saniyeler içinde, uçtan uca şifreli. Sunucu yalnızca bağlantı kurulum mesajlarını (SDP/ICE) taşır; oda kayıtları **7 gün sonra otomatik silinir**.

## Nasıl çalışır?

1. **Gen Flow (Windows, WinUI 3)** sihirbazını çalıştırın: portal adı → tema → dosya sınırı → alan adı / platform.
2. Sihirbaz masaüstüne hazır bir **ZIP** üretir.
3. ZIP'i **Vercel** veya **Netlify**'a sürükleyin. Portalınız kendi alan adınızda yayında.
4. Gönderenler portalda dosya seçip bir **gönderim kodu** üretir; siz **Gelen Kutusu** sekmesinden indirirsiniz. Dosya hiçbir sunucuya yazılmaz — siz çevrimiçiyken doğrudan cihazınıza akar.

## Yapı

| Yol | İçerik |
|---|---|
| `apps/desktop/GenFlow/` | WinUI 3 / C# kurulum sihirbazı (Windows 10 19041+) |
| `portal/` | Vercel + Netlify uyumlu portal (statik sayfa + `/api/signal`) |
| `portal/public/index.html` | Gönder + Gelen Kutusu arayüzü (P2P WebRTC, çok kanallı) |
| `portal/api/signal.js` | Yalnızca sinyal mesajları; dosya baytı geçmez, 7 günde temizlenir |
| `tools/generate-package.mjs` | Komut satırından aynı paketi üretir (sihirbazsız) |
| `scripts/build-windows.ps1` | Windows'ta tek komutla `.exe` derler |
| `.github/workflows/build-windows.yml` | Windows runner'da `GenFlow.exe` üretir (artifact) |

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
