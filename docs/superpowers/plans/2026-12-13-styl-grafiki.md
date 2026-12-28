# Nowy styl grafiki (wersja 3): plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Cel:** gra w stylu obrazu wzorcowego `docs/obrazy/styl-wzor-3.png`: kanciaste, czytelne bryły przyrody, ciepłe miękkie światło, kremowa mgiełka i stonowana, oliwkowa paleta.

**Architektura:** cztery etapy, każdy zamknięty zrzutem z gry obok wzorca i oglądem gracza:
1. Światło i obróbka obrazu: dane w `SkyView` (tablice kluczy barw) i `GameBootstrap` (profil obróbki obrazu).
2. Paleta: stałe kolorów w `MapView`/`GroundTextures`, trawa 3D bierze barwę z mapy kolorów terenu, więc idzie za nią sama.
3. i 4. Bryły przyrody przebudowane w `VegetationView*` na tych samych narzędziach `MeshBuilder`. `Triangle` już dziś daje osobne wierzchołki na każdą ściankę, czyli płaskie cieniowanie. Zostają: odcień w UV, `OsadaTreeTone`, `Species` z 3 wersjami, poziomy szczegółu, wiatr i rysowanie hurtowe.

**Technologia:** Unity 6, URP (Forward+), C#, HLSL, sterowanie edytorem przez unity-mcp (`Unity_RunCommand`, `Unity_GetConsoleLogs`).

**Specyfikacja:** `docs/superpowers/specs/2026-12-13-styl-grafiki-design.md`

## Ograniczenia ogólne

