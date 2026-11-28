# Kukla Oyunu: prototip

Jam teması **KONTROL**. Hikâye baştan sona oynanabilir. Görsellerin hepsi placeholder (kutular).

## Nasıl oynanır
- Unity'de üst menüden **Kukla > Oyna** (kısayol: Cmd+Shift+K).
- Ya da `Assets/_Kukla/Kukla.unity` sahnesini açıp Play'e bas.
- Sahnede elle kurulmuş bir şey yok. `Game` bileşeni sahne adı `Kukla` olunca kendiliğinden oluşur ve her şeyi koddan kurar.

## Kontroller
| Yer | Girdi |
|---|---|
| Diyalog | Boşluk / Enter / tık |
| Seçimler | Fare ya da 1-9 tuşları |
| Minigame 1 (Efe'nin balon oyunu) | Tüm klavye. Boşlukla başlar, Bronz ip kopunca hikâyeye dönülür |
| Minigame 2 (ritim) | Yön tuşları |
| Minigame 3 (kaçak imleç) | Fare |
| Final kaçış | Boşluk/W/↑ zıpla, A-D / ←→ hız |

## Test hileleri (editörde)
Mac klavyesinde F tuşları için `fn` gerekebilir.
- **Tab** (ya da F1): o anki minigame'i kazanılmış say. Balon oyunu dahil.
- **F5**: Gün 1. **F6**: Gün 1 sokak. **F7**: Gün 2. **F8**: Final.
- Sonda **R**: baştan oyna.

## Minigame 1: balon oyunu
- Ofiste monitöre geçince `Assets/_Project/Scenes/Efe's Scene Puppet.unity` **ek sahne** olarak yüklenir (`BalloonBridge.cs`).
- O sırada Kukla'nın kamerası, arayüzü, EventSystem'i, mekânı, kuklası ve ışığı kapanır (Efe'nin kamerası her katmanı çizdiği için).
- Hikâye içinde sadece ilk aşama (Bronz ip) oynanır. `BalloonBridge.Stages` ile değiştirilebilir.
- Enter ile sahneyi yeniden yükleme kapalıdır (`BalloonGame.restartOnEnter`).
- Sahne Build Settings'te yoksa yerine eski `TypingGame` oynanır.

## Dosyalar
- `Scripts/Core/Story.cs`: **senaryonun tamamı**. Metinler, seçenekler, sıra burada.
- `Scripts/Core/Tuning.cs`: süreler ve zorluk (minigame süreleri, hata hakkı, kaçış uzunluğu).
- `Scripts/Core/GameState.cs`: gün, kesilen ipler, şifreler, çekmece numarası.
- `Scripts/UI/GameUi.cs`: seçim menüsü (kilitli seçenekte el karışır), **zorla Evet** bileşeni, diyalog, banner, şifre girişi.
- `Scripts/World/Puppet.cs`: kukla, el, 5 ip (`LineRenderer`), ip kesilince sarkan uzuvlar.
- `Scripts/World/WorldBuilder.cs`: 2.5D mekânlar.
- `Scripts/Minigames/`: TypingGame, RhythmGame, CursorGame, EscapeRun.

## Görseller
- Görseller `Assets/_Game/Art/` altında. Oyun bunları `Assets/_Kukla/Resources/KuklaArt.asset` üzerinden yükler (`KuklaArt.cs`).
- Editörde bir alan boşsa Play'de dosya yolundan kendiliğinden doldurulur. Elle doldurmak için: **Kukla > Görselleri bağla**.
- Yeni görsel: `KuklaArt.cs`'e alan ve `Paths` tablosuna yol ekle, sonra menüden bağla.
- Her mekân sabit kameralı tek ekran. Noktalar arka plan görselinin piksel koordinatlarından hesaplanır (`WorldBuilder.W(px, py)`, görsel 1672x941).
- Oyuncu: Ege'nin parçalı Edmund çizimleri, Efe'nin `PuppetRig`'indeki eklem ölçüleriyle birleştirilir (`Puppet.CreateEdmund`).
- Görseli henüz olmayanlar (yönetici, ayakta çalgıcı) kutu kukla olarak duruyor.
