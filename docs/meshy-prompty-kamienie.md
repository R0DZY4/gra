# Prompty do Meshy: kamienie do gry (8 rodzajów, razem 36 modeli)

Przed generowaniem ustaw w Meshy **Target polycount** podany przy każdym rodzaju (albo zrób Remesh na tę liczbę). To ustawienie pilnuje limitu, sam prompt tylko podpowiada.

Każdy model pobierz jako .fbx z teksturą .png, nazwij oba pliki tak jak nad promptem i włóż do folderu `G:\modele\kamien` (może być spakowany .zip z Meshy, bez zmiany nazwy).

Wielkością w Meshy się nie przejmuj: rozmiar każdego kamienia ustawia gra.

## Postęp

| Rodzaj | Limit trójkątów | W grze |
|---|---|---|
| Kamyki | 150 | 0 z 3 |
| Kamienie na łące | 300 | 2 z 6 |
| Głazy w lesie | 300 | 1 z 6 |
| Duże głazy narzutowe | 500 | 1 z 5 |
| Skałki: granit | 500 | 1 z 4 |
| Skałki: wapień | 500 | 0 z 4 |
| Skałki: piaskowiec | 500 | 1 z 4 |
| Kamienie w wodzie | 300 | 0 z 4 |

Rodzaje bez własnych modeli pożyczają kształt: kamyki i kamienie w wodzie od kamieni z łąki, skałki wapienne od granitu i piaskowca.

## Kamyki (limit 150)

Małe kamyki na łąkach, żwirze i piargach (0,15–0,8 m).

**1. `kamyk_01_plaski`**
```
Low-poly small pebble rock for a strategy game, maximum 150 triangles. A single small natural stone, warm light grey, slightly worn edges. This version: flat and wide, like a skipping stone. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `kamyk_02_okragly`**
```
Low-poly small pebble rock for a strategy game, maximum 150 triangles. A single small natural stone, warm light grey, slightly worn edges. This version: compact and roundish, but clearly faceted. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `kamyk_03_ostry`**
```
Low-poly small pebble rock for a strategy game, maximum 150 triangles. A single small natural stone, warm light grey, slightly worn edges. This version: small broken shard with one sharp edge. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Kamienie na łące (limit 300)

Pojedyncze kamienie na łąkach i wzgórzach (0,6–1,5 m).

**1. `kamien_01_klasyczny`** — ✅ w grze
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: classic chunky stone, a bit wider than tall. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `kamien_02_plaski`**
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: low flat slab with a wide level top. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `kamien_03_klin`**
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: wedge shape, high on one side and sloping down to the other. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `kamien_04_pekniety`** — ✅ w grze
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: one stone with a deep crack running through the middle, both halves joined at the base. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**5. `kamien_05_wysoki`**
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: upright stone, taller than wide, slightly leaning. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**6. `kamien_06_kanciasty`**
```
Low-poly field stone for a strategy game, maximum 300 triangles. A single natural solid stone, warm grey with slightly lighter top faces and darker lower faces, irregular, not symmetrical. This version: blocky stone with nearly square broken corners. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Głazy w lesie (limit 300)

Większe, omszałe głazy w lesie (1,2–2,6 m).

**1. `glaz_lesny_01_kopula`** — ✅ w grze
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: broad dome-like boulder, heavy and low. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `glaz_lesny_02_schodkowy`**
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: boulder with two natural steps on one side. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `glaz_lesny_03_pochylony`**
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: boulder leaning to one side with a slanted flat top. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `glaz_lesny_04_podluzny`**
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: long low boulder, about twice as long as tall. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**5. `glaz_lesny_05_rozlupany`**
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: boulder split by a wide V-shaped notch at the top, solid at the base. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**6. `glaz_lesny_06_garbaty`**
```
Low-poly forest boulder for a strategy game, maximum 300 triangles. A single massive natural boulder, warm dark grey, with muted olive green moss painted only on the upward facing faces, moss is flat color and not separate geometry, irregular, not symmetrical. This version: boulder with two uneven humps, one clearly higher. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Duże głazy narzutowe (limit 500)

Rzadkie, wielkie głazy, które widać z daleka (2,5–5 m).

**1. `glaz_duzy_01_masywny`**
```
Low-poly huge glacial erratic boulder for a strategy game, maximum 500 triangles. A single very large natural boulder with a strong recognizable silhouette, warm grey, a few flat patches of pale lichen and olive moss on the top faces, irregular, not symmetrical. This version: huge rounded block with big flat broken faces. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `glaz_duzy_02_ostry_szczyt`** — ✅ w grze
```
Low-poly huge glacial erratic boulder for a strategy game, maximum 500 triangles. A single very large natural boulder with a strong recognizable silhouette, warm grey, a few flat patches of pale lichen and olive moss on the top faces, irregular, not symmetrical. This version: wide base rising to one off-center pointed peak. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `glaz_duzy_03_plaski_wierzch`**
```
Low-poly huge glacial erratic boulder for a strategy game, maximum 500 triangles. A single very large natural boulder with a strong recognizable silhouette, warm grey, a few flat patches of pale lichen and olive moss on the top faces, irregular, not symmetrical. This version: table-like boulder with a broad flat top and steep sides. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `glaz_duzy_04_pekniety`**
```
Low-poly huge glacial erratic boulder for a strategy game, maximum 500 triangles. A single very large natural boulder with a strong recognizable silhouette, warm grey, a few flat patches of pale lichen and olive moss on the top faces, irregular, not symmetrical. This version: huge boulder with one deep vertical crack, both parts joined at the base. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**5. `glaz_duzy_05_przewieszony`**
```
Low-poly huge glacial erratic boulder for a strategy game, maximum 500 triangles. A single very large natural boulder with a strong recognizable silhouette, warm grey, a few flat patches of pale lichen and olive moss on the top faces, irregular, not symmetrical. This version: boulder with one side slightly overhanging, wide stable base. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Skałki: granit (limit 500)