- Zmienia się tylko wygląd. Symulacja, kształt terenu, rozmieszczenie roślin i kolejność losowań (`Random` widoku) bez zmian. Nowe losowe cechy brył idą przez `Hash01(x, z, salt)` albo ziarno budowania bryły.
- ~~Teren zachowuje drobną fakturę.~~ Nieaktualne od 2026-12-28 [decyzja gracza]: teren ma być low-poly, z płaskich ścian w jednym kolorze, bez drobnej faktury.
- Noc, księżyc, zorza rano i wieczorem, gęstość mgły: bez zmian.
- Zostają: 3 wersje kształtu na gatunek, poziomy szczegółu (`TreeLods`, `BushLods` itd.), wiatr, `OsadaTreeTone` z dzisiejszą siłą, kolory w UV. Liczba trójkątów na pierwszym poziomie nie większa niż dziś.
- Spadek liczby klatek w gęstym lesie najwyżej ok. 5%.
- Odpowiedzi, komentarze, dziennik i commity po polsku. W komentarzach znaczniki [decyzja gracza] / [propozycja Claude].
- Po każdym zadaniu: wpis w `docs/DZIENNIK.md`, aktualizacja `docs/superpowers/specs/2026-12-06-osada-design.md` (5.2, punkt o wyglądzie terenu i przyrody) i lokalny commit.
- Nie commitować `node/`, `docs/pomysly-mapa.md`, `ProjectSettings/ProjectSettings.asset`. Bez pushowania bez zgody gracza.
- Commity kończą się linią `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Sposób sprawdzania (wspólny dla wszystkich zadań)

Zmiany są wizualne, więc testem jest zrzut, a nie test jednostkowy.
- **Ujęcie wzorcowe A:** tryb gry, mapa z ziarnem 475646 (ziarno ustawione przez SerializedObject na `GameBootstrap`, potem przywrócone `useRandomSeed=true, seed=12345`). Południe: `sim.Advance(0.5)` aż `DayFraction >= 0.5`, potem pauza. `CameraController` wyłączony. Kamera ok. 10 m nad ziemią, na skraju lasu, z górą w tle, FOV 45.
- **Ujęcie B:** zwykła wysokość kamery strategii, ok. 60–80 m, nad lasem z łąką.
- Zrzut przez `ScreenCapture.CaptureScreenshot` w osobnym wywołaniu po ustawieniu kamery. Pliki do scratchpadu, nazwy `etapN_A.png`, `etapN_B.png`.
- Przed zadaniem 1 robimy zrzuty `etap0_A/B` jako stan wyjściowy, w tych samych ujęciach.
- Po każdym zadaniu: konsola bez nowych błędów (`Unity_GetConsoleLogs`) i `dotnet test` dla `Osada.Simulation.Tests` zielony.
- Nie edytować plików .cs w trybie gry (przeładowanie zabija tryb gry). Kolejność: stop → `AssetDatabase.Refresh()` → czekać na koniec kompilacji → play.

## Na co uważać przy przeglądzie

- Bury, błotnisty obraz: zieleń łąk na zrzucie A ma być wyraźnie zielona (średni kolor trawy w świetle: kanał G co najmniej ok. 1,25 × R).
- Śnieg w cieniu po ociepleniu światła nie może zżółknąć ani zszarzeć jak brud.
- Okolica za granicą mapy (`brightness` < 1) nadal przyciemniona i rozpływająca się w mgiełce.
- Świt i zmierzch po zmianie obróbki obrazu (ACES na Neutral) nie mogą być wyprane ani przepalone. Zrobić dodatkowy zrzut o świcie (`DayFraction` ok. 0,27).
- Drzewa na śniegu, powalone drzewa i bryły z `brightness` < 1 korzystają z nowych brył i muszą wyglądać poprawnie.

---

### Task 1: ciepłe światło, kremowa mgiełka, łagodna obróbka obrazu

**Pliki:**
- Zmiana: `Assets/Scripts/View/SkyView.cs`: tablice `SunLight`, `AmbientSky`, `Horizon` (tylko klucze dzienne y ≥ 0,12), `Zenith` (klucze y ≥ 0,2), barwa mgiełki w dzień (dziś `new Color(0.66f, 0.78f, 0.95f)`), siła cienia w dzień.
- Zmiana: `Assets/Scripts/View/GameBootstrap.cs`: `SetupPostProcessing`, `RenderSettings.fogColor` (wartość startowa).

**Wartości startowe** (do dostrojenia na zrzucie A, kierunek ma się zgadzać):
- `SunLight`: (0,3) → (1, 0,86, 0,70), (0,55) → (1, 0,88, 0,72). Klucze 0,0 i 0,12 bez zmian.
- `AmbientSky`: (0,25) → (0,60, 0,60, 0,60), (0,6) → (0,62, 0,62, 0,62).
- `Horizon`: (0,3) i (0,6) → ok. (0,80, 0,79, 0,74).
- `Zenith`: (0,2) i (0,5) → ok. (0,42, 0,55, 0,75).
- Mgiełka w dzień: barwa niebieska zastąpiona przez (0,80, 0,79, 0,74).
- `light.shadowStrength` w dzień: 0,75 (noc 0,6 bez zmian).
- Obróbka obrazu: `TonemappingMode.Neutral`, `postExposure` 0,1 (dobrać tak, żeby jasność łąki na A była zbliżona do wzorca), `contrast` 5, `saturation` 4, `colorFilter` (1, 0,97, 0,91), `WhiteBalance` usunięty (ciepło daje filtr), `Bloom` próg 0,95 i siła 0,5, `Vignette` 0,2.

- [ ] **Krok 1:** zrobić zrzuty `etap0_A`, `etap0_B` i `etap0_swit` (stan wyjściowy).
- [ ] **Krok 2:** wpisać wartości startowe do `SkyView` i `GameBootstrap` (komentarze z [decyzja gracza 2026-12-13: wersja 3]).
- [ ] **Krok 3:** odświeżyć zasoby i sprawdzić konsolę: brak błędów kompilacji.
- [ ] **Krok 4:** zrzuty `etap1_A`, `etap1_B`, `etap1_swit` i porównanie z wzorcem obok siebie (sklejka 2×1). Oczekiwane: ciepłe światło, ciepłoszare cienie, kremowy horyzont, zieleń dalej zielona, świt nieprzepalony. Dostroić wartości i powtórzyć zrzut, aż kierunek się zgadza.
- [ ] **Krok 5:** `dotnet test` dla symulacji: wszystko zielone.
- [ ] **Krok 6:** dziennik, aktualizacja punktu o obróbce obrazu w specyfikacji ogólnej (5.2, linia „Obraz jest obrabiany jak w aparacie…”: teraz ciepła, miękka korekcja barw [decyzja gracza 2026-12-13]). Commit „Nowy styl, etap 1: ciepłe światło, kremowa mgiełka, łagodna obróbka obrazu”.
- [ ] **Krok 7:** pokazać graczowi `etap0_A` i `etap1_A` obok wzorca. Czekać na jego ogląd przed zadaniem 2.

### Task 2: paleta terenu, trawy, kwiatów i wody

**Pliki:**
- Zmiana: `Assets/Scripts/View/MapView.cs`: kolory łąk (linie z `grass = Color.Lerp(...)`, ok. 468–477), ściółka (74, 80, 50), `ScreeColor`, `AlpineColor`, śnieg (`snowColor`), skały (granit, wapień, piaskowiec, łupek, ok. 600–670), ziemia (112, 96, 72).
- Zmiana: `Assets/Scripts/View/GroundTextures.cs`: kontrast drobnej faktury (pary kolorów w `Grass`, `Soil`, `Rock`, `Snow`, `Gravel` przybliżone do 1 o ok. 40%, np. `Lerp(0,68…1,22)` → `Lerp(0,80…1,12)`).
- Zmiana: `Assets/Scripts/View/FlowerView.cs`: nasycenie kolorów kwiatów obniżone o ok. 15%.
- Zmiana: `Assets/Shaders/Water.shader` albo `Assets/Scripts/View/WaterView.cs` (tam, gdzie zdefiniowana jest barwa wody): lekko cieplejsza, bardziej zielonkawa barwa płytkiej i głębokiej wody.

**Wartości startowe:**
- Łąki: główna oliwkowa ok. (108, 142, 62), odmiany biomów w obrębie ±10 w każdym kanale wokół niej, z zachowaniem ich wzajemnych różnic (mokra łąka chłodniejsza, sucha bardziej żółta).
- Hala: ok. (110, 140, 70). Piarg: ok. (120, 122, 100).
- Skała: każda odmiana przesunięta w stronę ciepłej szarości (R +6, B −6), granit nadal najchłodniejszy, piaskowiec najcieplejszy.
- Śnieg: (242, 241, 236) → (214, 214, 214) zamiast niebieskawych.
- Trawa 3D bierze kolor z `_GrassColorMap` (kolor terenu), więc zmienia się sama. Sprawdzić tylko, czy nie odstaje.

- [ ] **Krok 1:** zmienić kolory w `MapView` i kontrast w `GroundTextures`.
- [ ] **Krok 2:** zmienić kwiaty i wodę.
- [ ] **Krok 3:** konsola bez błędów. Zrzuty `etap2_A`, `etap2_B` i dodatkowo zrzut gór ze śniegiem oraz rzeki z brodem. Porównanie z wzorcem. Oczekiwane: oliwkowe łąki (G ≥ ok. 1,25 × R), cieplejsza skała, kremowy śnieg, spokojna faktura bez ziarnistości, dalej widać różnice biomów i skał.
- [ ] **Krok 4:** `dotnet test`: zielone. Testy generatora map nie sprawdzają kolorów. Jeśli któryś sprawdza, to błąd planu: zapisać i zgłosić.
- [ ] **Krok 5:** dziennik, specyfikacja ogólna (5.2: kolory gruntów i skał w nowej palecie), commit „Nowy styl, etap 2: oliwkowa paleta terenu, cieplejsza skała, kremowy śnieg”.
- [ ] **Krok 6:** pokazać graczowi zrzuty i czekać na ogląd.

### Task 3: drzewa z dużych, kanciastych mas

**Pliki:**
- Zmiana: `Assets/Scripts/View/VegetationView.cs`: `BuildConifer`, `BuildDeciduous`, `BuildWillow`, `BuildAlder`, `BuildSolitary`, `BuildBirch`, kolory koron i pni.

**Interfejsy:**
- Korzysta (bez zmian sygnatur): `MeshBuilder.Blob`, `Cone`, `Limb`, `Triangle`, `Tone`, `TreeMeshes(System.Func<int,int,Mesh> build, int lods = 3)`, `Species`, `VariantAt(x, z)`.
- Daje: te same metody `Build…(int lod, int variant) → Mesh`. `AddTrees` i rozmieszczenie bez zmian.

**Kształty (LOD0; LOD1 i LOD2 to te same masy z mniejszym podziałem):**
- Drzewo liściaste: pień o 6 bokach, gruby i krótki (promień u dołu ok. 0,13 wysokości korony), korona z 4–5 mas: duża środkowa, 2–3 boczne niżej, mała na szczycie. Ikosfera z 1 podziałem, nierówność ok. 0,18.
- Świerk: 3–4 kanciaste stożki o 7–8 bokach piętrami, dolny najszerszy, lekko obrócone względem siebie.
- Brzoza: smukły jasny pień, luźna korona z 3 wydłużonych mas.
- Wierzba: szeroka korona z 4 spłaszczonych mas, nawisające masy opuszczone niżej po bokach.
- Olcha: wąska, wysoka, 3 masy jedna nad drugą.
- Drzewo samotne: szerokie i niskie, 5 mas szerzej rozstawionych.
- Odcień w UV: sąsiednie masy ±0,10 jasności, góra korony jaśniejsza (gradient w `Blob`). `OsadaTreeTone` bez zmian.
- Paleta: liście od (60, 92, 40) do (100, 128, 50), pień (96, 76, 56), pień brzozy zostaje jasny.
- Wersje 0–2 różnią się układem i liczbą mas, wysokością korony i asymetrią.

- [ ] **Krok 1:** przed zmianą zapisać liczbę trójkątów LOD0 każdego gatunku i wersji (log z `Unity_RunCommand` budującego bryły) i liczbę klatek w ujęciu B nad gęstym lasem (średnia z 5 s).
- [ ] **Krok 2:** przebudować drzewo liściaste i zrobić zrzut zbliżenia. Sprawdzić sylwetkę z wzorcem. Potem pozostałe gatunki.
- [ ] **Krok 3:** konsola bez błędów. Powtórzyć pomiar z kroku 1. Oczekiwane: trójkąty LOD0 każdej bryły ≤ stan sprzed zmiany, klatki ≥ ok. 95% poprzednich.
- [ ] **Krok 4:** zrzuty `etap3_A`, `etap3_B`, zbliżenie każdego gatunku, drzewa na śniegu i powalone drzewo. Oczekiwane: gatunki rozpoznawalne po sylwetce z wysokości B, kanty widoczne, las cętkowany jak dotąd.
- [ ] **Krok 5:** `dotnet test`: zielone.
- [ ] **Krok 6:** dziennik, specyfikacja ogólna (punkt o drzewach: nowy styl) i aktualizacja `docs/superpowers/specs/2026-12-11-drzewa-design.md` (dopisek, że kształty zastąpił styl z 2026-12-13). Commit „Nowy styl, etap 3: drzewa z dużych, kanciastych mas”.
- [ ] **Krok 7:** pokazać graczowi zrzuty i czekać na ogląd.

### Task 4: krzaki, uschnięte drzewa, kamienie i rośliny przy wodzie

**Pliki:**
- Zmiana: `Assets/Scripts/View/VegetationView.cs`:
  - krzaki: `BuildLeafyBush`, `BuildFloweringBush`, `BuildJuniper`, `BuildDwarfPine`, `BuildHeathShrub`, `BuildSpruceSapling`, `BuildBeechSapling`,
  - uschnięte drzewa: `BuildSnag`, `BuildBranched`, `BuildLog`, `BuildStump`,
  - kamienie: `BuildRock`, `BuildOutcrop`.
- Zmiana: `Assets/Scripts/View/VegetationView.Pebbles.cs`, `VegetationView.Waterside.cs`, `VegetationView.Wetland.cs`: kolory i, gdzie odstają, kształty.

**Zasady:**
- Krzaki: 1–3 duże masy (ikosfera z 1 podziałem). Kwiaty: 3–5 większych plam w podsiatce 2. Rodzaje, rozmiary, strefy i progi w `AddBushes` bez zmian.
- Uschnięte drzewa: pnie o 6 bokach (`CrookedTrunk` z 6 bokami), 3–4 grube konary zamiast 5–7, bez drobnych gałązek. Huby i mech jako większe plamy. Drewno ciepła srebrzysta szarość.
- Kamienie i skałki: mniej podziałów, duże płaskie ściany, kolor przesunięty w stronę ciepłej szarości (R +6, B −6).
- Trzciny, pałki, paprocie, lilie: paleta oliwkowa (jak liście w zadaniu 3). Kształt zmieniamy tylko, jeśli na zrzucie odstaje.

- [ ] **Krok 1:** zapisać trójkąty LOD0 i klatki, jak w zadaniu 3.
- [ ] **Krok 2:** przebudować krzaki. Zrzut łąki ze skrajem lasu (głóg, róża, liściaste) i hali (kosodrzewina, krzewinki, jałowiec).
- [ ] **Krok 3:** przebudować uschnięte drzewa. Zrzut bagna.
- [ ] **Krok 4:** kamienie oraz rośliny przy wodzie. Zrzut brzegu rzeki i piargu.
- [ ] **Krok 5:** konsola bez błędów. Pomiar trójkątów i klatek: ≤ i ≥ ok. 95%, jak w zadaniu 3.
- [ ] **Krok 6:** zrzuty `etap4_A`, `etap4_B` obok wzorca i `etap0_A`.
- [ ] **Krok 7:** `dotnet test`: zielone.
- [ ] **Krok 8:** dziennik, specyfikacja ogólna (punkty o krzakach i uschniętych drzewach), commit „Nowy styl, etap 4: krzaki, uschnięte drzewa, kamienie i rośliny przy wodzie”.
- [ ] **Krok 9:** pokazać graczowi zestawienie przed/po i czekać na ogląd.
