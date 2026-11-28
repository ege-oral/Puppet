# Eksik çizimler için ChatGPT istemleri (Efe's Stage)

## Nasıl kullanılır
1. ChatGPT'de **yeni bir sohbet** aç, önce aşağıdaki **STİL KİLİDİ** metnini, ona referans olarak şu 3 görseli ekleyerek gönder:
   - `Assets/_Game/Art/Backgrounds/BG_Home.png` (mekân stili)
   - `Assets/_Game/Art/Characters/Coworker1.png` (karakter + ip stili)
   - `Assets/_Game/Art/Edmund/Edmund_Head.png` (Edmund'un yüzü)
2. Sonra aşağıdaki istemleri **her mesajda bir tane** gönder. Her görseli dosya adıyla kaydet (adı başlıkta yazıyor).
3. "transparent background" yazanları **PNG, şeffaf arka planlı** iste. Şeffaf gelmezse: *"Same image, transparent PNG background, nothing else changed."* yaz.
4. Hepsini bana tek mesajda (ya da birkaç mesajda) gönder, ben keser, oyuna yerleştiririm.

---

## STİL KİLİDİ (ilk mesaj)
```
We are making art for a 2D side-view puppet-theatre game. Match the attached images EXACTLY:
hand-drawn ink illustration with heavy cross-hatching, slightly wobbly brown-black outlines,
muted vintage palette (sepia, olive green, dusty blue-grey, warm lamp orange), aged paper grain,
storybook / Edwardian look, flat straight-on side view (no perspective tilt, camera at eye level).
Characters are wooden marionettes with visible ball joints and puppet strings going straight up
out of the top of the image. No text, no letters, no watermark, no frame/border in any image.
Reply only "OK" and wait for my requests.
```

---

## 1) Ev (Apartment) — görev istasyonları
Şu an kutu/renkli kutu duranlar. Hepsi **şeffaf arka planlı ayrı nesne**.

**Prop_Shower.png** (banyo/duş köşesi)
```
Transparent background PNG, 1024x1536. A narrow old bathroom corner seen straight from the side:
a clawfoot bathtub with a striped shower curtain on a ring rail and an old brass shower head,
small tiled wall patch behind it, a towel hook. Same ink/cross-hatch style. No characters.
```

**Prop_Stove.png** (ocak)
```
Transparent background PNG, 1536x1024. A small cast-iron kitchen stove/oven seen straight from the side,
two burners on top with a black frying pan on one, oven door with a small window, a kettle,
a tiny bit of soot. Same ink/cross-hatch style. No characters.
```

**Prop_AccordionChair.png** (akordeon + sandalye)
```
Transparent background PNG, 1024x1536. A simple wooden chair seen from the side with a worn red
accordion resting on the seat, its leather straps hanging down. Same ink/cross-hatch style.
```

**Prop_Calendar.png** (duvar takvimi — günü oyun yazacak)
```
Transparent background PNG, 1024x1024. A paper tear-off wall calendar hanging on a nail, top strip
dark red, big EMPTY cream area in the middle for writing (leave it blank, no numbers, no text),
slightly curled corners. Same ink/cross-hatch style.
```

**BG_HomeRight.png** (evin sağ duvarı + çıkış kapısı tarafı, şu an düz renkli panel)
```
1672x941. Continue the attached bedroom (same wallpaper, same skirting board, same floorboards,
same lighting) to the RIGHT: a plain wall section with a coat rack, a small mirror and the apartment's
front door at the far right. Left edge must continue seamlessly from the attached image.
No characters.
```

### Yatak (yatarken tuhaf durmasın diye iki katman)
**Bed_Back.png**
```
Transparent background PNG, 1536x1024. The SAME bed as in the attached bedroom image, side view,
but drawn WITHOUT the blanket: only headboard, footboard, mattress and pillow.
```
**Bed_Blanket.png**
```
Transparent background PNG, 1536x1024, same size and position as the previous bed image.
ONLY the grey-green blanket of that bed, draped over an empty mattress shape, so it can be layered on top
of a puppet lying in the bed. Nothing else in the image.
```

---

## 2) Ofis
**Prop_ManagerMonitor.png** (Grimsby'nin masasındaki ekran, şu an mavi kutu)
```
Transparent background PNG, 1024x1024. A bulky 1980s beige CRT computer monitor with keyboard, side view
facing slightly to the left, greenish glowing screen with no text on it. Same ink/cross-hatch style.
```

**Prop_OfficePartition.png** (büyük ofis ile müdür odası arasındaki düz gri blok)
```
Transparent background PNG, 1024x1536. A tall office partition wall: dark wood frame with frosted
glass panels, a brass name plate with NO text, matching the attached office style. Straight-on view.
```

**Coworker3.png** (üçüncü çalışan; şimdilik Coworker1 tekrar ediyor)
```
1024x1536, transparent background, SAME style, size, pose and framing as the attached Coworker1:
a tired office worker marionette (a young man in a brown waistcoat, sleeve garters and round glasses),
standing straight, arms down, with puppet strings from head, both hands and both knees going
straight up out of the top of the image. Different face and clothes from the attached worker.
```

---

## 3) Sokak
Arka plan için `BG_Street.png` zaten var, onu katmanlara bölüp kullanacağım. Eksik olanlar:

**BG_StreetRight.png** (sokak uzun olduğu için devamı)
```
1672x941. Continue the attached night street (same bricks, same pavement, same lamp style) to the RIGHT:
a small empty square with a cobblestone patch where a contest stage stands, a closed bakery,
another street lamp. Left edge must continue seamlessly. No characters, no text.
```

**Prop_ContestBooth.png** (yarışma standı)
```
Transparent background PNG, 1536x1536. A small travelling-fair contest booth: wooden stage platform
with a red-and-gold striped canopy, bunting, two lanterns, a short red carpet in front, an empty
signboard on top (no text). Side view. Same ink/cross-hatch style.
```

**Judge.png** (jüri kuklası)
```
1024x1536, transparent background, same style/framing as the attached Coworker1: a pompous old judge
marionette with a top hat, monocle, big grey moustache and a long coat, holding a small golden
pair of scissors, strings going straight up out of the image.
```

**Prop_ContestPoster.png** (afiş)
```
Transparent background PNG, 1024x1536. An old paper poster pasted on a wall, torn edges, a big drawing
of golden scissors in the middle and decorative frames, with EMPTY blank areas where the title and the
price would go (no letters at all).
```

**Prop_HatCoins.png** (çalgıcının şapkası)
```
Transparent background PNG, 1024x1024. An upside-down worn top hat on the ground with a few copper and
gold coins inside and two coins beside it. Side view.
```

---

## 4) Final — boş kukla tiyatrosu sahnesi
**BG_Theatre.png**
```
1672x941. Inside an empty old puppet theatre, seen from the audience straight-on: dark wooden stage
floor, a heavy red velvet curtain pulled to both sides, a painted proscenium arch with gold leaf,
a single spotlight beam from above, darkness in the back. No characters, no text.
```
**Theatre_CurtainL.png / Theatre_CurtainR.png / Theatre_Valance.png** (önde duracak perde katmanları)
```
Transparent background PNG, 1024x1536. ONLY the left (then: right) red velvet curtain from the previous
theatre image, gathered with a gold rope tie. (Third one: 1672x400, only the top scalloped valance.)
```

---

## 5) Ön plan siluetleri (şu an koyu kare/elmas/blob'lar)
Dört ayrı istem, hepsi **şeffaf arka planlı, tamamen koyu (neredeyse siyah, #15121a)** siluet:
```
Transparent background PNG, 1536x1024. A pure dark silhouette (single near-black color #15121a, no inner
detail) of <X>, as seen from the front row of a theatre.
```
`<X>` yerine sırayla:
- `Silhouette_Seats.png`: "the backs of three theatre seats with two audience heads, one wearing a hat"
- `Silhouette_Ropes.png`: "hanging stage ropes with two sandbags and a pulley, hanging from the top edge"
- `Silhouette_Lamp.png`: "a footlight row of old stage lamps along the bottom edge"
- `Silhouette_Plant.png`: "a large potted fern on the left edge"

---

## 6) El çeşitleri (Tepeden tutan el)
**GiantHand2.png / GiantHand3.png**
```
Same size, style and sleeve as the attached GiantHand.png (attach it), the same giant puppeteer hand
holding the wooden control bar from above, but: (2) the hand tilted and pinching the bar with two
fingers, (3) the hand gripping the bar tightly, knuckles white, angry. Sleeve slightly longer.
Transparent background.
```

---

## 7) Arayüz
**UI_Day3.png**: `UI_Day1.png` ve `UI_Day2.png` ile aynı:
```
Same design, size and style as the attached UI_Day1.png (attach it and UI_Day2.png), but the third day.
Keep the exact same hanging wooden sign; change only the text to "3.GÜN" and the ribbon to "ÇARŞAMBA".
```
