# Hikâye (Story)

Oyunun baştan sona akışı: Gün 1, Gün 2, final kaçış ve "Devamı Gelecek".

## Açmak ve oynamak
- **Puppet > Build Story Scene**: `Assets/_Game/Scenes/Story.unity` sahnesini kurar (üzerine yazar) ve Build Settings'in başına ekler.
- **Puppet > Play Story**: sahneyi açıp Play'e basar.
- Sahne kurulduktan sonra mekânlardaki noktaları (`World/<Mekân>/Points`) ve objeleri sürükleyerek ayarlayabilirsiniz. Kurucuyu yeniden çalıştırırsanız bu ayarlar sıfırlanır.

## Test kısayolları (editör)
- **Tab** (ya da F1): o anki minigame'i geç.
- **F5** Gün 1 · **F6** Gün 1 sokak · **F7** Gün 2 · **F8** Final · sonda **R** baştan.
- Editörde her bölüm başında çekmece numarası ve şifreler Console'a yazılır.

## Dosyalar
- `StoryDirector.cs`: senaryonun tamamı (metinler, seçimler, sıra).
- `StoryUI.cs`: diyalog, seçim menüsü (kilitli seçenekte el karışır), zorla Evet, defter, şifre girişi, kart.
- `EdmundPuppet.cs`: Edmund. Ege'nin parçalı çizimleri + Efe'nin `PuppetRig` eklem ölçüleri, dev el ve 5 ip.
- `Location.cs`, `WorkerNpc.cs`, `StoryCamera.cs`: mekân, çalışanlar, kamera.
- `Minigames/`: balon oyunu köprüsü (Efe'nin sahnesi), ritim, kaçak imleç, kaçış.
- `StoryTypes.cs`: durum ve denge ayarları (`StoryTuning`).
- Kurucu: `Assets/_Game/Scripts/Editor/StorySceneBuilder.cs`.

## Görseller
- Karakterler `Assets/_Game/Art/Characters/` altında. Kurucu şu adları tanır: `Boss.png`, `Busker.png`, `Coworker1.png` … `Coworker6.png` (yoksa eski `Coworker.png`).
- Patron ya da çalgıcı çizimi yoksa yerine koyu siluet konur.
- Karakterler aynı 1024x1536 tuvale çizilmeli (Edmund_Full gibi); kurucu tuvale göre ölçekler, ayakları çizimin alt kenarına oturtur.
- Çalışan çizimlerindeki ipler üst kenardan okunup tavana (Gün 1) ya da dev ele (Gün 2) uzatılır. İpsiz çizime ip eklenmez.
- Yeni görsel ekledikten sonra **Puppet > Build Story Scene**.
- Yazılar `Assets/_Game/Fonts/Story SDF.asset` ile (Türkçe harfler için dinamik font).