Skałki na wzgórzach i bloki na urwiskach, mapy z granitem.

**1. `skalka_granit_01_blok`**
```
Low-poly granite rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, cool medium grey granite, thick angular blocks with vertical cracks, wide base, irregular, not symmetrical. This version: one tall thick block with a smaller block leaning against it. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `skalka_granit_02_iglica`**
```
Low-poly granite rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, cool medium grey granite, thick angular blocks with vertical cracks, wide base, irregular, not symmetrical. This version: tall pointed spire with a broad base. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `skalka_granit_03_grupa`** — ✅ w grze
```
Low-poly granite rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, cool medium grey granite, thick angular blocks with vertical cracks, wide base, irregular, not symmetrical. This version: three joined blocks of clearly different heights. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `skalka_granit_04_sciana`**
```
Low-poly granite rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, cool medium grey granite, thick angular blocks with vertical cracks, wide base, irregular, not symmetrical. This version: wide rock wall with a jagged uneven top edge. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Skałki: wapień (limit 500)

Skałki na wzgórzach i bloki na urwiskach, mapy z wapieniem.

**1. `skalka_wapien_01_baszta`**
```
Low-poly limestone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, light creamy grey limestone, darker grey in the cracks, sharp ragged edges, wide base, irregular, not symmetrical. This version: tower-like rock with steep sides and a flat broken top. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `skalka_wapien_02_ostra`**
```
Low-poly limestone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, light creamy grey limestone, darker grey in the cracks, sharp ragged edges, wide base, irregular, not symmetrical. This version: sharp narrow fin of rock with a ragged ridge. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `skalka_wapien_03_grupa`**
```
Low-poly limestone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, light creamy grey limestone, darker grey in the cracks, sharp ragged edges, wide base, irregular, not symmetrical. This version: cluster of three joined pointed rocks of different heights. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `skalka_wapien_04_wneka`**
```
Low-poly limestone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, light creamy grey limestone, darker grey in the cracks, sharp ragged edges, wide base, irregular, not symmetrical. This version: bulky rock with a shallow hollow in one side, no hole through. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Skałki: piaskowiec (limit 500)

Skałki na wzgórzach i bloki na urwiskach, mapy z zaokrąglonymi górami.

**1. `skalka_piaskowiec_01_warstwy`** — ✅ w grze
```
Low-poly sandstone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, warm brownish beige sandstone, thick horizontal layers in slightly different shades, wide base, irregular, not symmetrical. This version: stack of four thick uneven horizontal layers. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `skalka_piaskowiec_02_grzyb`**
```
Low-poly sandstone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, warm brownish beige sandstone, thick horizontal layers in slightly different shades, wide base, irregular, not symmetrical. This version: mushroom-like rock, top layer slightly wider than the middle, thick stable stem. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `skalka_piaskowiec_03_prog`**
```
Low-poly sandstone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, warm brownish beige sandstone, thick horizontal layers in slightly different shades, wide base, irregular, not symmetrical. This version: long low ledge with stepped layers. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `skalka_piaskowiec_04_pochylona`**
```
Low-poly sandstone rock outcrop for a strategy game, maximum 500 triangles. Solid rock formation growing out of a hillside, warm brownish beige sandstone, thick horizontal layers in slightly different shades, wide base, irregular, not symmetrical. This version: layered block tilted to one side, layers running diagonally. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

## Kamienie w wodzie (limit 300)

Mokre kamienie w brodach, wodospadach i przełomach.

**1. `kamien_wodny_01_oply`**
```
Low-poly wet river rock for a strategy game, maximum 300 triangles. A single natural river stone, dark wet grey with a slight brown tint, smoother worn shape but still clearly faceted, matte, irregular, not symmetrical. This version: rounded worn stone, wider than tall. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**2. `kamien_wodny_02_plaski`**
```
Low-poly wet river rock for a strategy game, maximum 300 triangles. A single natural river stone, dark wet grey with a slight brown tint, smoother worn shape but still clearly faceted, matte, irregular, not symmetrical. This version: flat stepping stone with a level top. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**3. `kamien_wodny_03_wysoki`**
```
Low-poly wet river rock for a strategy game, maximum 300 triangles. A single natural river stone, dark wet grey with a slight brown tint, smoother worn shape but still clearly faceted, matte, irregular, not symmetrical. This version: taller stone with a narrow rounded top, sticking out of water. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```

**4. `kamien_wodny_04_omszaly`**
```
Low-poly wet river rock for a strategy game, maximum 300 triangles. A single natural river stone, dark wet grey with a slight brown tint, smoother worn shape but still clearly faceted, matte, irregular, not symmetrical. This version: worn stone with dark olive moss as flat color on the top faces. Flat shaded, large sharp faceted faces, simple solid colors, no fine texture, no noise. One solid closed object with a complete closed bottom, resting on its wide base, centered, no ground, no grass, no plants, no water, no loose small stones around, no base plate.
```
