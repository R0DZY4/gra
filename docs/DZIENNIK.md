# Dziennik projektu „Osada”

Po każdym etapie: co dodano, jak to działa prostymi słowami, gdzie to jest i co można zmienić.

---

## 2026-12-06 · Etap 0 (fundament) i etap 1 (mapa gry)

### Co dodano
- **Podział na dwie warstwy** (sekcja 5.1 dokumentu projektu):
  - `Assets/Scripts/Simulation` (assembly `Osada.Simulation`): czysty C#, bez obiektów Unity. Tu żyje stan gry.
  - `Assets/Scripts/View` (assembly `Osada.View`): Unity, czyli kamera, teren, drzewa i pasek informacji.
- **Zegar gry ze stałym krokiem**: 10 kroków na sekundę czasu gry, prędkości pauza/×1/×2/×4. Doba trwa 2 minuty, pora roku 6 dni.
- **Generator losowej mapy-pogórza** 1024×1024 m według sekcji 5.2: wzgórza, góry (pasma w środku, masywy, czasem brzegi), rzeki z głęboką wodą i brodami, potoki, bagna, łąki, las z pojedynczych drzew.
- **Sprawdzenie grywalności**: start na łące przy lesie i wodzie, z dostępem do większości mapy, rzeki z dala od brzegów, góry najwyżej na 1/4 mapy.
- **Niewidoczna siatka kosztów ruchu** (1 komórka = 1 m) z podglądem pod klawiszem M.
- **Scena `Assets/Scenes/Game.unity`** z kamerą strategiczną i tymczasowym paskiem informacji.
- **12 testów** (Window → General → Test Runner → EditMode), wszystkie przechodzą.

### Jak to działa
1. Przy starcie gra losuje **ziarno** (liczbę od 1 do 999 999). Z ziarna powstaje cała mapa. To samo ziarno zawsze daje tę samą mapę.
2. Najpierw losuje się **przepis**: ile rzek i skąd płyną, gdzie są pasma i masywy, czy są góry na brzegach (`MapRecipe.cs`).
3. Z przepisu powstaje **wysokość terenu**. Pofałdowane wzgórza to szum, a do nich dochodzą góry (`MapGenerator.cs`).
4. **Rzeki** to wijące się krzywe, które żłobią w terenie doliny. W nurcie woda jest głęboka, a przy brzegach i w brodach płytka. Szersze odcinki są płytsze.
5. **Potoki** startują na zboczach i spływają w dół, aż trafią na rzekę. Jeśli utkną w dołku, powstaje tam małe bagienko.
6. **Bagna** powstają w nizinach przy rzekach, a **las** w skupiskach. Las jest gęsty w środku i rzadszy na skraju.
7. **Sprawdzenie** (`MapValidator.cs`): jeśli mapa nie spełnia zasad, generator bierze kolejną próbę z tego samego ziarna. W testach na 30 ziarnach żadne nie zawiodło, średnio 1,5 s na mapę.
8. Widok rysuje z tego teren Unity w kolorach rodzajów terenu („greybox”), półprzezroczystą wodę i drzewa jako proste stożki, rysowane hurtowo (`MapView.cs`).

### Jak sprawdzić w Unity
Otwórz scenę `Assets/Scenes/Game.unity` i naciśnij Play.

| Klawisz | Działanie |
|---|---|
| WASD / strzałki | przesuwanie kamery (Shift: szybciej) |
| Q / E, środkowy przycisk myszy | obrót kamery |
| kółko myszy | przybliżanie i oddalanie |
| Spacja | pauza |
| 1 / 2 / 3 | prędkość ×1 / ×2 / ×4 |
| M | podgląd kosztów ruchu (zielony: szybko, czerwony: wolno, czarny: nie da się przejść) |
| N | nowa losowa mapa |

Na środku łąki stoi szary słup. To miejsce startu osadników, tymczasowe do etapu 3.
Żeby zagrać na konkretnej mapie: w obiekcie `Game` wyłącz `Use Random Seed` i wpisz `Seed`.

### Gdzie co jest
| Plik | Za co odpowiada |
|---|---|
| `Simulation/Core/GameClock.cs` | zegar i kalendarz |
| `Simulation/Core/GameSimulation.cs` | cała symulacja, prędkości, stały krok |
| `Simulation/Map/MapRecipe.cs` | losowanie układu mapy |
| `Simulation/Map/MapGenerator.cs` | budowa terenu krok po kroku |
| `Simulation/Map/MapValidator.cs` | zasady grywalności, wybór startu |
| `Simulation/Map/MovementCostGrid.cs` | koszty ruchu po terenie |
| `Simulation/Map/Noise.cs`, `MapRandom.cs` | szum i liczby losowe z ziarna |
| `View/GameBootstrap.cs` | start gry, klawisze, pasek informacji |
| `View/MapView.cs` | rysowanie terenu, wody i drzew |
| `View/CameraController.cs` | kamera |
| `View/UiText.cs` | wszystkie teksty interfejsu (po angielsku) |

### Co można łatwo zmienić
- Liczbę rzek, gór, potoków i gęstość lasu: `MapRecipe.CreateRandom`.
- Wysokość gór (120 m na jednostkę) i progi rodzajów terenu: stałe na górze `MapGenerator.cs`.
- Zasady grywalności (np. udział gór, odległość lasu i wody od startu): stałe na górze `MapValidator.cs`.
- Szybkość chodzenia po terenach: `MovementCostGrid.CostFor`.
- Długość doby i pory roku: `GameClock.cs`.

### Znane braki i otwarte pytania
- **Brzeg mapy** jest po prostu ucięty. Z boku widać „przekrój” gór i lustro wody pod spodem. Trzeba zdecydować, co ma być za brzegiem.
- Pasek informacji to tymczasowy greybox (IMGUI). Prawdziwy interfejs powstanie później.
- Pory roku jeszcze nie zmieniają mapy (śnieg, zamarzanie rzek). To etap 4.
- Krawędzie rzek na kolorach terenu są lekko „schodkowe”, bo kolor jest co 1 m. To zniknie przy prawdziwej grafice.

---

## 2026-12-06 · Mapa 2×2 km i okolica za brzegiem

### Co się zmieniło
- **Mapa ma teraz 2×2 km** (2048×2048 m, decyzja gracza). Wzgórza, lasy i grzbiety mają tę samą wielkość co wcześniej (`FeatureScale` w `MapGenerator.cs`), więc jest ich więcej. Potoków jest proporcjonalnie więcej. Liczba rzek (1–3) i pasm (1–3) się nie zmienia, a pasma są dłuższe.
- **Za brzegiem teren ciągnie się dalej** (decyzja gracza). Nowy plik `Simulation/Map/MapBackdrop.cs` liczy okolicę tą samą funkcją wysokości co mapę, więc góry i rzeki przechodzą przez granicę płynnie. Rzeki płyną dalej prosto za brzeg.
  - Bliska okolica: pas 1 km wokół mapy, punkt co 8 m, drzewa do 300 m od brzegu.
  - Daleka okolica: do ok. 7 km od mapy, punkt co 32 m, znika we mgle na horyzoncie.
- **Granica jest delikatnie przyciemniona** (decyzja gracza). Teren i drzewa za nią są ciemniejsze i lekko wyblakłe (`MapView.Darken`).
- Kamera może się oddalić do 1500 m. Mgła zaczyna się 2,5 km od kamery.

### Liczby
- Nowa mapa powstaje średnio w ok. 4 s (najdłużej ok. 7 s), a okolica w kolejne 0,7 s. Wynik widać w rogu ekranu jako „generated in”.
- Na mapie rośnie ok. 40–55 tys. drzew, a w okolicy ok. 30 tys.
- 11 testów przechodzi, w tym nowy `BackdropMeetsMapAtBorder`: sprawdza, że okolica i mapa mają na granicy tę samą wysokość.

### Do zrobienia później
- Generowanie trwa kilka sekund i na ten czas gra się zatrzymuje. Później: ekran ładowania i liczenie w tle.
- Potoki i bagna są tylko na mapie, w okolicy ich nie ma. Z daleka tego nie widać.

---

## 2026-12-06 · Łagodniejsze brzegi rzek

### Co się zmieniło
- Brzegi rzek **zmieniają się wzdłuż biegu** (decyzja gracza: „nie aż tak stromo, albo chociaż w niektórych miejscach”):
  - **łagodne odcinki**: szeroka dolina (do ok. 330 m), do 70 m płaskiej łąki nad wodą, ląd schodzi prawie do poziomu wody (0,25 m), a płycizna przy brzegu jest długa,
  - **strome odcinki**: wąska dolina jak wcześniej, zbocza rosną o ok. 30 m na 60 m od wody.
- O tym, który odcinek jest który, decyduje szum w skali ok. 700 m, liczony w najbliższym punkcie rzeki. Dzięki temu cały przekrój doliny ma jeden charakter, a odcinki przechodzą w siebie płynnie, bez ścian.
- Okolica za brzegiem mapy używa tej samej funkcji (`MapGenerator.ShapeValley`), więc dolina nie zmienia się na granicy.

### Gdzie i co można zmienić
Stałe na początku sekcji „Kształt doliny rzecznej” w `Simulation/Map/MapGenerator.cs`:
- `MaxFlatMeters`: szerokość płaskiej łąki nad wodą w najłagodniejszych miejscach,
- `MaxExtraFalloff`: o ile szersze są zbocza doliny,
- `MaxBeachMeters`: długość łagodnego zejścia do wody,
- `BankGentleness`: jak często i jak długie są łagodne odcinki.

Czas generowania się nie zmienił (ok. 4 s). 11 testów przechodzi.

---

## 2026-12-06 · Losowa okolica i prawdziwa woda

### Co się zmieniło
- **Okolica za granicą jest losowa** (decyzja gracza: „żeby za granicą też było losowo i jakoś wyglądało”). Nowy plik `Simulation/Map/Surroundings.cs` losuje z ziarna mapy osobny krajobraz wokół niej:
  - 6–10 pasm górskich i 4–7 masywów, do ok. 4 km od mapy,
  - 1–3 dodatkowe rzeki, które płyną obok mapy,
  - rzeki z mapy płyną dalej i coraz mocniej się wiją (przy samym brzegu biegną prosto, żeby zgadzały się z mapą),
  - bagna przy rzekach i lasy, liczone jak na mapie.
  Na granicy mapy dodatki okolicy łagodnie zanikają, więc teren na brzegu się zgadza. Sama mapa się nie zmieniła.
- Góry przy brzegu mapy mają teraz po drugiej stronie granicy lustrzany grzbiet i łagodnie opadają za narożnikami, zamiast się urywać.
- **Woda jest prawdziwą wodą** (decyzja gracza). Zamiast jednej płaskiej tafli są siatki wody (`View/WaterView.cs`) i własny shader `Assets/Shaders/Water.shader` (`Osada/Water`):
  - **fale płyną z nurtem**: w rzekach wzdłuż koryta, w potokach w dół zbocza. Do tego wolne fale od wiatru, także na stojącej wodzie,
  - **kolor zależy od głębokości**: przy brzegu woda jest przejrzysta i widać dno (piasek, żwir, muł), w nurcie ciemnoniebieska,
  - miękki brzeg zamiast ostrej krawędzi,
  - woda przyjmuje cienie drzew i znika we mgle jak teren.
  Na razie bez odbicia nieba, odblasku słońca i piany (decyzja gracza).
- **Oczka na bagnach są prawdziwą wodą** także w symulacji: mają głębokość (`MapData.WaterDepth`), a drzewa w nich nie rosną.
- Potoki mają lustro wody tuż pod gruntem i spływają po zboczach. Rzeki okolicy (bliskiej i dalekiej) też mają wodę.

### Jak to działa
1. Każdy wierzchołek siatki wody zna wysokość lustra, kierunek nurtu i jasność (za granicą woda jest przyciemniona jak teren).
2. Shader przesuwa teksturę fal z nurtem w dwóch fazach, które się przenikają. Dzięki temu fale płyną bez końca i się nie rozciągają.
3. Głębokość shader bierze z tekstury głębi kamery: porównuje, jak daleko jest dno, a jak daleko lustro wody.

### Gdzie i co można zmienić
- Kolory wody, przejrzystość, wielkość i siła fal, szybkość wiatru: materiał `Assets/Materials/Water.mat`.
- Szybkość nurtu rzek i potoków: stałe na górze `View/WaterView.cs`.
- Ile gór i rzek ma okolica, jak daleko i jak się wiją: `Simulation/Map/Surroundings.cs`.
- Wielkość i głębokość oczek na bagnach: `MapGenerator.SwampPond` i `ConvertToMeters`.

### Liczby
- Woda na mapie to ok. 60–70 kawałków siatki (ok. 75 tys. wierzchołków). W edytorze nadal ok. 50 klatek na sekundę.
- 11 testów przechodzi.

### Do zrobienia później
- Odbicie nieba, odblask słońca i piana przy brzegu, gdy gracz zdecyduje.
- W okolicy nie ma potoków ani oczek na bagnach (z daleka tego nie widać).

---

## 2026-12-06 · Naturalna woda, góry, bagna i dwa rodzaje drzew

### Co się zmieniło
- **Woda: nowy wygląd** (decyzja gracza: jasna, nasycona, lekko stylizowana; piana, błyski i odbicie nieba już teraz):
  - turkus na płyciźnie, ciemny błękit w nurcie,
  - biała piana przy brzegu, która przesuwa się razem z falą,
  - błyski słońca na falach i odbicie nieba, mocniejsze, gdy patrzy się pod małym kątem.
- **Woda zachowuje się naturalnie** (decyzja gracza):
  - rzeki płyną szybciej w wąskich miejscach i w głębokim nurcie, wolniej przy brzegu,
  - potoki płyną tym szybciej, im stromiej, a na stromych odcinkach pienią się jak bystrza,
  - przy brzegu woda rytmicznie podchodzi i się cofa (co ok. 4 s),
  - oczka na bagnach stoją, marszczy je tylko wiatr.
- **Góry są bardziej realistyczne** (decyzja gracza):
  - kształt: nowy szum „wieloskalowych grzbietów” (`Noise.RidgedMulti`, `MapGenerator.MountainDetail`) daje ostre granie, żebra i żleby,
  - kolory zależą od nachylenia i wysokości: skała w poziomych warstwach, ciemniejsze urwiska, jasne piargi pod ścianami, hale (trawa) na łagodnych zboczach i śnieg od ok. 90 m, który nie trzyma się stromych ścian.
  Średnia wysokość gór się nie zmieniła; góry zajmują nadal ok. 10–14% mapy.
- **Bagna są bardziej realistyczne** (decyzja gracza):
  - oczka mają nieregularne kształty: większe rozlewiska i drobne kałuże,
  - ziemia to mozaika mchu, trzciny i ciemnego torfu,
  - przy wodzie i na trzcinowiskach rosną kępy trzciny,
  - na bagnach rosną tylko rzadkie drzewa liściaste.
- **Drzewa iglaste i liściaste** (decyzja gracza: proste bryły):
  - iglaste (świerk): trzy stożki igliwia na pniu, ciemna zieleń,
  - liściaste: wyższy pień i nieregularna, kanciasta korona, jaśniejsza zieleń.
  W dolinach i przy wodzie przeważają liściaste, wyżej iglaste, a drzewostany tworzą płaty po kilkaset metrów. Rodzaj drzewa zapisuje symulacja (`TreeData.Kind`), bo przyda się później.
- Łąki i wzgórza mają plamy świeższej i suchszej trawy, a na stromych zboczach prześwituje ziemia. Dno rzek to piasek i żwir na płyciźnie, muł w nurcie.

### Gdzie i co można zmienić
- Wygląd wody (kolory, piana, fale przy brzegu, błyski, odbicie nieba): materiał `Assets/Materials/Water.mat`.
- Szybkość nurtu, od jakiej stromizny potok się pieni, ile piany przy brzegu: stałe na górze `View/WaterView.cs`.
- Rzeźba gór: `MapGenerator.MountainDetail`.
- Kolory skały, śniegu, hal, bagien: `MapView.GroundColor` i funkcje obok.
- Gdzie rosną iglaste, a gdzie liściaste: `MapGenerator.ChooseTreeKind`.
- Kształty i kolory drzew i trzciny: `View/VegetationView.cs`.

### Liczby
- Na mapie rośnie ok. 45–60 tys. drzew. W edytorze nadal ok. 50 klatek na sekundę.
- 11 testów przechodzi.

## 2026-12-06 · Woda tam, gdzie naturalnie by była

**Prośba gracza:** woda ma się pojawiać inteligentnie (nie bagno w połowie góry), a potoki płynące z gór nie mają być samą pianą.

**Co zrobiłem:**
- **Bagna przy rzekach** są tylko na płaskim dnie doliny, do ok. 3 m nad wodą. Wcześniej mogły wejść do ok. 30 m nad rzekę, na zbocza doliny. To samo w okolicy za brzegiem mapy.
- **Bagna w zagłębieniach.** Potok, który kończy się w dołku, tworzy bagno tylko w niskim (do ok. 24 m nad rzeką) i płaskim terenie. Bagno wypełnia wtedy tylko najniższe miejsca dołka (do ok. 1,5 m nad dnem), a nie równe koło wchodzące na zbocza.
- **Dołki na zboczach.** Potok nie kończy się już w byle dołku na górze. Woda „wypełnia” dołek i przelewa się przez najniższe miejsce na jego brzegu, a potok płynie dalej wąskim korytem w dół (szukanie przelewu: zalewanie od najniższych pól).
- **Oczka wody** na bagnie powstają tylko na płaskim gruncie, więc nie ma wody na pochyłości.
- **Potoki z gór.** Były białe z dwóch powodów:
  - bystrze liczyło się ze spadku terenu wokół potoku, więc strome brzegi koryta też dawały pianę; teraz liczy się tylko spadek wzdłuż koryta;
  - wzór piany pokrywał pianą prawie całą płytką wodę; teraz siła piany mówi, jaką część powierzchni piana zakrywa, więc przy małej sile to pojedyncze strzępy.
  Bystrza zaczynają się od spadku 0,3 m/m i nawet najsilniejsze są tylko częściowo białe.
- Nowy test: bagna na trzech mapach leżą nisko (najwyżej ok. 27 m nad rzeką).

**Sprawdzone:** 14 testów przechodzi. Na pięciu mapach bagna leżą 3–15 m nad rzeką. Zrzuty z gry: potoki w górach są turkusowe, z białymi bystrzami tylko na progach, a bagno leży w płaskim zagłębieniu.

## 2026-12-06 · Bez potoków i bagien

**Prośba gracza:** potoki jednak nie pasują, usunąć je całkowicie; bagna mają nienaturalne kształty. W trakcie pracy: bagna też na razie usunąć całkowicie.

**Co zrobiłem:**
- **Potoki usunięte całkowicie:**
  - z generatora: wyszukiwanie drogi w dół, przelewanie się z dołków, bagienka na końcu potoku;
  - z rodzajów terenu, kosztów ruchu, kolorów ziemi i rysowania wody;
  - bystrza w shaderze wody.
- **Bagna:** najpierw przepisałem je na zwarte płaty na dnie doliny, z falistym brzegiem i wieloma rozlewiskami w środku. Gracz zdecydował jednak, żeby na razie usunąć je całkowicie, więc zniknęły:
  - z generatora i z okolicy za brzegiem mapy;
  - z rodzajów terenu i kosztów ruchu;
  - kolory bagna, trzcina, oczka wody i liściaste drzewa „na bagnach”.
- **Jedyna woda na mapie to rzeki.** Przepis mapy nie ma już liczby potoków ani ustawień bagien.
- Testy dotyczące bagien usunięte.

**Sprawdzone:** 11 testów przechodzi. Zrzut z gry: dolina z rzeką, łąki, lasy i góry, bez potoków i bagien.

**Do przemyślenia później:** potoki i bagna mogą wrócić w nowej formie, gdy gracz zdecyduje, jak mają wyglądać.

## 2026-12-06 · Teren jak z prawdziwego świata, trawa, krzaki, szybsze rysowanie

**Prośba gracza:** teren ma wyglądać bardziej jak z prawdziwego świata; dodać trawę i krzaki; ogólnie wszystko zoptymalizować.

**Co zrobiłem:**
- **Szybsze rysowanie roślin.** Drzewa nie są już osobnymi obiektami. Rysuję je hurtowo (tysiące naraz), tylko te w polu widzenia kamery, a z daleka w uproszczonej postaci (trzy poziomy szczegółów). Cień rzucają tylko drzewa blisko kamery.
- **Krzaki:** liściaste i jałowce. Rosną na skraju i w prześwitach lasu, w kępach na łąkach, rzadko pojedynczo i nisko w górach. Nie rosną w wodzie, na szczytach i na stromiznach.
- **Nowy shader ziemi:**
  - z daleka kolory płatów terenu jak dotąd;
  - z bliska drobne tekstury pięciu rodzajów ziemi: trawa, ziemia, skała, śnieg, żwir. Mapa mówi, gdzie który rodzaj leży, a na granicach mieszają się według faktury (np. kamienie wystają z trawy);
  - skała na stromych ścianach jest rzutowana z trzech stron, więc się nie rozciąga;
  - tekstury są liczone przy starcie gry z szumów, bez plików graficznych.
- **Trawa:** pojedyncze źdźbła w kępach, poruszane falami wiatru. Rysuje ją w całości karta graficzna, w dwóch pierścieniach wokół kamery (gęsto blisko, rzadziej dalej, do ok. 140 m), bez obiektów w pamięci. Gęsta na łąkach, rzadka w lesie i na halach, z gołymi plamami i kępami wyższej trawy. Kolor bierze z ziemi pod spodem.
- **Światło i obraz:**
  - cienie sięgają 280 m od kamery (wcześniej 50 m);
  - obróbka obrazu jak w aparacie: filmowe tony (ACES), trochę kontrastu, lekka poświata jasnych miejsc i przyciemnienie rogów;
  - wygładzanie krawędzi SMAA.
- Krzaki trochę jaśniejsze, a tekstura skały to duże bloki z cienkimi szczelinami (pierwsza wersja wyglądała jak bruk).

**Problem po drodze:** ziemia z nowym shaderem wyszła prawie czarna. Przyczyna: przy terenie rysowanym w ten sposób Unity nie podaje shaderowi pełnych danych o słońcu. Shader liczy teraz światło sam, tak jak trawa.

**Sprawdzone:**
- 11 testów przechodzi.
- Zrzuty z gry z kilku odległości: trawa z bliska, łąki i las z góry, skała i śnieg w górach.
- Pomiar z bliska nad łąką: ok. 8 ms na klatkę (wcześniej ok. 20 ms), ok. 500 wywołań rysowania (wcześniej ponad 3000).

**Do przemyślenia później:** generowanie mapy nadal trwa kilka sekund; można je przyspieszyć, gdy zacznie przeszkadzać.

## 2026-12-07 · Drzewa do 1 km za granicą, równiejszy teren, prawdziwe rzeki i góry

**Prośba gracza:** za granicą mapy mają być widoczne drzewa do 1 km; teren trochę równiejszy; realistyczne tworzenie rzek i gór.

**Co zrobiłem:**
- **Drzewa za granicą** rysują się teraz do 1 km od mapy (wcześniej 300 m).
- **Równiejszy teren:** niższe i łagodniejsze wzgórza oraz mniej grzbietów w środku mapy. Łąki zajmują teraz ok. 64–77% mapy.
- **Rzeki jak prawdziwe:**
  - dwa poziomy krętości: dolina wije się dużymi łukami, a koryto meandruje w dolinie. Meandry liczę jak w naturze („krzywa sinusowa kierunku” z poprawką Kinoshity), więc pętle są zaokrąglone i skośne, a nie jak fala. Długość meandra to ok. 11 szerokości rzeki, a siła meandrów zmienia się wzdłuż biegu (proste odcinki i wielkie zakola);
  - rzeka poszerza się z biegiem i za ujściem dopływu;
  - lustro wody opada z biegiem: główna rzeka o 8 m na mapie, dopływ wpada na poziomie rzeki głównej, a za brzegiem mapy rzeki dalej opadają;
  - w zakolu nurt jest głęboki przy zewnętrznym brzegu, a od wewnątrz jest płycizna;
  - okolica za brzegiem używa tego samego kształtu rzek i tego samego poziomu wody.
- **Góry rzeźbione przez wodę:** symulacja tysięcy kropel deszczu, które spływają po zboczach, żłobią żleby i odkładają materiał u podnóży. Działa tylko w górach (wzgórz nie żłobi) i zanika przy brzegu mapy. Same góry mają łagodniejszy, bardziej zaokrąglony kształt zamiast igieł.
- **Szybciej:** wysokości liczę co 2 m i rozkładam płynnie, erozję na siatce co 4 m, a rzeźbienie koryt sprawdza tylko pobliskie odcinki rzeki. Generowanie trwa ok. 3–4 s, mimo dużo większej roboty.
- **Zmiana mapy:** stara mapa jest od razu ukrywana, zanim Unity ją usunie, więc przez chwilę nie nakładają się dwie mapy.

**Problemy po drodze:**
- Erozja żłobiła proste bruzdy na wzgórzach. Teraz krople startują tylko w górach, a nisko prawie nie żłobią.
- Pierwsze meandry były zbyt regularne, jak wąż. Dodałem zmienną siłę i skos pętli.
- Na jednym zrzucie widać było obok rzeki drugą, ciemną „rzekę”. To była stara mapa, która jeszcze nie zniknęła (patrz „Zmiana mapy” wyżej).

**Sprawdzone:**
- 11 testów przechodzi.
- Wszystkie sprawdzane mapy przechodzą sprawdzenie grywalności.
- Woda rzeki nie ma przerw.
- Zrzuty z gry: meandrująca rzeka, góry, okolica z drzewami do 1 km.

**Do przemyślenia później:** żleby w górach mogłyby być wyraźniejsze, jeśli gracz będzie chciał bardziej poszarpanych gór.

## 2026-12-07 · Sześć rodzajów ziemi i łęg nadrzeczny

**Prośba gracza** (ustalona w innym czacie na szkicu 2D i przekazana tutaj):
- zamiast jednej „łąki” sześć rodzajów ziemi rozpoznawalnych po kolorze podłoża: żyzna łąka, mokra łąka, sucha murawa, wrzosowisko, hala górska i piarg;
- w lasach nowy wygląd: łęg nadrzeczny (wierzby, olchy) wzdłuż rzek;
- rośliny na terenach otwartych gracz opisze osobno, więc ich nie dodawałem.

**Co zrobiłem:**
- **Rodzaj ziemi w symulacji:** każda komórka mapy ma zapisany rodzaj ziemi. Wynika z wysokości, nachylenia i odległości od wody, plus łagodnej plamy szumu. Kolejność sprawdzania jest jak w szkicu: piarg, hala, mokra łąka, wrzosowisko, sucha murawa, a reszta to żyzna łąka. W górach dochodzą skała i śnieg, w rzece dno.
- **Odległość od wody** liczę dla całej mapy na kratkach 4 m (szybka metoda dwóch przejść). W okolicy za granicą liczę ją od rzek okolicy, więc rodzaje ziemi zgadzają się na brzegu mapy.
- **Kolory:** każdy rodzaj ma własny odcień, stonowany do obecnego oświetlenia, ale wyraźnie inny:
  - wrzosowisko jest brązowo-oliwkowe z plamkami fioletu;
  - sucha murawa jest słomkowa;
  - piarg jest beżowoszary, cieplejszy niż skała.
- Wrzosowisko nie zmienia koloru z porą roku. Granice między rodzajami są lekko rozmyte (ok. 2 m), żeby nie było ostrych linii.
- **Las** rośnie tylko na żyznej łące, mokrej łące i suchej murawie, a na halach zostały rzadkie drzewa u stóp gór. Na piargu, wrzosowisku, skale i w śniegu lasu nie ma.
- **Łęg nadrzeczny:** nowy rodzaj drzewa w symulacji. Na mokrej łące rosną pasy wierzb (niskie, szerokie, srebrzystozielone) i olch (smukłe, ciemne). Różnią się tylko wyglądem.
- Dokument projektu: tabela rodzajów ziemi i wiersz „Las” (trzy wyglądy drzew). Z lasu przeniosłem tylko wygląd, bez żadnej mechaniki (korekta gracza: bez drewna, zwierzyny, leśniczego i odrastania).

**Problem po drodze:** w okolicy za granicą śnieg wyszedł w kanciastych blokach, bo kolor zmieniał się skokowo na rzadkiej siatce. W górach skałę i śnieg nakładam teraz płynnie według nachylenia i wysokości.

**Sprawdzone:**
- 12 testów przechodzi, w tym nowy test rodzajów ziemi: żyzna łąka jest najczęstsza z łąk, las nie rośnie na piargu ani wrzosowisku, a łęg rośnie tylko na mokrej łące.
- Na 4 mapach:
  - żyzna łąka 31–43%, mokra łąka 3–5%, sucha murawa 17–23%, wrzosowisko 21–26%, hala 6–11%, piarg 1–4%;
  - generowanie nadal trwa ok. 3,5 s.
- Zrzuty z gry z góry i z bliska.

**Do przemyślenia później:** proporcje rodzajów ziemi można łatwo przestawić (progi w `Ground.cs`), gdy gracz obejrzy je w grze.

## 2026-12-07 · Bez pionowych ścian; rodzaje ziemi cofnięte

**Prośba gracza:** na mapie (ziarno 475646) pojawiła się pionowa ściana terenu, ma jej nie być. Rodzaje ziemi mają zniknąć, ma być tak jak przed zmianą.

**Co zrobiłem:**
- **Pionowe ściany:** przyczyną był sposób liczenia doliny rzeki. Szerokość doliny zależy od „łagodności brzegu”, a tę brałem z najbliższego punktu rzeki. Przy meandrach najbliższy punkt potrafi nagle przeskoczyć na sąsiednią pętlę, więc dolina zmieniała szerokość w jednej komórce i teren spadał ścianą (na tej mapie aż o 37 m). Teraz łagodność liczę w samym miejscu terenu (zmienia się płynnie), na mapie i w okolicy za granicą.
- **Rodzaje ziemi cofnięte:** kolory ziemi i las są jak przed zmianą; w symulacji nie ma już rodzaju ziemi.
- **Łęg nadrzeczny został** (zatwierdzony przez gracza jako wygląd lasu): wąski pas wierzb i olch wzdłuż rzek, nisko nad wodą, liczony teraz od odległości od wody zamiast od „mokrej łąki”.

**Sprawdzone:**
- 14 testów przechodzi. Nowe testy: brak uskoków ponad 5 m na lądzie (mapy 475646 i 777) i łęg tylko blisko rzeki.
- Na 4 mapach:
  - największy skok wysokości między sąsiednimi komórkami lądu to ok. 3 m (strome zbocza), wcześniej 37 m;
  - pionowych uskoków na lądzie nie ma, zostało tylko kilka drobnych skoków na dnie rzeki pod wodą.
- Zrzut z gry w miejscu dawnej ściany: zbocze schodzi łagodnie do doliny.

## 2026-12-07 · Rodzaje ziemi wracają, w odcieniach zieleni

**Prośba gracza** (paleta ustalona w drugim czacie na szkicu 2D, przywrócenie zatwierdzone tutaj):
- przywrócić sześć rodzajów ziemi;
- rodzaje mają się różnić tylko delikatnym odcieniem zieleni, o podobnej jasności;
- bez żółci, brązu, beżu i kolorowych plamek.

**Co zrobiłem:**
- **Rodzaje ziemi wróciły** dokładnie z dawnymi zasadami. Wróciły też zapis w symulacji, las tylko na żyznej łące, mokrej łące i suchej murawie oraz łęg na mokrej łące.
- **Poprawka pionowych ścian została** (łagodność brzegu doliny liczona w miejscu terenu).
- **Nowa paleta:** wszystkie rodzaje to zielenie o podobnej jasności, stonowane do oświetlenia w grze:
  - żyzna łąka: zwykła zieleń;
  - mokra łąka: chłodniejsza i ciemniejsza;
  - sucha murawa: cieplejsza, żółtawa;
  - wrzosowisko: oliwkowe (bez fioletowych plamek i bez gołej ziemi);
  - hala: odrobinę jaśniejsza;
  - piarg: szarozielony, z trawą między kamieniami.
- Skała, śnieg i dno rzeki bez zmian.
- Dokument projektu: tabela rodzajów ziemi wróciła z opisami odcieni zieleni.

**Sprawdzone:**
- 14 testów przechodzi, w tym test rodzajów ziemi i test braku pionowych ścian.
- Zrzuty z gry: z daleka spójna zieleń z łagodnymi zmianami odcienia. Z bliska wrzosowisko jest oliwkowe, a nie brunatne (po jednej poprawce odcienia).

## 2026-12-07 · Mokradła, bez gór na brzegu, góry na każdej mapie

**Prośba gracza:**
- z drugiego czatu: mokradła, czyli starorzecza i olsy, tylko jako wygląd (woda i drzewa);
- tutaj: usunąć długą górę na granicy mapy i poprawić ilość gór na mapie.

**Co zrobiłem:**
- **Starorzecza:**
  - półksiężyc ciemnej, spokojnej wody obok rzeki, tylko w płaskim, szerokim odcinku doliny;
  - leży na polanie: tuż przy wodzie bez drzew, dalej rzadki pas wierzb i olch;
  - brzeg łagodny, z błotnistym pasem.
- **Olsy:**
  - nieregularny płat gęstych olch (25–65 m promienia) w wilgotnym, płaskim miejscu przy rzece albo na skraju lasu;
  - między olchami płaty płytkiej, ciemnej wody; przy wodzie olchy są rzadsze, żeby jej nie zakryły;
  - na skraju ols przechodzi w zwykły las.
- **Wspólne dla mokradeł:**
  - w każdej grze 0–3 starorzeczy i 0–3 olsów (propozycja);
  - woda stojąca to osobna warstwa; teren zostaje łąką, więc koszty ruchu się nie zmieniają;
  - woda stojąca ma w wodzie własny wygląd: ciemniejsza, mętna, brunatnozielona, gładsza, bez piany, mocniej odbija niebo.
- **Bez gór na brzegu mapy.** Usunąłem góry wzdłuż brzegów (stąd długi grzbiet na granicy). Losowania zostały, żeby reszta mapy dla danego ziarna wyglądała tak samo.
- **Góry na każdej mapie.** Pomiar na 40 mapach pokazał, że 7 z nich nie miało żadnej góry, mimo że przepis zamawiał pasma. Przyczyny:
  - erozja ścinała granie o ok. 60 m, czyli prawie do progu gór (70 m);
  - słabsze pasma od początku miały grań tylko 64–79 m;
  - nakładające się pasma sumowały wysokość i dawały podwójnie wysokie szczyty.
- **Jak to naprawiłem:**
  - erozja żłobi najwyżej ok. 18 m;
  - pasma mają większą siłę (0,8–1);
  - pasm jest 1–2 zamiast 1–3;
  - pasma i masywy są trochę szersze;
  - nakładające się góry biorą wyższą wysokość zamiast sumy.
- **Bez urwisk nad rzeką.** Wyższe góry odsłoniły strome zbocza dolin (ok. 60°) tam, gdzie rzeka płynie pod górą. Zbocze doliny poszerza się teraz z wysokością terenu, do ok. 30°.
- Przy okazji poprawiłem rzadki błąd, w którym drzewo przy samym brzegu mapy mogło wypaść poza nią.

**Sprawdzone:**
- 20 testów przechodzi. Nowe testy:
  - mokradła to tylko wygląd: woda stojąca leży tylko na łące w obrębie mokradła, a liczby mieszczą się w 0–3;
  - góry w rozsądnej ilości (0,3–15% mapy) i nie ciągną się wzdłuż brzegu.
- Pomiar na 40 mapach: każda ma 1–3 grupy gór, razem średnio ok. 3,5% mapy (najwięcej ok. 9%), szczyty ok. 100–170 m.
- Zrzuty z gry:
  - mapa 461266 nie ma już grzbietu na granicy;
  - zbocze pod górą schodzi do rzeki łagodnie, wcześniej było urwiskiem;
  - starorzecze to ciemny półksiężyc na polanie obok rzeki, a w olsie między olchami widać płaty wody.

## 2026-12-07 · Jeziora, stawy i wodospady

**Prośba gracza** (ustalona w drugim czacie):
- jeziora w dolinach i małe stawy, tylko wygląd (woda i drzewa), bez przeszkód;
- wodospad, losowo i tylko wygląd, bez sztucznych progów i bez kaskad.

**Co zrobiłem:**
- **Jezioro w dolinie:**
  - 0–1 na mapę, ok. 200–450 m, z zatoczkami;
  - leży w szerokiej dolinie tuż przy rzece, a jego woda łączy się z rzeką, więc rzeka do niego wpływa;
  - brzeg schodzi łagodnie na ok. 1/3 promienia, wokół łąka i kępy łęgu;
  - woda spokojna, jaśniejsza i mniej mętna niż w mokradłach.
- **Mały staw:**
  - 0–4 na mapę, kilkadziesiąt metrów, w płaskim miejscu na łące albo w lesie;
  - ciemna, spokojna woda, drzewa po brzegach; tuż przy wodzie jest wolne miejsce, żeby korony jej nie zakryły.
- **Jeziora i stawy to tylko wygląd:** teren pod nimi zostaje łąką, koszty ruchu się nie zmieniają.
- **Wodospad:**
  - 0–2 na mapę, losowo, tylko tam, gdzie teren wzdłuż rzeki naturalnie mocno opada (co najmniej 14 m na 120 m);
  - próg ma 4–14 m (ok. 1/3 spadku terenu); rzeka powyżej płynie o tyle wyżej;
  - próg wybieram tylko tam, gdzie teren powyżej jest dość wysoki, a rzeka nie zawraca za linię progu, żeby nigdzie nie płynęła po nasypie;
  - wygląd: biała, spieniona woda na progu (shader zamienia bardzo szybki nurt w pianę), głębszy kocioł ze wzburzoną wodą, lekka mgiełka z cząsteczek, skały po bokach bez drzew;
  - ostry jest tylko sam próg w korycie: dalej od rzeki teren schodzi łagodnie.
- **Dwa błędy złapane po drodze:**
  - Pierwsza wersja robiła prostą ścianę przez całą dolinę. Ściana zniknęła, gdy zacząłem liczyć poziom doliny przy progu z położenia względem linii progu, a nie z najbliższego punktu rzeki.
  - Ten najbliższy punkt przeskakuje między pętlami rzeki nad i pod progiem, przez co powstawały uskoki do 11 m daleko od wodospadu. To naprawia ta sama zmiana.

**Sprawdzone:**
- 21 testów przechodzi. Nowy test sprawdza, że wodospadów jest 0–2, próg ma 4–14 m, pod progiem płynie rzeka, a są mapy z wodospadem i bez niego. Test mokradeł obejmuje jeziora i stawy. Test pionowych ścian pomija 50 m wokół wodospadu, bo próg skalny jest stromy z założenia.
- Pomiar na 40 mapach:
  - wodospady na 9 mapach, razem 10;
  - poza otoczeniem wodospadu największy skok wysokości na lądzie to ok. 3–4 m na metr;
  - jezioro na ok. 1 na 3 mapy.
- Zrzuty z gry: jezioro z zatoczkami przy rzece, staw na łące, wodospad z bliska (biała woda, skały, kocioł, mgiełka) i z góry (bez ściany przez dolinę).
- Uwaga: mgiełka używa shadera cząsteczek URP, szukanego po nazwie. W edytorze działa. W zbudowanej grze trzeba będzie dodać ten shader do zawsze dołączanych, inaczej mgiełki nie będzie (wodospad pozostanie).

## 2026-12-07 · Równe lustro wody, gładsze brody

**Co zrobiłem:**
- **Schodki wody przy łączeniu rzek (mapa 177356):**
  - Przyczyna: dopływ miał poziom wody liczony od punktu ujścia, ale meandrując dotykał rzeki głównej już wcześniej, wyżej w jej biegu, gdzie woda stoi wyżej. Na wspólnych komórkach brany był poziom tej rzeki, która była tam głębsza, więc lustro było mozaiką z dwóch poziomów (do 1,2 m różnicy).
  - Teraz w każdym miejscu, gdzie koryto rzeki dotyka koryta wcześniejszej, rzeka przejmuje jej lustro, a pomiędzy tymi miejscami poziom zmienia się płynnie. Na wspólnych komórkach lustro zostaje z rzeki, która była tam pierwsza.
  - Wodospad nie powstaje w miejscu styku z inną rzeką.
- **Jezioro przy rzece:** lustro jeziora przechodzi płynnie w lustro rzeki na 40 m od koryta (rzeka opada, jezioro jest płaskie, więc na styku był mały schodek).
- **Brody (mapa 252717, zrzut gracza):**
  - Przyczyna: bród był robiony przez zmniejszenie głębokości całego koryta do 1/5. Prawie cały bród miał przez to 20–40 cm wody, a shader rysuje pianę przy brzegu tam, gdzie wody jest mniej niż 35 cm. Piana wychodziła na środek rzeki w białe plamki, a brzeg był poszarpany.
  - Teraz bród ma płaskie dno z ok. 1 m wody na prawie całej szerokości. Przy brzegach jest jak wszędzie. Nadal da się go przejść (płycizna).
  - Shader nie wygasza już wody po wierzchołkach siatki co 2 m. Brzeg wyznacza tylko przecięcie lustra z terenem.

**Sprawdzone:**
- Pomiar na 11 mapach (177356, 475646, 252717, 1, 777, 12345, 23770 i inne): 0 skoków lustra większych niż 0,4 m między sąsiednimi komórkami wody, poza 50 m od wodospadów. Wcześniej na 177356 było 178 takich miejsc. Wszystkie mapy przechodzą walidację.
- 21 testów przechodzi.
- Zrzut brodu na 252717 po zmianie dna: mniej piany na środku, ale przy wewnętrznym brzegu zakola zostały jeszcze strzępy piany.

**Nie sprawdzone / otwarte:**
- Edytor Unity zamknął się w trakcie, więc nie ma zrzutu po zmianie shadera. Lustro wody liczone z danych jest gładkie, ale wygląd trzeba obejrzeć w grze.
- Ząbkowany brzeg widziany z góry może też pochodzić z upraszczania siatki terenu przez Unity (heightmapPixelError = 3). Przy prawie płaskim brzegu kilka centymetrów błędu przesuwa linię wody o metry. Jeszcze tego nie zmieniłem.

## 2026-12-07 · Różne kształty mokradeł

**Co zrobiłem (prośba gracza: mokradła mają mieć różne kształty, nie tylko półksiężyc):**
- **Starorzecze** to teraz losowa krzywa dawnego koryta, a nie łuk okręgu:
  - kierunek koryta jest sumą łuku i fali, więc z ziarna wychodzi płynnie wszystko od prawie prostego pasa, przez półksiężyc i haczyk, po wydłużone S;
  - długość 70–240 m, szerokość zmienia się wzdłuż oczka, końce są ostrzejsze albo tępsze;
  - brzeg jest poszarpany szumem o losowej sile i skali;
  - ok. 30% starorzeczy jest częściowo zarośniętych i rozpada się na łańcuch 2–4 oczek różnej długości;
  - część pojedynczych oczek ma małą wysepkę (koryto jest tam szersze).
- **Ols** to wydłużona (1,4–3 razy), czasem wygięta elipsa w losowym kierunku, z poszarpanym skrajem. Woda między olchami jest w kilku skalach: oczka o losowej wielkości, w co drugim olsie rozgałęzione odnogi wychodzące od oczek, do tego drobne kałuże.
- Liczba (0–3 każdego rodzaju), położenie i rośliny bez zmian, wciąż tylko wygląd.
- Przed policzeniem całego kształtu sprawdzam szybko miejsce wzdłuż dawnego koryta, żeby nieudane próby nie spowalniały generatora.

**Sprawdzone:**
- Nowy test: woda stojąca na mokradłach i w stawach ma płaską taflę, bez schodków (4 mapy). Razem 25 testów, wszystkie przechodzą.
- Podgląd z góry 14 mokradeł z map 1–8: półksiężyce różnej grubości, haczyki, S, łańcuchy oczek, wysepka, olsy różnej wielkości. Żadne dwa nie są takie same.
- Zrzuty z gry: łańcuch trzech oczek, oczko z wysepką, ols z płatami wody różnej wielkości.
- Czas generowania się nie zmienił (ok. 4–5 s). Mapa 5 trwa ok. 10 s, bo generator robi ją dwa razy, niezależnie od mokradeł.

## 2026-12-07 · Biom bagien

**Co zrobiłem (prośba gracza: „żeby pojawiał się stricte biom bagien”):**
- Nowy rodzaj mokradła: **biom bagien**, czyli cały obszar, który jest bagnem.
  - 0–1 na mapę; w próbie 20 map bagno było na 6.
  - Wielkość 300–600 m. Kształt to wydłużona, czasem wygięta elipsa z granicą poszarpaną w dwóch skalach (duże zatoki i drobne wcięcia).
- **Gdzie:** w 70% prób w szerokiej, łagodnej dolinie przy rzece (wydłużone wzdłuż niej), w pozostałych w zagłębieniu gdzieś na mapie. Bagno odpada, gdy w obszarze są góry, inne mokradła albo wodospad, gdy więcej niż 15% środka to wzgórza albo gdy 10% środka leży ponad 6 m nad najniższym miejscem.
- **Wygląd w środku:**
  - Teren schodzi do jednego płaskiego lustra.
  - Woda leży tam, gdzie wskazuje mozaika z szumu w dwóch skalach (duże rozlewiska i drobne oczka), a między nimi są niskie kępy.
  - Na kępach rosną płaty olch i wierzb, nie zwarty las.
  - Podłoże to mokra łąka.
- **Granica:** przez ok. 1/3 promienia teren, woda i drzewa przechodzą łagodnie w to, co było wokół: łąkę, łęg albo las.
- Woda bagna nie dochodzi do samej rzeki (zostaje pas 10–20 m), bo lustro bagna jest płaskie, a rzeka opada.
- Bagno powstaje przed starorzeczami i olsami, więc one go omijają.

**Sprawdzone:**
- Nowy test: bagno jest na części map, ale nie na wszystkich; ma 300–600 m, a w środku woda zajmuje 15–80%. Test płaskiej tafli obejmuje bagno. Razem 26 testów, wszystkie przechodzą.
- Na 20 mapach nie ma żadnego schodka wody między bagnem a rzeką.
- Zrzuty z gry (mapy 2 i 3): mozaika oczek i rozlewisk wokół meandrów rzeki, kępy olch i wierzb.
- Na mapie 2 bagno objęło najpierw wodospad. Dodałem warunek, który trzyma bagno z dala od wodospadów.

## 2026-12-07 · Rzeki nie przechodzą przez siebie

**Co było nie tak (zrzut gracza):**
- Rzeka, która nie jest dopływem, płynęła od brzegu do brzegu mapy i potrafiła przeciąć inną rzekę na wylot (krzyżówka dwóch koryt).
- Dopływ też mógł przejść przez rzekę główną, zanim doszedł do miejsca ujścia.
- Duże pętle meandrów czasem dotykały sąsiedniej pętli tej samej rzeki. Koryto rozwidlało się wtedy wokół wyspy.

**Co zrobiłem:**
- Rzeka kończy się tam, gdzie pierwszy raz dotyka wcześniejszej rzeki: wpada do niej (ujście sięga do nurtu tamtej rzeki). Dalszy bieg znika, a za mapą rzeka nie płynie dalej, bo jest teraz dopływem.
- Jeśli koryto dotyka samo siebie (dwa miejsca daleko od siebie wzdłuż biegu, a bliżej niż dwie szerokości koryta i ok. 15 m brzegu na mapie), meandry tej rzeki są łagodniejsze, aż przestaną się stykać (najwyżej 8 prób, za każdym razem o 15% mniej).

**Sprawdzone:**
- 30 map, 19 z nich z więcej niż jedną rzeką: żadna rzeka nie przechodzi przez inną, każda styka się z wcześniejszą tylko w jednym miejscu (w ujściu). Wszystkie mapy przechodzą sprawdzenie grywalności.
- Na 1 z tych map zostało miejsce, gdzie pętle są bliżej niż w moim pomiarze (mierzę z największą szerokością rzeki, ostrzej niż generator). Nie sprawdziłem tego miejsca na zrzucie.
- 26 testów przechodzi.
- Zrzut z gry (mapa 4): dopływ wpada do rzeki głównej i się kończy.

## 2026-12-08 · Ujście dopływów pod ostrym kątem i kolor wody przy jeziorze

**Co było nie tak (zrzuty gracza):**
- Dopływ wpadał do rzeki prostopadle (ujście w kształcie litery T). W naturze dopływ skręca z nurtem i wpada pod ostrym kątem.
- Tam, gdzie rzeka wpływa do jeziora, kolor wody zmieniał się nagle na granicy: jasna rzeka obok ciemnego jeziora.

**Co zrobiłem:**
- Ostatni odcinek dopływu jest budowany od nowa: łagodny łuk, a na końcu prosty odcinek, który wchodzi do rzeki głównej pod kątem ok. 25° z jej nurtem.
- Generator sprawdza kąt tam, gdzie brzegi naprawdę się stykają. Jeśli wychodzi za duży (np. dopływ trafia na ciasny zakręt rzeki), próbuje zacząć łuk wcześniej albo wpaść kawałek dalej w dół rzeki. Wybiera pierwszy wariant z kątem do ok. 50°, a gdy takiego nie ma, najostrzejszy.
- Woda jeziora przy ujściu rzeki ma wygląd rzeki i na ok. 50 m płynnie przechodzi w wygląd jeziora. Piana przy brzegach rzeki zanika w odległości ok. 10 m od jeziora.

**Sprawdzone:**
- 20 map: wszystkie przechodzą sprawdzenie grywalności, nie ma schodków wody. Kąty ujść wynoszą 30–51°. Wcześniej na jednej mapie (8) było 89°, teraz jest 40°.
- Zrzuty z gry: ujścia na mapach 8 i 4 (dopływ wchodzi skośnie, z nurtem) oraz wpływ rzeki do jeziora na mapie 12345 (płynne przejście koloru, bez piany przy jeziorze).
- Przy ujściu do jeziora na mapie 12345 widać mały jaśniejszy klin wody jeziora na drugim brzegu rzeki. To kształt jeziora, nie kolor. Nie poprawiałem go.
- 26 testów przechodzi.

## 2026-12-08 · Rzeka na granicy mapy i płynne połączenie rzeki z jeziorem

**Co było nie tak (zrzuty gracza, mapa 226921):**
- Rzeka urywała się na granicy mapy, a za nią był dziwny stok. Jej dalszy bieg za mapą zawracał na mapę, a tam nie ma jej koryta. Kierunek dalszego biegu był liczony z dwóch ostatnich punktów rzeki, a ostatni odcinek bywa bardzo krótki i ma przypadkowy kierunek.
- Między rzeką a jeziorem był płytki próg: brzeg jeziora przy rzece miał ok. 15 cm wody, a nurt rzeki kilka metrów. Wzdłuż jeziora widać było ciemny pas nurtu.
- Na styku rzeki i jeziora był widoczny pasek. Rzeka i jezioro miały osobne, półprzezroczyste siatki wody, które na styku nachodziły na siebie.
- Za rzeką bywał mały klin wody jeziora na drugim brzegu.

**Co zrobiłem:**
- Kierunek dalszego biegu za mapą liczę z kilku ostatnich punktów koryta. Dodatkowo dolina rzeki za mapą przez ok. 500 m łagodnie skręca prosto od mapy.
- Przy jeziorze koryto rzeki od strony jeziora schodzi do głębokości nurtu. Dno jeziora przy rzece też zaczyna się na głębokości nurtu i na ok. 40 m przechodzi w kształt jeziora. W pobliżu brodów (które muszą zostać płytkie) pogłębianie płynnie zanika.
- Woda jezior jest w tej samej siatce co woda rzek, więc na styku nie ma szwu. Kolor i nurt rzeki płynnie przechodzą w spokojną wodę jeziora.
- Jezioro nie przechodzi na drugą stronę rzeki: w pasie tuż za korytem zostaje brzeg.

**Sprawdzone:**
- 81 map (1–80 i 226921): wszystkie przechodzą sprawdzenie grywalności. Rzeka za mapą nie wraca już na mapę (zostały odchylenia 3–6 m tuż przy brzegu, mniej niż szerokość koryta).
- Profil głębokości przy ujściu na mapie 226921: rzeka 2,6 m, jezioro przy rzece 2,5 m, dalej 1,7–3,1 m, bez progu.
- Zrzuty z gry: granica mapy 226921 (rzeka płynie dalej za mapę), jeziora na mapach 226921 i 12345 (bez paska na styku i bez ostrej krawędzi dna).
- Przy szybkim przełączaniu map w jednym poleceniu na drugim zrzucie rysowały się jeszcze drzewa poprzedniej mapy (drzewa w wodzie). To błąd mojego sposobu robienia zrzutów, nie mapy. W grze tego nie sprawdzałem.
- 26 testów przechodzi.

## 2026-12-08 · Bagna i olsy także z dala od rzek

**Prośba gracza:** bagna o nieregularnych kształtach (nie starorzecza) mają się pojawiać nie tylko przy rzekach.

**Co było:** na 60 mapach z dala od rzeki leżało 1 z 21 bagien i 3 z 38 olsów. Losowanie „zagłębienia gdzieś na mapie” prawie zawsze odpadało, bo teren z dala od rzek jest pofałdowany.

**Co zrobiłem:**
- Bagno: mniej więcej w połowie gier szukamy miejsca z dala od rzek. Spośród 10 losowych miejsc na łące wybieramy to, które leży najniżej względem okolicy i jest najmniej pofałdowane. Dla takiego bagna warunki płaskości są trochę łagodniejsze (grunt i tak schodzi do jego lustra).
- Ols: co drugi ols szukamy co najmniej 300 m od wody, w zagłębieniu na łące albo na skraju lasu, z trochę łagodniejszym warunkiem płaskości.

**Sprawdzone:**
- 60 map: z dala od rzek leży 13 z 24 bagien i 18 z 54 olsów. Wszystkie mapy przechodzą sprawdzenie grywalności.
- Bagno z dala od rzeki na mapie 4: mozaika wody w niecce ok. 8 m niżej niż okolica. Na zrzucie z góry płytka, ciemna woda słabo odróżnia się od terenu (tak samo jak przy bagnach nad rzeką).
- 26 testów przechodzi.

## 2026-12-08 · Zmienna szerokość koryta

**Prośba gracza:** koryto nie ma mieć stałej szerokości, tylko naturalnie zmieniać się wzdłuż biegu.

**Co było:** rzeka poszerzała się z biegiem i miała tylko lekkie wahania szerokości (±12%).

**Co zrobiłem:** szerokość to iloczyn trzech płynnie zmiennych czynników (ograniczony do 0,65–1,4 zwykłej szerokości, żeby pętle się nie stykały):
- dłuższe szersze i węższe odcinki, co kilkaset metrów;
- drobne przewężenia i rozlewiska, co ok. 100 m;
- charakter brzegu: przy łagodnych brzegach rzeka jest szersza, w stromej dolinie węższa.

**Sprawdzone:**
- 40 map przechodzi sprawdzenie grywalności. Na mapie 2 połowa szerokości rzeki głównej zmienia się wzdłuż biegu od ok. 7 do ok. 14 m.
- Zrzut z gry (mapa 2): wąskie meandry przechodzą w wyraźnie szersze koryto.
- 26 testów przechodzi.

## 2026-12-08 · Łachy, wyspy i skarpy nad rzeką

**Prośba gracza:** żwirowe łachy na zakolach, małe wysepki z wierzbami na szerokich odcinkach, stroma ziemista skarpa na zewnątrz zakola i łagodny brzeg po drugiej stronie.

**Co zrobiłem:**
- Łacha: od wewnątrz ostrego zakola płycizna wychodzi nad wodę (0,1–0,45 m). Ziemia to nowy rodzaj „żwir” (jasny, beżowoszary), bez drzew.
- Wyspa: rzadko, na szerokich i prostych odcinkach, wydłużona, z zaokrąglonymi końcami. Wyższy środek porastają wierzby.
- Wokół łach i wysp dno łagodnie się wypłyca. Wcześniej tuż przy wyspie było 1,8 m wody i wyspa wyglądała jak dziura w rzece.
- Skarpa: na zewnątrz ostrego zakola brzeg wyrasta o ok. 2,5 m i dalej od rzeki łagodnie wraca do poziomu łąki. Przy brodach i wodospadach skarp, łach i wysp nie ma.

**Po drodze:**
- Pierwsza wersja skarpy robiła uskoki do 6,8 m daleko od wody: test „bez pionowych ścian” nie przechodził na 2 mapach.
- Przyczyna: skarpa zmieniała kształt całej doliny zależnie od najbliższego punktu rzeki, a ten przeskakuje między pętlami meandrów.
- Teraz kształt doliny zostaje jak był, a skarpa jest dodawana do terenu tylko przy brzegu.

**Sprawdzone:**
- 30 map przechodzi sprawdzenie grywalności.
- Żwiru jest 1–7 tys. m² na mapę, wysp 0–2 na mapę (40–190 m²). Na mapie 4 przy wyspie zostaje ok. 0,4 m wody, na wyspie rosną 4 drzewa, w wodzie nie stoi żadne drzewo.
- Największy uskok na lądzie wzrósł najwyżej o ok. 0,3 m względem poprzedniej wersji.
- 26 testów przechodzi.

**Zauważone, nie ruszane:** na mapie 6 w okolicy (915, 889) jest uskok 5,9 m na łące daleko od wody. Był już przed tym etapem.

## 2026-12-08 · Głazy i skałki

**Prośba gracza:** pojedyncze kamienie na łąkach, większe głazy w lesie, skałki wystające ze wzgórz.

**Co zrobiłem:**
- Nowy plik `Rocks.cs`. Kamienie są zapisane w symulacji (`MapData.Rocks`), tak jak drzewa. Na razie to tylko wygląd. Później mogą przeszkadzać w budowie i dawać kamień.
- Kamień (0,6–1,5 m): na otwartej łące i wzgórzu, rzadko. W kamienistych płatach leży gęściej, po 1–3 obok siebie.
- Głaz (1,2–2,6 m): w lesie, częściej na zboczach. Ma szary kolor z odcieniem mchu.
- Skałka: grupa 3–7 kanciastych brył po 2–6 m. Stoi na wzgórzu tam, gdzie zbocze jest stromsze albo teren wyżej niż okolica.
- Kamienie omijają wodę, mokradła, łachy i góry. Są częściowo wkopane w ziemię, żeby na zboczu nie wisiały w powietrzu.
- Widok: kanciaste bryły w dwóch–trzech wersjach (dokładna blisko, prostsza dalej). Rysujemy je tak jak drzewa, hurtowo i tylko w kadrze.

**Sprawdzone:**
- Na mapę wypada ok. 5–6 tys. kamieni, 550–1000 głazów i ok. 40–60 skałek.
- Zrzuty z gry (mapa 1):
  - skałka na zboczu wzgórza wygląda jak ostra, szara bryła wystająca z ziemi;
  - na łące kamienie są wyraźne, ale nie zasłaniają trawy.
  - Pierwsza wersja kamieni ginęła w trawie: większe kamienie, płycej wkopane.
- Nowy test „kamienie tylko na suchym lądzie”: kamienie na łące, głazy w lesie, nic w wodzie. Złapał kamienie dokładane obok siebie, które czasem lądowały już w lesie (poprawione).
- 29 testów przechodzi.

## 2026-12-08 · Samotne drzewa, kępy i polany

**Prośba gracza:** pojedyncze, rozłożyste drzewa na łąkach, małe kępy drzew i polany w lesie.

**Co zrobiłem (nowy plik `Woodland.cs`):**
- Polany: w gęstym lesie wycinamy nieregularne płaty łąki, a wokół nich zostaje pas rzadszego lasu. Polana powstaje tylko w głębi lasu. Im mniej lasu dookoła, tym trudniej o polanę, więc przy skraju lasu nie ma ostrych cięć.
- Samotne drzewa: nowy rodzaj drzewa „samotne”. Ma krótki, gruby pień i szeroką, niską koronę z kilku brył, jaśniejszą niż w lesie, bo rośnie w pełnym słońcu. Stoi na łące co najmniej ok. 14 m od lasu. Na mokrej łące zamiast niego rośnie samotna wierzba.
- Kępy: 3–7 drzew w promieniu 5–11 m. Rodzaj drzew jak w okolicznym lesie (liściaste, iglaste albo łęg).
- Drzewa na łąkach mają własny los, więc zwykły las na mapie się nie zmienia.

**Sprawdzone:**
- Na mapę wypada 40–60 samotnych drzew i 40–140 drzew w kępach (ok. 15–25 kęp).
- Zrzuty z gry (mapa 1):
  - polana w lesie liściastym to nieregularny płat łąki z krzakami i kamieniami, przy skraju drzewa rzedną;
  - samotne drzewo stoi na łące. W pierwszej wersji korona zaczynała się za wysoko, więc ją obniżyłem.
- 30 map przechodzi sprawdzenie grywalności, 29 testów przechodzi.

## 2026-12-08 · Brzozy

**Prośba gracza:** brzozy z białymi pniami na skraju lasu i na wrzosowiskach.

**Co zrobiłem:**
- Nowy rodzaj drzewa „brzoza”.
- Na skraju lasu część drzew liściastych i iglastych to brzozy: płatami od 15 do 75%. W głębi lasu rosną pojedynczo (3% liściastych). Brzozę wybiera hash położenia, więc pozostałe drzewa w lesie stoją tam, gdzie stały.
- Na wrzosowiskach brzozy rosną rzadko rozsiane, a w płatach gęściej (brzezina na wrzosowisku).
- Widok:
  - smukły biały pień z kilkoma czarnymi plamami prawie do czubka, przez lekką koronę widać pień;
  - korona z kilku małych, jasnych brył;
  - dalej od kamery bez plam, daleko prostsza bryła.
  - Bryły roślin mają teraz trzecią część na drobne znaki, czyli plamy na korze.

**Sprawdzone:**
- Na mapę wypada ok. 5–6 tys. brzóz (ok. 11% drzew): ok. 3,8–5 tys. na skraju lasu i 350–740 na wrzosowiskach.
- Zrzut z gry (mapa 1): na skraju lasu białe pnie brzóz wyraźnie odcinają się od ciemnych świerków.
- 30 map przechodzi sprawdzenie grywalności, 29 testów przechodzi.

## 2026-12-08 · Płynne łączenie rzek

**Prośba gracza:** żeby miejsca, gdzie rzeki się łączą, też przechodziły płynnie. Przy ujściu dopływu było widać ciemną, głęboką plamę.

**Przyczyna:**
- Koniec dopływu był „zaokrąglony”: jego koryto kończyło się kołem o promieniu szerokości rzeki i całe to koło miało pełną głębokość nurtu (do ok. 3 m), choć dno rzeki głównej obok było płytsze.
- Na ostatnim łuku dopływu (tym, który skręca w nurt rzeki głównej) nurt wychylał się na zewnątrz zakola, więc przy ujściu dno się „składało” i robił się dół.
- Koniec wysepki tuż przy ujściu dopływu dawał dodatkowy próg na dnie (ok. 2 m).

**Co zrobiłem:**
- Głębokość dopływu wygasa w ostatnich ok. 1,8 szerokości koryta przed jego końcem, a za końcem dopływ niczego już nie kopie. Dno przechodzi płynnie w dno rzeki głównej.
- Na ostatnich ok. 40–80 m dopływu nurt przestaje się wychylać na zakolach, a przekrój koryta jest symetryczny i liczony od odległości do osi, więc na krzywej ujścia dno się nie składa.
- Wypłycenie dna wokół wysepki zaczyna się łagodniej, bez progu na jej końcu.

**Sprawdzone:**
- Największy skok dna w promieniu 60 m od ujścia spadł do ok. 0,55–1 m na większości map (wcześniej ok. 3 m).
- Na mapie 12 jest skok ok. 1,5 m, a na mapie 17 ok. 1,9 m, ale oba leżą w korycie rzeki głównej, nie przy ujściu, i były tam już wcześniej.
- Zrzut z gry (mapa 4): dopływ wpada do rzeki bez ciemnej plamy, a kolor wody przechodzi płynnie.
- 30 map przechodzi sprawdzenie grywalności, 29 testów przechodzi.

## 2026-12-08 · Jezioro bez ściany wody

**Prośba gracza:** na mapie 231425 jezioro stało jak ściana wody ok. 10 m nad rzeką i łąką obok; takie sytuacje nie mogą się zdarzać.

**Przyczyna:**
- Jezioro dostaje płaskie lustro na poziomie rzeki w miejscu, przy którym powstaje. Przy wyborze miejsca odrzucaliśmy tylko teren za wysoki, a nigdy za niski.
- Na tej mapie jezioro powstało tuż nad wodospadem (21 m), a jego dolna część sięgała poniżej wodospadu, gdzie rzeka i łąka leżą na ok. 10–11 m. Woda „wisiała” nad nimi.
- Na próbie 60 map aż 9 z 21 jezior miało taką ścianę (od 1,6 do 10,9 m).

**Co zrobiłem:**
- Jezioro powstaje tylko przy odcinku rzeki, który na długości jeziora opada najwyżej o ok. 1,5 m, więc nie przy wodospadzie ani progu.
- Brzeg wokół jeziora musi trzymać wodę: jeśli gdzieś leży niżej niż lustro o więcej niż 0,3 m, generator szuka innego miejsca.
- Nowy test: lustro jeziora nie stoi wyżej niż ląd obok (mapy 6, 48 i 231425, które wcześniej miały ścianę).

**Sprawdzone:**
- Na 60 mapach jest teraz 15 jezior (wcześniej 21, z czego 9 złych); największa różnica między lustrem a brzegiem to ok. 0,5 m.
- Na mapie 231425 nie ma już jeziora (nie znalazło dobrego miejsca), na mapie 6 jezioro leży w innym miejscu, płasko w dolinie (zrzut z gry).
- 30 map przechodzi sprawdzenie grywalności, 32 testy przechodzą.

## 2026-12-08 · Bagno bez ściany wody

**Prośba gracza:** na mapie 217900 woda bagna stała ścianą nad trawą obok. Ma to wyglądać naturalnie i realistycznie.

**Przyczyna:**
- Bagno ma jedno płaskie lustro, liczone od niższej części jego terenu.
- Na skraju bagna grunt stopniowo wraca do pierwotnego terenu. Gdy ten teren był niżej (bagno na łagodnym zboczu), oczka sięgające skraju miały lustro nawet 5 m nad lądem tuż obok.
- Na próbie 11 bagien ścianę wyższą niż 0,3 m miało 9 (od 0,4 do 5,3 m).

**Co zrobiłem:**
- Oczka leżą tylko w środkowej części bagna, gdzie grunt jest w pełni wyrównany. Pas przejścia na skraju to mokra łąka bez wody stojącej.
- Suchy grunt w części z oczkami nie leży niżej niż lustro. Na zboczu tworzy to niski wał na skraju wody, najwyżej ok. pół metra.
- Zabezpieczenie: oczko, które mimo to styka się z niższym lądem albo z rzeką, spływa całe, jak prawdziwa woda. Zostaje po nim płytkie, suche zagłębienie.
- Test sprawdzający, że lustro nie stoi wyżej niż ląd obok, obejmuje teraz też bagna (mapy 217900, 4 i 7).

**Sprawdzone:**
- Na 11 bagnach nie ma żadnej ściany wody. Wody jest prawie tyle samo co wcześniej (np. mapa 217900: 83 tys. komórek wody, wcześniej 84 tys.).
- Pierwsza wersja samo spływanie, bez wyrównania gruntu, osuszała całe bagna na zboczu, np. na mapie 4 zostawało 0,3% wody. Dlatego zostało tylko jako zabezpieczenie.
- Zrzut z gry (mapa 217900): płaskie oczka między kępami olch, bez ścian.
- 30 map przechodzi sprawdzenie grywalności, 35 testów przechodzi.

## 2026-12-08 · Naturalna woda i brzegi rzek

**Prośba gracza:** na mapach 234225 i 277362 woda rzeki miała fałdy, rynny i przechylone płaty, a teren przy rzekach nienaturalne kształty: wąskie garby, rowy, paski w poprzek łach i drobne wysepki. Po naprawie trzeba sprawdzić, czy nadal powstają bagna.

**Przyczyna:**
- Siatka wody przycinała wysokość wierzchołków do najniższej mokrej komórki w okolicy. Ok. 30% wierzchołków wody leżało 0,1–2,5 m pod prawdziwym lustrem. Stąd fałdy i rynny. Same dane wody były poprawne.
- Wał skarpy (ok. 2,5 m) na zewnątrz zakoli robił wąskie grzbiety i rowy wzdłuż brzegu (setki na mapę).
- Przy wierzchołkach łamanej rzeki strona koryta (lewa/prawa) liczona była źle, więc przez łachy szły paski.
- Wychylenie nurtu zmieniało się skokami między odcinkami, przez co na dnie robiły się poprzeczne rowki.
- Wysepki powstawały z każdego drobnego szczytu szumu, także 1×3 m.

**Co zrobiłem:**
- Wierzchołek wody bierze lustro z własnej komórki. Tylko przy suchym brzegu schodzi tuż pod teren.
- Usunąłem wał skarpy. Zakole jest strome tylko pod wodą (zmiana wcześniejszej decyzji, na prośbę gracza).
- Strona koryta przy wierzchołku jest liczona względem stycznej.
- Wychylenie nurtu jest uśrednione wzdłuż rzeki, na ok. 2 szerokości koryta.
- Wysepka powstaje tylko tam, gdzie szum wyraźnie szczytuje.
- Nowe testy:
  - brak rowków na dnie (mapy 234225, 277362, 23758);
  - brak wąskich garbów przy rzece (mapy 234225, 277362).

**Sprawdzone:**

| Mapa | Rowki na dnie (było → jest) | Garby przy rzece (było → jest) |
|---|---|---|
| 234225 | 13 → 1 | 370 → 3 |
| 277362 | 40 → 0 | 594 → 1 |
| 23758 | 59 → 2 | 685 → 69 |
| 31677 | 27 → 12 | 333 → 8 |

- Największy uskok brzegu spadł, np. na 277362 z 3,6 do 1,5 m.
- Zrzut z gry (mapa 277362): płaskie, gładkie lustro, naturalne brzegi i żwirowa łacha.
- Skan losowych map przerwany na prośbę gracza po 13 mapach:
  - bagno ma 9 z 13, więc bagna nadal powstają;
  - żadne jezioro ani oczko nie stoi wyżej niż ląd obok o więcej niż 0,65 m;
  - zostało kilka słabszych miejsc: mapa 713655 ma 31 rowków na dnie, mapa 86346 ma 35 garbów przy rzece i uskok wody 1,6 m.
- 40 testów przechodzi.

## 2026-12-09 · Rzeki bez nienaturalnych skrętów, jeziora także osobno

**Prośba gracza:** rzeki robiły nienaturalne skręty:
- ciasne zawrotki z wąskim cyplem w środku;
- okrągłą „bańkę” przy ujściu;
- kanciaste zakręty prawie pod kątem prostym.

Jeziora mają być losowe: czasem przy rzece, czasem osobno.

**Przyczyna:**
- Koryto jest odsunięte w bok od osi doliny. Oś doliny to łamana, więc na jej załamaniach i ciaśniejszych łukach odsunięty bieg się składał w kant, a czasem w pętlę.
- Same meandry też potrafiły skręcać bardzo ciasno (krótka fala, ostre szczyty pętli).
- Na 60 mapach najciaśniejszy łuk miał często promień mniejszy niż szerokość rzeki: 1–23 zawrotek na mapę, do 4 pętli.
- Jezioro powstawało tylko przy rzece i tylko w ok. 1 na 7 gier.

**Co zrobiłem:**
- Ogranicznik krzywizny: gotowe koryto wygładzamy tylko tam, gdzie skręca za ciasno. Krzywiznę sprawdzamy w kilku skalach, aż łuk ma promień co najmniej ok. 2,75 szerokości bazowej rzeki. Działa też na łuk ujścia dopływu (koniec w nurcie rzeki głównej zostaje).
- Meandry są dłuższe (ok. 13 szerokości rzeki zamiast 11) i równiejsze, a kierunek koryta zmienia się płynnie. Pętla nie zawraca o więcej niż ok. 145°.
- Jeziora: 0–2 na mapę. Każde z szansą 3/5 przy rzece, a w pozostałych przypadkach (albo gdy przy rzece nie ma miejsca) osobno.
- Nowe jezioro osobne:
  - leży w zagłębieniu terenu, co najmniej 60 m od rzeki;
  - jest wydłużone, czasem wygięte, z zatokami;
  - lustro jest na wysokości najniższego miejsca brzegu, więc woda nie stoi ponad lądem.
- Olsy dostały to samo zabezpieczenie co bagna: płat wody, który stałby ponad lądem, spływa.
- Nowe testy: rzeki bez ostrych skrętów (mapy, które je miały) i jeziora zarówno przy rzece, jak i osobno.

**Sprawdzone (200 map):**
- Zero zawrotek i pętli. Najciaśniejszy łuk ma promień ok. 1,5 szerokości koryta.
- Krętość rzeki ok. 1,20, wcześniej 1,28. Część tamtej długości dawały same kanty.
- 118 jezior na 93 mapach: 37 przy rzece i 81 osobno.
- Bagno ma 101 map, wszystkie mapy przechodzą sprawdzenie grywalności. Woda stojąca nigdzie nie stoi ponad lądem o więcej niż 0,46 m.
- Unity było wyłączone, więc kształty sprawdziłem na rzutach map z góry, a testy uruchomiłem poza Unity (dotnet): 46 testów przechodzi.

## 2026-12-09 · Naturalne góry, rzeka przy bagnie, szersze rzeki, drzewa zależne od miejsca

**Prośba gracza:**
- góry mają wyglądać naturalnie, jak w rzeczywistości: bez prostych grzbietów ze schodkami;
- rzeka płynąca obok bagna ma płynnie nabierać trochę jego barwy;
- większy rozrzut szerokości rzek;
- wielkość drzew ma zależeć od miejsca, nie tylko od losu: najwyższe stare drzewa w głębi lasu i w dolinach, młodsze i niższe na skraju lasu i na wiatrołomach, niskie i karłowate wysoko w górach; do tego lekko różne pochylenie i obrót.

**Przyczyny prostych gór:**
- Szum grani (Ridged) był liczony na kratce, więc grzbiety układały się wzdłuż osi mapy w proste linie, prostokąty i schodki.
- Pasmo było prostym odcinkiem z jednakowym przekrojem.
- Proste uskoki na łąkach (do ok. 3 m) robiła dolina rzeki: tam, gdzie najbliższy odcinek rzeki przeskakiwał między pętlami meandrów albo między dwiema rzekami, poziom doliny zmieniał się skokiem (między rzekami nawet o ok. 9 m).
- Brzeg obszaru, na którym bagno wyrównuje grunt, był prostokątem: na jego boku stała prosta ściana (do 14 m).
- Gdzie rzeka wcinała się w górę, zbocze doliny było gładką, płaską ścianą, a granica skał na równym podnóżu biegła prosto, jak od linijki.

**Co zrobiłem:**
- Góry:
  - grań pasma wije się, zmienia szerokość i wysokość (szczyty i przełęcze), ma 3–7 bocznych żeber;
  - masyw ma nieregularny zarys;
  - szum grani jest teraz gradientowy i obrócony w każdej warstwie, więc nie ma kierunku osi mapy;
  - zarys gór i zasięg podnóża falują z miejscem;
  - granica skał zmienia się z miejscem o kilka metrów;
  - zbocze doliny w górach ma żleby i żebra.
- Dolina rzeki uśrednia poziom sąsiednich odcinków (bez wodospadów, te dochodzą osobno), a najniższy grunt przy kilku rzekach to średnia ważona odległością.
- Bagno wyrównuje grunt na całym swoim zarysie. Przy samej rzece przechodzi płynnie w zwykły brzeg.
- Rzeka przy bagnie: woda ciemnieje i zielenieje płynnie, najmocniej tuż przy bagnie (ok. 40% barwy bagna), ok. 80 m dalej to już zwykła rzeka.
- Szerokość rzek:
  - główna ok. 10–34 m (było 14–24 m), dopływ ok. 7–20 m (było 10–16 m), częściej średnie;
  - wzdłuż biegu szerokość zmienia się mocniej (0,55–1,6 zamiast 0,65–1,4 szerokości bazowej).
- Drzewa:
  - w głębi lasu ok. 1,1 zwykłej wielkości, w dolinach do 1,25, na skraju ok. 0,8;
  - na wiatrołomach (płaty młodnika w głębi lasu) ok. 0,6, tu i ówdzie zostaje stare drzewo;
  - wysoko w górach do 40% niższe i przysadziste;
  - samotne drzewa na łąkach zostają duże;
  - każde drzewo jest pochylone o 1–4°, na skraju lasu ku otwartej stronie, a wysoko w górach mocniej i z wiatrem.

**Sprawdzone (100 map):**
- Wszystkie mapy przechodzą sprawdzenie grywalności, zero zawrotek rzek, 46 jezior (16 przy rzece, 30 osobno), bagno na 50 mapach.
- Prosty uskok na łące na mapie 977 zniknął.
- Ściana między rzekami: na mapie 194014 z 9 do 6,6 m (to już zwykłe strome wzgórze).
- Ściana przy bagnie: na mapie 86346 z 13,9 m całkiem zniknęła.
- Zostały pojedyncze strome miejsca do ok. 7 m, prawie wszystkie na samym brzegu mapy albo na stromych wzgórzach (tak samo jak przed zmianami).
- Rzuty z góry: góry mają nieregularny zarys i żebra, zbocza dolin w górach mają rzeźbę.
- Drzewa (mapa 977): na skraju lasu średnio 0,79, w gęstym lesie 0,91 (do 1,2), ponad 20 m nad progiem wzgórz 0,59 i niższe o 20%.
- 46 testów przechodzi (dotnet, poza Unity).
- Unity było wyłączone, więc barwy rzeki przy bagnie, pochylenia drzew i nowych gór nie widziałem jeszcze w grze.

## 2026-12-09 · Nierówne brzegi rzek, szybsze generowanie mapy

**Prośba gracza:** rzeka miała fragmenty idealnie równe, a generowanie mapy ma być szybsze.

**Przyczyna równych fragmentów:**
- Szerokość koryta zmieniała się tylko wzdłuż biegu i to łagodnie (co ponad 100 m).
- Oba brzegi były zawsze tak samo daleko od osi.
- Na krótszym odcinku brzegi wychodziły więc jako dwie równoległe, gładkie linie.

**Co zrobiłem:**
- Każdy brzeg osobno ma płytkie zatoczki i cyple (co ok. 10–30 m, do ok. 1/5 szerokości rzeki).
- Zmiana działa tylko przy korycie, więc dolina dalej od rzeki zostaje bez zmian.

**Przyspieszenie:** każdą zmianę sprawdzałem odciskiem 20 map i okolicy za mapą. Mapy wychodzą dokładnie takie same jak przed przyspieszeniem, to samo ziarno daje tę samą mapę.
- Jeziora osobne:
  - próba najpierw szybko sprawdza, czy w pobliżu nie ma rzeki, gór albo mokradła, a kształt jeziora liczy dopiero potem;
  - kolejne próby są sprawdzane po kilkanaście naraz, na wielu rdzeniach.
- Jezioro przy rzece: kształt liczony tylko tam, gdzie komórka mogłaby jezioro odrzucić.
- Rzeźba stoku, falowanie brzegu i granica skał: szum liczony tylko tam, gdzie może coś zmienić.
- Rodzaj terenu liczony na wielu rdzeniach.
- Rzeki:
  - brody, wodospady, podmyty brzeg i ujście liczone tylko w korycie, a nie w całej szerokiej dolinie;
  - dane rzeki w tablicach zamiast list.
- Ogranicznik ostrych zakrętów sprawdza na nowo tylko punkty, które się ruszyły.
- Rzeki okolicy za mapą (kilka kilometrów każda) liczone naraz.
- Szum bez jawnego konstruktora statycznego i bez funkcji lokalnej (w Mono, którego używa Unity, to było drogie).
- Erozja bez wywołań z `out` w najgorętszej pętli.

**Wynik (mapa 977):**

| Gdzie | Przed | Po |
|---|---|---|
| .NET, mapa + okolica (średnio z 5 map) | ok. 3,4 s | ok. 2,4 s |
| Edytor Unity, samo generowanie mapy | ok. 11,2 s | ok. 9,3 s |

- Cała nowa gra w edytorze, z budową widoku, trwa nadal ok. 16–18 s.
- W edytorze Unity ten sam kod jest ok. 4–5 razy wolniejszy niż w .NET, bo Unity używa Mono.
- Najwięcej czasu w edytorze zajmują teraz:
  - rzeźbienie dolin rzek, ok. 2,5–3 s;
  - erozja, ok. 1,9 s;
  - wysokości terenu, ok. 1,1 s;
  - budowa widoku (ok. 3 s) i okolicy za mapą (ok. 3,5 s).
- Dalsze duże przyspieszenie wymaga większej zmiany:
  - liczenie mapy w tle, z ekranem ładowania;
  - przeniesienie najcięższych pętli na Burst (Unity Jobs);
  - albo budowa gry z IL2CPP zamiast Mono.

**Sprawdzone:**
- 46 testów przechodzi.
- Skan 100 map: wszystkie przechodzą sprawdzenie grywalności, zero zawrotek, 46 jezior (15 przy rzece, 31 osobno), bagno na 50 mapach.
- Zrzut z gry (mapa 977): brzegi rzeki mają zatoczki i cyple zamiast dwóch równych linii.

## 2026-12-09 · Mieszanie wody rzeki i jeziora, uschnięte drzewa na bagnach

**Prośby gracza:**
- Gdy rzeka płynie przy bagnie (ma zmienioną barwę) i wpada do jeziora, kolory wody rzeki i jeziora mają się naturalnie mieszać.
- Uschnięte drzewa na bagnach (pomysł z listy): złamane nagie pnie, pnie z gołymi gałęziami, kłody w wodzie, pniaki. Najwięcej na bagnach, trochę w olsach, pojedyncze przy starorzeczach.

**Przyczyna ostrej granicy barw:**
- Barwa bagna na rzece zależała tylko od odległości od bagna, a woda jeziora przy ujściu zaczynała zawsze od barwy zwykłej rzeki.
- Rzeka zabarwiona przez bagno i jezioro nie przechodziły więc w siebie płynnie.

**Co zrobiłem:**
- Woda jeziora przy ujściu bierze barwę tej rzeki, która do niego wpada (także zabarwionej przez bagno), i płynnie przechodzi w wodę jeziora na ok. 90 m (wcześniej 50 m).
- Barwa rzeki w jeziorze jest rozmyta na ok. 30 m. Między wpływem przy bagnie a wypływem bez niego nie ma ostrej linii.
- Nurt rzeki zanika w jeziorze razem z jej wodą.
- Uschnięte drzewa to cztery nowe rodzaje drzew w symulacji: złamany pień, martwe drzewo z gałęziami, kłoda, pniak.
  - Rozmieszczone osobnym losem po reszcie drzew, więc las się nie zmienia.
  - Na bagnie średnio jedno na ok. 210 m², w olsie na ok. 900 m², przy starorzeczu (tylko na brzegu) na ok. 3000 m².
  - W wodzie częściej kłody i sterczące pnie. Nic nie stoi w rzece ani w wodzie głębszej niż ok. 1 m.
- Wygląd: wyblakłe, srebrzystoszare drewno, a końce, złamania, wnętrze pniaka i korzenie kłody ciemne i mokre.
  - Złamane pnie mają poszarpany wierzch z drzazgami.
  - Kłody w wodzie leżą tuż pod lustrem i wystają z niego.

**Sprawdzone:**
- 47 testów przechodzi, w tym nowy: na mapie z bagnem są wszystkie cztery rodzaje, większość na bagnie, żaden w rzece ani w głębokiej wodzie.
- Skan 100 map: wszystkie przechodzą sprawdzenie grywalności.
- Zrzuty z gry (mapa 254): woda jeziora przy ujściu przechodzi płynnie w barwę rzeki; na bagnie stoją pnie i pniaki, a w oczkach leżą kłody.

## 2026-12-09 · Kwiatki na łąkach i rośliny mokradeł

**Prośby gracza:**
- Kolorowe kwiatki (z listy pomysłów):
  - widać je tylko z bliska, jak trawę, do ok. 140 m;
  - drobne, w skupiskach;
  - rodzaj zależy od ziemi.
- Rośliny mokradeł według tabeli gracza: grzybienie i grążele, rzęsa wodna, pałka wodna, trzcina, kępy turzyc, paprocie, każda w swoim miejscu i głębokości.

**Co zrobiłem:**
- Kwiaty rysuje karta graficzna wokół kamery, tak jak trawę.
  - Każdy kwiat to łodyżka i główka z płatkami.
  - Mapa trawy niesie gęstość i rodzaj kwiatów w każdym metrze.
  - Z daleka łąka zostaje zielona, z drobnymi plamkami do ok. 140 m.
- Skupiska kwiatów mają trzy skale:
  - duże obszary z kwiatami albo bez (ok. 150 m);
  - plamy (ok. 30 m);
  - kępki (ok. 5 m).
- Rodzaje kwiatów według ziemi:

  | Ziemia | Kwiaty |
  |---|---|
  | Żyzna łąka | białe rumianki i żółte mniszki, każde w swoich płatach |
  | Mokra łąka i bagno | żółte kaczeńce, niższe |
  | Sucha murawa | niebiesko-fioletowe dzwonki |
  | Hala | drobne kwiaty w różnych kolorach |
  | Wrzosowisko | niskie, fioletowe kępki wrzosu |
  | Las, piarg, woda, skała | brak |

- Rośliny mokradeł to bryły jak krzaki, liczone z mapy bez zmian w symulacji:

  | Roślina | Gdzie rośnie |
  |---|---|
  | Trzcina | Pas z przerwami od płytkiej wody przy brzegu po mokry grunt (3–15 m) przy starorzeczach, jeziorach i oczkach bagna; w jeziorze tylko w płytkiej wodzie; brunatne wiechy |
  | Pałka | Kępy w płytkiej wodzie tuż przy brzegu starorzeczy, stawów i oczek bagna; brązowe kolby |
  | Grzybienie i grążele | Płaty liści z wcięciem na spokojnej, głębszej wodzie, z dala od brzegu; czasem biały lub żółty kwiat; nie na rzekach ani jeziorach |
  | Rzęsa | Jasnozielone płaty na oczkach w olsach, przy brzegu oczek bagna i czasem w zakątkach stawów |
  | Turzyce | Kępy na mokrym gruncie bagna, najgęściej tuż przy oczkach, trochę na skraju starorzeczy |
  | Paprocie | Pod olchami w olsach |

**Sprawdzone:**
- 47 testów przechodzi; symulacja się nie zmieniła.
- Zrzuty z gry (mapa 254):
  - kwiaty na żyznej łące, hali i wrzosowisku, z daleka łąka zielona;
  - trzcina w płytkiej zatoce jeziora;
  - pałka i trzcina przy starorzeczu;
  - grzybienie z kwiatami na oczkach bagna;
  - rzęsa i paprocie w olsie.

**Uwaga:**
- Na zrzutach robionych przeze mnie (kamera przestawiana skryptem) czasem coś wisi w powietrzu.
- Bez nowych roślin dzieje się to samo, więc to wada sposobu robienia zrzutów, nie mapy.
- Warto spojrzeć w grze.

## 2026-12-09 · Nowy rodzaj gór: zaokrąglone, zalesione (jak Beskidy)

**Prośba gracza:**
- Do rodzajów gór dochodzą góry zaokrąglone, zalesione, jak Beskidy.
- Łagodne, okrągłe szczyty i długie grzbiety, prawie po sam wierzchołek porośnięte lasem iglastym.
- Na szczytach polany i hale, prawie bez śniegu i z niewielką ilością skał.
- Spokojne i zielone, ale wciąż duże.

**Co zrobiłem:**
- Rodzaj gór jest losowany dla całej mapy: mniej więcej co druga mapa ma Beskidy zamiast Tatr.
  - Góry okolicy za brzegiem mapy są tego samego rodzaju.
  - Reszta mapy (rzeki, wzgórza, jeziora) zostaje taka jak dawniej.
- Kształt Beskidów:
  - okrągły przekrój bez zaostrzonej grani;
  - łagodne garby zamiast żeber;
  - siodła zamiast wyraźnych szczytów i przełęczy;
  - erozja żłobi najwyżej ok. 7 m zamiast 18 m, bo las trzyma ziemię.
- Są trochę niższe i węższe od Tatr, bo pełniejszy, okrągły kształt zajmował dwa razy więcej mapy.
  - Teraz oba rodzaje zajmują średnio ok. 5% mapy.
  - Szczyty Beskidów mają zwykle ok. 105–150 m.
- Ziemia i las Beskidów:
  - gęsty las z polanami (prawie same świerki) do ok. 105 m, wyżej hale z pojedynczymi kępami drzew;
  - skała dopiero na urwiskach, piargów brak;
  - śnieg tylko na rzadkich, najwyższych szczytach (od ok. 130 m);
  - wysokie wzgórza u stóp gór porasta las zamiast hali.
- Kolory gór: na Beskidach skała prześwituje dopiero na bardzo stromych zboczach, a śnieg nie pojawia się z samej wysokości.
- Beskidy nadal są górami: nie da się po nich chodzić ani budować.

**Sprawdzone:**
- Testy: 54 przechodzą, w tym nowy, który sprawdza siedem map z oboma rodzajami gór.
  - Beskidy: ponad połowa gór w lesie, mało skał, prawie bez śniegu, szczyty powyżej 95 m.
  - Tatry: nagie, ze skałami i piargami.
- Skan 100 map: wszystkie przechodzą sprawdzenie grywalności.

  | | Beskidy | Tatry |
  |---|---|---|
  | Część gór w lesie | ok. 69% | ok. 8% |
  | Hale | ok. 17% | — |
  | Skała | ok. 7% | ok. 29% |
  | Śnieg na mapie | ok. 0,1% | ok. 1,4% |

- Zrzuty z gry (mapa 544406): zalesione, okrągłe grzbiety, na wierzchołku zielona hala z odrobiną skały.

---

## 2026-12-10 · Dokładniejsza rzęsa, trzcina nad rzekami, głazy i kamyki w terenie, skała gór według ich rodzaju

**Rzęsa** (`VegetationView.Wetland.cs`, `BuildDuckweed`):
- Zamiast jednolitej, jaskrawej płachty jest kożuch drobnych listków.
  - Plama składa się z kilku nakładających się, falujących kształtów z ząbkowanym brzegiem.
  - Ma jaśniejsze i ciemniejsze listki, a na skraju luźne pojedyncze listki.
- Dwie odmiany kształtu.
- Plamy są rozciągnięte i rozrzucone z przerwami wolnej wody, gęściej przy brzegu.
- Rośnie głównie w olsach, trochę na oczkach bagna i w zakątkach stawów.

**Trzcina nad rzekami** (`AddRiverReeds`, decyzja gracza):
- Rośnie wzdłuż spokojnych odcinków rzek, głównie po wewnętrznej stronie zakoli, gdzie nurt jest słaby.
- Nad rwącymi odcinkami i przy wodospadach jej nie ma.
- Dla każdego punktu rzeki gra liczy dwie rzeczy:
  - spadek wody na odcinku kilkudziesięciu metrów (spokojnie poniżej ok. 0,4%, rwąco od ok. 0,9%);
  - jak mocno rzeka skręca w stosunku do swojej szerokości.
- Po wewnętrznej stronie zakola pas jest szerszy (do ok. 8 m od brzegu) i gęsty, a po zewnętrznej prawie go nie ma.
- Kępy stoją w wodzie do ok. 0,8 m albo na brzegu do ok. 2 m nad wodą.
- Na mapie 254 jest ok. 800 kęp nad rzekami.

**Głazy narzutowe** (`Rocks.cs`, `PlaceErratics`, decyzja gracza: głazy nie tylko w górach):
- Duże głazy (2,5–5 m) leżą na łąkach, wzgórzach i w lesie.
  - Średnio jest ich ok. 200–330 na mapę, gdzieniegdzie gęściej (pola głazów).
  - W co trzecim miejscu leży obok 1–2 mniejszych.
- Mają osobne losowanie, więc pozostałe kamienie na istniejących mapach się nie zmieniły.

**Drobne kamyki** (`VegetationView.Pebbles.cs`):
- 25–80 cm (na żwirze 15–45 cm), w grupkach po 1–5, w dwóch odcieniach. Są tylko obrazem, jak trawa.
- Pojedyncze leżą na całym suchym lądzie.
- Gęsto leżą na suchych łachach żwiru, na piargach i w kamienistych płatach łąk.
- Trochę gęściej leżą na stromych zboczach, rzadziej w lesie.
- Widać je z bliska (do ok. 110 m).

**Skała gór według ich rodzaju** (`MapRecipe.Bedrock`, `MapView.Rock`, decyzja gracza):
- **Tatry** losują jedną z trzech możliwości:
  - **granit**: chłodna szarość z drobnym, jasnym ziarnem i ciemniejszymi urwiskami;
  - **wapień**: jasny, kremowoszary, z cienkimi ciemniejszymi spoinami ławic. Pierwsza wersja, prawie biała, myliła się ze śniegiem;
  - **oba**: granie i szczyty z granitu, niższe zbocza i boczne żebra z wapienia, z płynnym przejściem wokół ok. 87 m.
- **Beskidy**:
  - **piaskowiec**: ciepły, szarobrązowy, miejscami rudawy, w grubych ławicach;
  - **łupek**: ciemnoszary, w cienkich warstwach, tylko nisko w wąwozach rzek (do ok. 12–24 m nad rzeką).
- Skałki na wzgórzach mają kolor skały gór mapy.

**Sprawdzone:**
- Testy: 54 przechodzą. Test kamieni sprawdza teraz też głazy narzutowe (są na każdej mapie, nigdy w wodzie).
- Zrzuty z gry:
  - rzęsa (ols na mapie 254) i trzcina nad rzeką;
  - głaz narzutowy na łące;
  - kamyki w kamienistym płacie łąki. Pierwsze, mniejsze kamyki ginęły w trawie, więc są większe i mniej zakopane;
  - skała na mapach 2 (granit), 777 (wapień), 461266 (granit i wapień) i 254 (Beskidy, skały mało, jak powinno być).

**Poprawka (decyzja gracza): kamyki rzadziej.**
- Na zwykłej łące pojawiają się ok. 4 razy rzadziej niż w poprzedniej wersji.
- W kamienistych płatach, na łachach i piargach ok. 2–3 razy rzadziej.
- Grupki liczą 1–3 kamyki zamiast 1–5.
- Strome zbocza dokładają mniej kamyków.
- Zrzut z mapy 777: łąki wcześniej gęsto nakrapiane są teraz prawie czyste.

---

## 2026-12-10 · Wodospad naturalniej, brody jak prawdziwe, jary i przełomy rzek

### Co dodano (decyzje gracza)
**Wodospad** (`WaterView.FallRush`, `MapGenerator.MarkWaterfallRocks`, `VegetationView.Waterside.cs`):
- Woda nie spada już jednolitą białą taflą. W poprzek progu są pasma szybkiej, białej wody i wolniejsze, przez które prześwituje woda (co ok. 3–6 m).
- Skała wokół progu nie jest już prostokątem. Jej zasięg zmienia się nieregularnie: sięga dalej na stromym zboczu, ma trawiaste języki i zwęża się w dół rzeki.
- Dekoracje (tylko obraz):
  - po bokach progu duże, kanciaste bloki ze skały gór mapy;
  - kamienie na krawędzi progu;
  - mokre głazy w kotle i niżej w nurcie, na brzegu część omszała;
  - drobne kamienie i paprocie na brzegach kotła.

**Brody** (`FordField.cs`, shader `Water.shader`, `MapView`):
- Koryto w brodzie jest do ok. 25% szersze, ale nie tak, żeby zakręt był za ostry (test ostrych zakrętów).
- Woda jest jaśniejsza, bardziej pomarszczona i ma drobne płaty piany płynące z nurtem. Pierwsza wersja była cała biała, więc pianę przerzedziłem.
- Dno jest kamieniste: jasne i ciemniejsze otoczaki z ciemnymi szparami.
- Z płytkiej wody wystają kamienie.
- Koszt przejścia przez bród jest bez zmian.

**Jary** (`Gullies.cs`):
- Wcięcia w kształcie litery V w zboczach wzgórz, 5–20 m głębokie, z 0–2 odnogami.
- Na mapę wypada ok. 4–13 jarów (średnio 9 na 30 mapach).
- Żłobi się je po ustaleniu rodzajów terenu, więc nie zmieniają, gdzie da się przejść.
- Dno to suchy żwir z kamieniami, zbocza porasta las lub krzaki.

**Przełomy rzek** (`MapGenerator.GorgeFactors`, `GorgeField`, `ShapeValley`):
- Gdzie rzeka przecina pasmo i góry stoją po obu jej stronach, dolina jest węższa i głębsza, ze stromymi ścianami (do ok. 60°).
- Ściany dostają skałę gór mapy (`Ground`: bardzo strome zbocze to skała).
- Przełom pojawia się na ok. 18 z 30 map.
- Siła przełomu jest gładkim polem na mapie (siatka co 8 m). Gdy brałem ją z najbliższego punktu rzeki, przeskakiwała między pętlami meandrów i robiła uskok ponad 5 m.

### Sprawdzone
- Testy: 54 przechodzą.
  - Granica udziału gór podniesiona z 15% do 16%, bo przełom zostawia trochę więcej gór (mapa 1: 15,4%).
  - Test „bez pionowych ścian na lądzie” został bez zmian.
- Zrzuty z gry:
  - jar na mapie 777, z bliska i z góry;
  - wodospad na mapie 23770;
  - brody na mapach 777 i 23770.
- Do obejrzenia przez gracza: przełom w grze (mapa 1 albo 15). Ja oglądałem go tylko w liczbach.

---

## 2026-12-10 · Zbocza jak w prawdziwych górach: las, ławice skały, rumowisko, żywa rzeka w przełomie, hala

Gracz pokazał trzy zrzuty i opisał, co wygląda nienaturalnie:
- gołe, brązowe ściany przełomu z fakturą spękanej gliny;
- las ucięty ostrą linią na krawędzi zbocza;
- brązowe pasy równej szerokości wzdłuż rzeki, jakby wykopane koparką;
- pusta, gładka hala;
- rozmazane plamy skały;
- równo rozsypany las.

### Co zmieniono (decyzje gracza; liczby to propozycje Claude)
**Przyczyna gołych ścian.** Ściany przełomu z poprzedniego etapu miały wszędzie nachylenie ok. 60°, a tak stromy teren zawsze był skałą, więc cała ściana była goła.

**Ściany przełomu** (`MapGenerator.GorgeField`, `ShapeValley`):
- Stromizna zmienia się wzdłuż przełomu (nowa siatka `MapData.Cliff`):
  - po zewnętrznej stronie zakola ściana jest stroma i skalista (do ok. 60°);
  - po wewnętrznej łagodniejsza (ok. 40°) i zalesiona;
  - do tego plamy co ok. 150–200 m.
- Na łagodniejszych odcinkach wraca rzeźba zbocza: żleby i żebra.

**Ławice** (`GorgeWalls.Terrace`):
- Strome ściany układają się w poziome warstwy, każda to stroma ścianka i nad nią łagodna półka.
- Warstwy mają ok. 5 m w piaskowcu, 3,8 m w wapieniu i 7 m w granicie (tam słabiej).
- Na półkach rośnie trawa, krzaki i drzewa.

**Las, rumowisko i dno doliny** (`GorgeWalls.Dress`, krok po rodzaju ziemi):
- Las schodzi po zboczu wszędzie, gdzie nie jest skała, z polanami.
- Na skale stoją pojedyncze drzewa, pochylone od ściany (`Woodland.ShapeTrees`).
- U stóp skał jest piarg (rumowisko). Leżą na nim kamienie i głazy (`Rocks.PlaceTalus`), krzaki i paprocie.
- Przy wodzie są kamieniste łachy, a na dnie doliny pas łęgu.
- W Beskidach strome zbocza wzgórz porasta las także poza przełomami.

**Rzeka w przełomie** (`WaterView`, `VegetationView.Waterside.cs`):
- Nurt jest szybszy, a co kilkadziesiąt metrów jest bystrzyna z białą wodą.
- W korycie leżą głazy, wokół których jest piana.

**Skała** (`GroundTextures.Rock`, `MapView.Rock`):
- Faktura to poziome ławice z ciemnymi spoinami zamiast spękanej gliny, a każda ławica ma swój odcień.
- W Beskidach przejście trawa–skała jest krótkie, więc skała jest wyraźna, a nie rozmazana.
- Na gołej skale w Beskidach i w przełomach leżą kanciaste bloki.
- Pod lasem zbocze zostaje zielone, nie brązowieje.

**Hala** (`MapGenerator.ForestDensity`, `Woodland.PlaceAlpineSpruces`, `VegetationView.AddBushes`, `Rocks.PlaceTalus`):
- Górna granica lasu jest nierówna: las wchodzi na halę językami, a pod halą rzednie.
- Na hali rosną świerki pojedynczo i w kępach, są kępy krzewinek oraz kamienie i głazy w trawie.

**Las** (`PlaceTrees`):
- Drzewa stoją w skupiskach i z prześwitami (co ok. 30 m).
- Płaty większych i mniejszych drzew mają po ok. 100 m.

**Brody:** kamieni wystających z wody jest ok. 1,6 raza więcej.

### Co warto wiedzieć
- Las na zboczach to zwykły las, więc jak każdy las spowalnia ruch. Rodzaj terenu się nie zmienia.
- Test kamieni pozwala teraz na kamienie także w górach (rumowisko, hale, bloki na urwiskach). Nadal nie na szczytach i nie w wodzie.

### Sprawdzone
- Testy: 54 przechodzą. 30 map przechodzi sprawdzenie grywalności; przełom ma nadal ok. 18 z 30.
- Zrzuty z gry:
  - przełom na mapie 363694 (Beskidy, ta ze zrzutu gracza), z daleka, z góry i z dołu;
  - przełom na mapie 10 (wapień) i mapie 18 (granit);
  - hala na mapie 363694.

---

## 2026-12-10 · Poprawki po obejrzeniu: kamienie na ziemi, skała tylko na stokach, śnieg na drzewach, brzozy, brody, powalone drzewa

### Co zmieniono (decyzje gracza; liczby to propozycje Claude)
- **Kamienie w powietrzu** (mapa 483738, wodospad):
  - Kamienie przy wodospadzie, w brodach i w przełomach oraz wszystkie kamienie z symulacji stoją na najniższym punkcie gruntu pod sobą.
  - Kamień w wodzie, który nie wystawałby nad wodę, nie jest rysowany.
  - Wcześniej kamienie na krawędzi progu stały na wysokości lustra wody, a głazy w kotle na dnie, nie patrząc na stok.
- **Skała na płaskim** (`MarkWaterfallRocks`):
  - Przy wodospadzie goła skała jest tylko na stokach (od ok. 14°).
  - Płaski brzeg przy samej wodzie to żwir, dalej zwykła łąka.
- **Śnieg na drzewach** (`VegetationView.AddTrees`, `MapView`): drzewa tam, gdzie widok maluje śnieg, mają białawe, przyprószone korony.
- **Brzozy na wrzosowiskach** (`Woodland.PlaceHeathBirches`): są ok. 2 razy rzadsze i stoją co najmniej 15 m od siebie.
- **Brody:**
  - kamieni wystających z wody jest jeszcze więcej;
  - na płyciznach leżą kamyki 20–50 cm;
  - mniej piany i zmarszczek, żeby dno i kamienie było widać.
- **Powalone drzewa** (`Woodland.PlaceFallenTrees`, nowe rodzaje `FallenConifer`, `FallenDeciduous`, `FallenLog`):
  - W lesie leży jedno na ok. 5700 m², a na polanach przy lesie rzadziej.
  - Ok. 45% ma koronę, reszta to same kłody.
  - Leżą wzdłuż gruntu, więc na zboczu żaden koniec nie wisi. To tylko wygląd.
  - Test uschniętych drzew z bagien ich nie liczy.

### Sprawdzone
- Testy: 54 przechodzą.
- Zrzuty z gry:
  - wodospad na mapie 483738 (bez kamieni w powietrzu, żwir zamiast skały na płaskim);
  - powalone drzewo z koroną;
  - drzewo w śniegu na mapie 10;
  - brody na mapach 483738 i 10.
- Brzóz z czwartego zdjęcia nie sprawdzałem na zrzucie, bo nie znam numeru tej mapy.

---

## 2026-12-10 · Bez prostych, sztywnych ścian gór przy rzece

### Co było źle
- Na mapie 21667 (góry zaokrąglone) rzeka w przełomie wycięła w górze prostą, gładką ścianę.
- Ściana miała ok. 50 m wysokości i kilkaset metrów długości.
- Ściana przełomu stała zawsze w tej samej odległości od rzeki i nie miała rzeźby: żebra i żleby były tam celowo wyłączone.

### Co zmieniono (decyzja gracza; liczby to propozycje Claude)
- **Linia ściany przełomu:** ma ostrogi i zatoki, do ok. 30 m w każdą stronę co ok. 50–120 m, plus drobniejsze. Przy samej wodzie brzeg się nie zmienia.
- **Rzeźba urwiska:** zostaje ok. 40% żlebów i żeber. Więcej robiło uskoki, których nie przepuszcza test „bez pionowych ścian”.
- **Góry zaokrąglone:** przełom ma ok. 3 razy mniej urwiska, więc jest tam stromy, zalesiony stok, a nie skalna ściana.

### Sprawdzone
- Testy: 54 przechodzą.
- Skan 30 map: wszystkie przechodzą, 18 ma przełom.
- Zrzuty z gry:
  - mapa 21667 z tego samego miejsca co zdjęcie: zamiast prostej ściany jest łamany, zalesiony stok;
  - przełom w górach skalistych na mapie 475646.

---

## 2026-12-10 · Lekka mgła nad bagnami

### Co dodano (decyzja gracza; liczby to propozycje Claude)
- **Gdzie i jak wygląda:** nad bagnem leży niska, cienka, nierówna mgła, gęstsza nad wodą. Powoli płynie, a pnie i trzcina z niej wystają.
- **Inne mokradła:** nad starorzeczami, olsami, jeziorami i stawami mgła jest słabsza.
- **Zawsze tak samo:** mgła jest zawsze, ale lekka, i nie zmienia się z porą dnia ani porą roku.
- **Jak zrobiona:**
  - Cztery cienkie, półprzezroczyste warstwy siatki na ok. 0,3, 0,8, 1,5 i 2,4 m nad ziemią lub wodą, każda wyżej rzadsza.
  - Shader `Osada/SwampMist` przesuwa po nich dwie warstwy szumu: płaty ok. 70 m i kłęby ok. 25 m, z prędkością ok. 0,25 m/s.
  - To nie jest mgła przestrzenna, więc kosztuje mało.
- **Pliki:**
  - `MistView` buduje mgłę z mapy mokradeł.
  - Materiał `Materials/SwampMist.mat` jest przypięty w scenie do `GameBootstrap`.
- **Poprawka po pierwszych zrzutach:** na pochyłej łące wokół bagna szum układał się w jasne prążki. Przesunięcie szumu zależało od wysokości w świecie, a teraz jest stałe dla każdej warstwy. Tekstura szumu jest zmiennoprzecinkowa, bez schodków.
- Pomysł odhaczony w `docs/pomysly-mapa.md` (ten plik jest poza repozytorium).

### Sprawdzone
- Testy: 54 przechodzą.
- Zrzuty z gry na mapie 254:
  - bagno z góry, z ukosa i z poziomu ziemi;
  - jezioro.

---

## 2026-12-10 · Mgła nad bagnami lekko się kołysze

### Co dodano (decyzja gracza; liczby to propozycje Claude)
- Płaty mgły przesuwają się tam i z powrotem na boki, o ok. 3 m w każdą stronę, raz na ok. 20–30 s.
- Faza zmienia się z miejscem (co ok. 60 m) i z warstwą, więc mgła faluje, a nie przesuwa się cała naraz.
- Dalej powoli płynie jak wcześniej.
- Siłę kołysania ustawia właściwość materiału `_SwayMeters` w `SwampMist.mat`.

### Sprawdzone
- Shader kompiluje się bez błędów.
- Na zrzutach mapy 254 bez kołysania i z kołysaniem 3 m płaty mgły są przesunięte.
- Samego ruchu w czasie nie obejrzałem: w edytorze sterowanym z zewnątrz czas gry stał.

---

## 2026-12-10 · Słońce, pora dnia, noc i chmury

### Co dodano (decyzje gracza; liczby to propozycje Claude)
- **Słońce** wędruje z zegarem gry:
  - wschodzi o 6:00 nisko na wschodzie, w południe stoi ok. 55° nad horyzontem na południu, zachodzi o 18:00 na zachodzie;
  - cienie drzew i gór obracają się i wydłużają w ciągu dnia.
- **Barwa światła i nieba:**
  - rano i wieczorem światło jest złotopomarańczowe, w południe białe;
  - przy zachodzie nad horyzontem jest pomarańczowo-różowa łuna;
  - daleka okolica rozpływa się w barwie nieba.
- **Noc:**
  - chłodne, niebieskawe światło księżyca (ok. 40% siły słońca) i dość jasne, granatowe światło otoczenia;
  - na niebie księżyc i migoczące gwiazdy;
  - noc jest lekko ciemna, ale czytelna.
- **Chmury na niebie:** pierzaste smugi i kłębiaste chmury. Płyną z wiatrem, gęstnieją nad horyzontem i barwią się z porą dnia.
- **Cienie chmur na ziemi:** duże, miękkie plamy (słońce słabnie w nich o ok. 40%) przesuwają się z wiatrem po całej mapie.
- **Start gry:** gra zaczyna się o 7:00, a nie o północy (`GameClock.StartHour`).
- **Jak zrobione:**
  - `SkyView` co klatkę ustawia kierunek i barwę światła, światło otoczenia, barwę mgły na horyzoncie i niebo.
  - Niebo rysuje shader `Osada/Sky`: gradient, łuna, słońce, księżyc, gwiazdy i dwie warstwy chmur.
  - Cienie chmur to tekstura na świetle słońca (light cookie URP), przesuwana z wiatrem. Shadery terenu, trawy, kwiatów i wody ją uwzględniają, drzewa (URP Lit) same z siebie.
  - Odbicie nieba w wodzie odświeża się co ok. 1 s.
  - Materiał `Materials/Sky.mat` jest przypięty w scenie do `GameBootstrap`.

### Poprawki po pierwszych zrzutach
- Noc i zmierzch były za ciemne: rozjaśniłem światło otoczenia, a księżyc zaczyna świecić wcześniej i mocniej.
- Gwiazdy były słabo widoczne, więc są jaśniejsze i jest ich więcej.
- Chmur kłębiastych prawie nie było, a te, które były, wyglądały jak rozmyta mgiełka. Jest ich więcej i mają ostrzejsze brzegi.

### Sprawdzone
- Testy: 54 przechodzą, w tym testy zegara.
- Shadery kompilują się bez błędów, a konsola gry jest bez błędów.
- Zrzuty z gry na mapie 475646 o 7:00, 12:00, 16:30, 17:36, 18:18 i 23:00, z poziomu terenu i z góry.
- Nie oglądałem ruchu w czasie (płynięcia chmur i ich cieni, wędrówki słońca), bo w edytorze sterowanym z zewnątrz czas gry stoi.

## 2026-12-10 — Dłuższa doba, chmury w świecie, widoczne słońce

### Co gracz chciał
- Dłuższa doba.
- Chmury żywsze. Dotąd były obrazem na niebie, więc przy oddalaniu kamery „oddalały się razem z nią”.
- Chmury widoczne po pełnym oddaleniu kamery, jakby się wyszło ponad chmury.
- Słońce, które gracz widzi i które przesuwa się z godziną.

### Co zrobione
- **Doba trwa 6 minut** przy prędkości ×1, a nie 2. Pora roku nadal ma 6 dni (decyzja gracza), więc trwa ok. 36 minut.
- **Chmury to warstwa w świecie** na wysokości ok. 650 m (`Shaders/Clouds.hlsl`). Ta sama funkcja chmur jest używana w trzech miejscach:
  - na niebie (`Osada/Sky`): gdy kamera jest pod chmurami, promień patrzenia trafia w warstwę chmur, więc chmury przesuwają się względem kamery i rosną, gdy się do nich zbliża;
  - w warstwie widzianej z góry (`Osada/CloudLayer`): trzy poziome płaty przesuwane za kamerą, widoczne tylko od góry; z pełnego oddalenia widać chmury pod kamerą, z kłębami i stroną cienia;
  - w cieniach chmur (`Hidden/Osada/CloudShadowCookie`): tekstura na świetle słońca jest liczona co klatkę; dla każdego punktu szukamy, gdzie promień światła przecina warstwę chmur, więc cień leży dokładnie pod chmurą.
- Chmury płyną z wiatrem ok. 15 m/s (wcześniej przesuwały się ledwo widocznie), a ich kształt powoli się zmienia.
- **Słońce widać:** tarcza jest kilka razy większa (ok. 2,5°), ma jasną poświatę i nie świeci nocą. Kamerę można odchylić w górę (środkowym przyciskiem myszy, jak dotąd obrót): poniżej 12° kamera nie schodzi niżej, tylko podnosi wzrok, do ok. 35° nad horyzont. Księżyc też jest większy.
- Nowe materiały `Materials/CloudLayer.mat` i `Materials/CloudShadow.mat` są przypięte w scenie do `GameBootstrap`.

### Poprawki po zrzutach
- Tekstura cieni była w formacie sRGB R8, którego karta nie obsługuje, więc jest teraz liniowa.
- Chmur było mało, a z góry wyglądały jak płaskie białe plamy. Jest ich więcej, są mniejsze i mają kłęby oraz ciemniejszą stronę od cienia.
- Ciemny kwadrat wokół mapy na zrzutach z daleka to zamierzone przyciemnienie okolicy za brzegiem mapy, nie cień.

### Sprawdzone
- Testy: 54 przechodzą.
- Shadery kompilują się bez błędów.
- Zrzuty z gry na mapie 475646: z pełnego oddalenia w kilku chwilach (chmury nad mapą i obok niej), w południe i o zachodzie, nisko nad ziemią (cień chmury na zboczu) i z wzrokiem w niebo (tarcza słońca o 11:00, 12:00 i przy zachodzie).
- Nie oglądałem płynnego ruchu chmur, bo w edytorze sterowanym z zewnątrz czas stoi; ruch widać tylko na zrzutach w różnych chwilach.

## 2026-12-10 — Mgła tylko nad wodą, widoczne cienie chmur, chmury 3D, odbicia w wodzie

### Co gracz chciał
- Gdy bagno leży na pagórkach, mgła ma być tylko w dolinie bagna, nad wodą, a nie na całym terenie bagna.
- Cieni chmur w ogóle nie było widać na mapie.
- Realistyczne chmury 3D, na różnych wysokościach.
- Bardziej realistyczne odbicie w wodzie.

### Co zrobione
- **Mgła tylko nad wodą:** nad kępami, łąką i zboczami bagna nie ma już mgły. Na brzeg wychodzi tylko jej miękki skraj (ok. 12 m). Nad wodą innych mokradeł mgła jest słabsza (40%).
- **Cienie chmur:** tekstura cieni działała, ale była prawie niewidoczna. Teren w dużej części rozjaśnia światło nieba, a nie słońce, więc osłabienie samego słońca o 42% dawało kilka procent różnicy. Teraz:
  - słońce w cieniu chmury słabnie o 75%;
  - światło nieba słabnie o połowę tego; to robią shadery terenu, trawy, kwiatów i wody (`Shaders/CloudShade.hlsl`).
- **Chmury 3D** (`Shaders/CloudLayer.shader`, przepisany):
  - Na pudle wokół kamery każdy piksel idzie promieniem przez warstwę chmur i zbiera światło. W każdym kroku patrzy kilka kroków w stronę słońca, więc chmury mają jasny wierzch, ciemny spód i jasne brzegi pod słońce.
  - Promień kończy się na terenie (tekstura głębi), więc góry zasłaniają chmury.
  - Kształt chmury to zarys z powtarzalnej tekstury, kopuła nad nim i kłęby z szumu 3D (`SkyView` tworzy obie tekstury przy starcie, ok. 0,15 s).
  - Podstawa każdej chmury ma inną wysokość (ok. 330–630 m), a grubość zależy od wielkości chmury (do ok. 420 m).
  - Chmury tuż przy kamerze zanikają, więc przelot przez chmurę nie zasłania widoku.
  - Dalej niż ok. 5 km chmury rysuje niebo, jak dotąd płasko, z tego samego zarysu. Cienie chmur też liczą się z tego zarysu.
- **Odbicia w wodzie** (`Shaders/Water.shader`):
  - Odbity promień idzie od lustra wody przez obraz sceny (tekstura głębi i obrazu). W wodzie odbijają się więc brzeg, trzciny, drzewa i góry, a gdzie promień nic nie trafi, niebo.
  - Siła odbicia liczy się ze wzoru Fresnela: z góry woda jest przejrzysta, pod małym kątem prawie lustrem. Jest trochę podbita, bo gra patrzy zwykle z góry.
  - Fale w odbiciu są łagodniejsze niż w świetle, więc odbicie drży, ale się nie rozpada.

### Poprawki po zrzutach
- Pierwsza warstwa chmur 3D była za wysoko: kamera w pełnym oddaleniu wpadała w środek chmury i widziała tylko biel. Chmury są teraz niżej, a tuż przy kamerze zanikają.
- Przy płaskim kącie patrzenia na horyzoncie były prążki, bo długie promienie miały za mało kroków. Promień przez chmury ma teraz najwyżej 4 km, a dalej chmury łagodnie zanikają.

### Sprawdzone
- Testy: 54 przechodzą.
- Shadery kompilują się bez błędów.
- Test cieni: czarna tekstura na świetle ciemni teren, więc tekstura cieni działa (wcześniej była po prostu za słaba).
- Zrzuty z gry na mapie 475646:
  - chmury 3D z pełnego oddalenia (z góry, z cieniami na ziemi), z niska (bryły z płaskim spodem) i pod niskim kątem;
  - bagno (mgła tylko nad lustrami wody);
  - staw z niska (odbite trzciny i brzeg).
- Nie sprawdzone: płynny ruch w czasie i liczba klatek na sekundę. Chmury 3D są najcięższą częścią obrazu (do 64 kroków na piksel). Jeśli gra zwolni, można zmniejszyć liczbę kroków w materiale `CloudLayer.mat`.

## 2026-12-10 — Chmury od dołu nie są płaskie

### Co gracz chciał
- Patrząc na chmury od dołu albo z boku, widać było płaskie, jednolicie białe plamy.

### Co zrobione (`Shaders/CloudLayer.shader`, `Shaders/Clouds.hlsl`)
- **Spód szary, wierzch jasny.** Światło nieba zależy od wysokości w chmurze: od dołu chmura widzi ciemną ziemię, więc spód jest szary, a wierzch prawie biały.
- **Chmura mocniej zacienia samą siebie.** Słońce gaśnie w chmurze dwa razy szybciej niż dotąd, więc strona od słońca i środek chmury są ciemniejsze. Słabe, dalekie rozproszenie światła w środku sprawia, że cień nie jest czarny.
- **Wyraźniejsze kłęby.** Brzegi chmury są mocniej wygryzione niż środek, a przejście między chmurą a niebem jest ostrzejsze, więc zarys jest kłębiasty, a nie mglisty.

### Sprawdzone
- Shadery kompilują się bez błędów.
- Zrzuty z gry z ok. 230 m nad ziemią: patrząc w bok, pod słońce i w górę. Widać szare spody, cieniowane boki i jasne wierzchy.
- Na brzegach chmur zostały drobne pionowe smużki (od rozrzutu kroków promienia). Są słabo widoczne, więc na razie ich nie usuwałem.

## 2026-12-10 — Chmury niezależne od terenu i z czasem gry, odbicia i mgła na bagnach

### Co gracz chciał
- Na zrzucie z nocy chmury dalej miały płaski spód, a ich dół szedł po linii wzgórz. Chmury mają wisieć w jakimś przedziale wysokości, niezależnie od terenu.
- Chmury mają płynąć szybciej przy przyspieszeniu gry, zgodnie z wybraną prędkością.
- Poprawić odbicie w wodzie na bagnach i generowanie mgły na nich.

### Co zrobione
- **Spód chmur nie jest płaski** (`Shaders/Clouds.hlsl`): spód każdej chmury faluje (ok. ±70 m), mniejsze chmury zaczynają się wyżej, a przy spodzie szum mocniej wygryza chmurę, więc od dołu widać kłęby, a nie równą płaszczyznę.
- **Chmury niezależne od terenu** (`Shaders/CloudLayer.shader`): bryły 3D są liczone do ok. 4 km, a dalsze chmury rysowało dotąd tylko niebo. Niebo widać tylko nad sylwetką terenu, więc dół dalekich chmur był ucinany po linii wzgórz. Teraz warstwa chmur dorysowuje dalekie chmury jako płaski obraz na wysokości chmur także na tle dalekiego terenu. Chmury wiszą w stałym przedziale wysokości (ok. 250–1050 m) i nic ich nie ucina.
- **Chmury w czasie gry** (`View/GameBootstrap.cs`, `View/SkyView.cs`, `Shaders/Sky.shader`): czas ruchu chmur liczy się razy prędkość gry (x1, x2, x4, pauza: stoją). Dotyczy chmur 3D, dalekich chmur na niebie i ich cieni.
- **Odbicie na bagnach** (`Shaders/Water.shader`, `Settings/PC_RPAsset.asset`). Diagnoza, krok po kroku, na zrzutach z barwami pomocniczymi:
  - promień odbicia na bagnie prawie zawsze trafia, bo z bliska patrzymy nisko, a w wodzie stoją trzciny;
  - obraz sceny do odbić miał połowę rozdzielczości, więc cienkie trzciny zlewały się z niebem za nimi: odbicie było prawie samym niebem;
  - woda stojąca miała dodatkowe stałe odbicie (+0,3), więc z góry bagno wyglądało jak mleczna tafla.

  Teraz:
  - obraz sceny ma pełną rozdzielczość;
  - stała dokładka odbicia na bagnie jest mała, więc z góry widać ciemną, torfową wodę, a pod małym kątem lustro;
  - niebo w wodzie bagna jest przygaszone;
  - promień odbicia za przeszkodą bliżej kamery idzie dalej, zamiast się kończyć.
- **Mgła na bagnach** (`View/MistView.cs`, `Shaders/SwampMist.shader`):
  - mgła pokrywa dno doliny bagna: wodę i niski grunt między oczkami do ok. 1,5 m nad lustrem. Nie odrysowuje już kształtu każdego oczka. Gęstsza tam, gdzie w okolicy (ok. 40 m) jest więcej wody;
  - z góry mgła jest cieńsza (prześwituje woda), z boku gęstsza;
  - ma więcej prześwitów (smugi i kłęby zamiast równej płachty);
  - tam, gdzie przecina brzeg, pień czy trzcinę, zanika płynnie, bez ostrej linii.

### Sprawdzone
- Testy: 54 przechodzą. Shadery kompilują się bez błędów.
- Zrzuty z gry (mapa 475646):
  - chmury od dołu i z boku: kłębiasty, nierówny spód;
  - noc z ok. 350 m: dół chmur nie idzie już po linii wzgórz;
  - bagno z bliska, ze średniej wysokości i z góry: ciemniejsza woda, cieńsza i bardziej poszarpana mgła.
- Nie sprawdzone w grze na żywo: zmiana prędkości chmur przy x2 i x4, liczba klatek na sekundę przy pełnej rozdzielczości obrazu do odbić.
- Z bliska pod małym kątem bagno nadal jest jasne. To prawidłowe: pod małym kątem woda odbija głównie niebo.

## 2026-12-11 — Słabsze cienie chmur

- Gracz: cień z chmur ma być trochę słabszy.
- Siła cienia chmur zmniejszona z 0,75 do 0,6: w cieniu dochodzi teraz ok. 40% słońca zamiast 25%, a światło nieba słabnie o ok. 30% zamiast 37%.
- Zmiana jednej stałej w `SkyView.cs`; nie oglądana w grze.

## 2026-12-11 — Sprawdzenie cieni chmur, znów trochę mocniejsze

- Gracz: „czy są rzeczywiście cienie chmur, bo nic nie widzę”.
- Sprawdzone w działającej grze: tekstura cieni na słońcu jest (ok. 25% obszaru w cieniu), a porównanie obrazu z cieniami i bez nich pokazuje przyciemnione plamy. Na widoku gracza leżały jednak tylko na ok. 8% kadru i przyciemniały teren o ok. 30%, więc łatwo je przeoczyć.
- Siła cienia 0,6 -> 0,7 (słońce w cieniu słabnie o 70%). Ustawione też od razu w działającej grze.

## 2026-12-11 — Wiatr w roślinach i ptaki

Gracz: rośliny mają się kołysać na wietrze (mocniej na halach), przez łąkę od czasu do czasu ma przechodzić powiew widoczny jako fala, a nad mapą mają być ptaki: klucze gęsi i żurawi, orły i kruki nad górami, skowronki i jaskółki na łąkach, stadka i dzięcioły w lesie, kaczki, łabędzie i zimorodek na wodzie, czaple i bociany na bagnach. Do tego A (ptaki zrywają się przed kamerą), B (widać je tylko z bliska, poza kluczami i drapieżnikami) i C (najwięcej rano i wieczorem).

**Wiatr** (`Assets/Shaders/Wind.hlsl`, wspólny dla wszystkich shaderów):
- Drzewa, krzaki, trzcina, pałka, turzyce i paprocie mają nowy shader `Osada/Vegetation` (kopia URP Lit z przesuwaniem wierzchołków na wietrze, `VegetationWind.hlsl`). Materiał drzew `Tree.mat` używa teraz tego shadera. Jak mocno roślina się kołysze, mówią `_Sway` i `_Flutter` w materiale. Wartości są w `VegetationView.cs` (`TreeSway`, `BushSway`, `ReedSway` itd.). Kamienie mają 0 i się nie ruszają. Leżące drzewa też się nie ruszają.
- Powiew: pas jaśniejszej, pochylonej trawy idzie przez łąkę z wiatrem (8 m/s, co ok. 75 s w danym miejscu). Widać go na źdźbłach (`Grass.shader`), kwiatach (`Flowers.shader`) i na kolorze terenu z daleka (`Ground.shader`).
- Na halach wieje mocniej. `MapView.SetWind` szuka najniżej położonej hali i od tej wysokości wiatr rośnie.

**Ptaki** (`Assets/Scripts/View/BirdView.cs`):
- 13 gatunków jako proste, kanciaste bryły w 8 ułożeniach (6 faz machnięcia, szybowanie, spoczynek), rysowane hurtowo jak drzewa.
- Klucze i drapieżniki są zawsze. Reszta pojawia się wokół kamery w swoich miejscach (łąka, las, spokojna woda, płycizna na mokradle, rzeka) i znika, gdy kamera się oddali. Blisko na widoku ptak nie pojawia się znikąd.
- Kaczki, łabędzie, czaple, bocian i skowronek zrywają się, gdy kamera podleci blisko, i odlatują od niej.
- Liczba ptaków zależy od pory dnia: szczyty o 7 i 19, w nocy nie latają.

Sprawdzone w grze (mapa 475646): drzewa się kołyszą (porównanie dwóch zrzutów), widać kaczki, czaple, bociana, skowronki, jaskółki, stadko w lesie, dzięcioła, orła, kruka i klucz gęsi (V widać też z ziemi), kaczki zrywały się przed kamerą. Fala na łące była widoczna przy próbnie zagęszczonych powiewach. Nie sprawdzone: łabędzie i zimorodek (na tym kawałku mapy się nie trafiły), liczba klatek na sekundę.

Co można zmienić: siłę kołysania (stałe w `VegetationView.cs`), częstość i siłę powiewów (`OsadaGust` w `Wind.hlsl`), liczby ptaków, zasięgi i odległości ucieczki (`BuildSpecies` w `BirdView.cs`).

## 2026-12-11 — Ptaki nie uciekają przed kamerą, jest ich więcej

- Gracz: usunąć odlatywanie ptaków, gdy kamera podleci blisko, i trochę zwiększyć, jak często się pojawiają.
- `BirdView.cs`: usunięte sprawdzanie odległości od kamery (pole `Flee`). Ptaki dalej same od czasu do czasu odlatują.
- Więcej ptaków: skowronki i jaskółki 6 -> 8, kaczki 6 -> 9, czaple 3 -> 4, bociany 1 -> 2; do 3 stadek w lesie naraz (było 2) i częściej (co 3,5–8 s zamiast 5–12 s); dzięcioł, zimorodek i klucze też częściej.
- Sprawdzone w Unity: kamera 2 m od kaczki przez 5 s, kaczka dalej spokojnie pływa; po 15 s wokół bagna było 10 kaczek, 8 jaskółek, 8 skowronków, 2 bociany i stadko w lesie.

## 2026-12-11 — Mgiełka w oddali i dźwięki otoczenia

- Gracz: odległe góry i lasy mają być jaśniejsze i bardziej niebieskawe, i dodać dźwięki otoczenia (rzeka rośnie z bliskością, wodospad, wiatr w górach, ptaki w lesie, żaby nad bagnem, nocą świerszcze i sowa).
- Mgła: zamiast liniowej od 2,5 km (której na mapie 2 km prawie nie było widać) jest mgła rosnąca z kwadratem odległości (gęstość 0,0005: 22% na 1 km, 63% na 2 km). Za dnia jej barwa jest jaśniejsza i bardziej niebieska niż horyzont (`SkyView`). Sprawdzone na zrzutach: dalekie wzgórza bladoniebieskie, bliska łąka bez zmian; próbowane też 0,00021 i 0,00028 — za słabo.
- Nowy `AmbientSound.cs`: dźwięki składane w kodzie (nie ma nagrań w projekcie), pętle bez trzasku. Rzeka: źródło 3D przesuwa się do najbliższego punktu rzeki. Wodospady: źródło 3D przy każdym. Wiatr, ptaki, żaby, świerszcze: głośność z tego, co jest wokół kamery (siatka 9×9 na ok. 90 m) i z pory dnia. Sowa: pojedyncze pohukiwania nocą w lesie.
- Sprawdzone w Unity (bez słuchania, tylko głośności): las o 7:00 ptaki 0,38, o 13:00 0,18, nocą 0 i sowa się odzywa; bagno o 20:00 żaby 0,40, w południe 0,10; łąka nocą świerszcze; 500 m nad ziemią tylko wiatr; wodospad na mapie 3 gra. Brzmienia nie były słuchane — do oceny przez gracza.

## 2026-12-11 — Ptaki w lesie słychać tylko z bliska

- Gracz: ptaki ma być słychać dopiero, gdy kamera jest blisko nich.
- `AmbientSound.cs`: śpiew ptaków nie jest już tłem słyszanym wszędzie, gdzie wokół jest las. To źródło 3D w najbliższym kamerze miejscu lasu (szukane co 10 m do ok. 100 m), na wysokości koron, przesuwane płynnie. Głośność spada liniowo: pełna do 15 m, zero od 110 m.
- Sprawdzone w Unity (głośności): kamera 20 m nad lasem ~0,38, 60 m ~0,25, 150 m i wyżej cisza.

## 2026-12-11 — Ciszej ptaki w lesie i rzeka

- Gracz: trochę ściszyć ptaki i rzekę.
- `AmbientSound.cs`: głośność ptaków w lesie 0,4 -> 0,28, rzeki 0,55 -> 0,4 (obie ok. 30% ciszej). Tylko zmiana liczb, bez sprawdzania w Unity.

## 2026-12-11 — Drzewa dokładniejsze, różnorodne i w niejednolitych kolorach

Gracz: styl drzew się podoba, ale mają być dokładniejsze, bardziej różnorodne i nie w jednolitych kolorach. Wybrał sposób A (kolor zapisany w bryle, kilka wersji kształtu, odcień każdego drzewa). Projekt: `docs/superpowers/specs/2026-12-11-drzewa-design.md`, plan: `docs/superpowers/plans/2026-12-11-drzewa.md`.

- **Odcień w bryle i paleta** (`VegetationView.cs`, `Vegetation.shader`, `VegetationWind.hlsl`): `MeshBuilder` zapisuje odcień każdego wierzchołka w UV (jasność i barwa: żółtawa albo sinawa). Materiały drzew mają paletę 32×32 (`BuildTonePalette`), którą shader mnoży przez kolor. Krzaki, kamienie i rośliny mokradeł nie mają palety, więc wyglądają jak dotąd.
- **Odcień każdego drzewa** liczony w shaderze z położenia drzewa (`OsadaTreeTone`): los dla każdego drzewa i łagodne płaty co ok. 60–75 m. Tylko na koronach, siła `CrownTint` = 1,6 (przy 1 różnice były prawie niewidoczne).
- **Cieniowanie w drzewie:** wierzch bryły jaśniejszy, spód ciemniejszy, dolne bryły korony ciemniejsze, pień ciemnieje u dołu. Bryły korony różnią się odcieniem.
- **3 wersje kształtu na gatunek** (świerk, liściaste, wierzba, olcha, samotne, brzoza). Wersja wynika z położenia drzewa, więc los widoku i reszta lasu się nie zmieniają. Powalone drzewa i drzewa na śniegu też mają wersje.
- **Więcej szczegółu z bliska:** korona liściastych z bryły środkowej, 3–5 dużych i 3–5 drobnych brył oraz 2–4 konarów; wierzba ma drobne bryły zwisające nisko; świerk ma 5 pięter igliwia (było 3), każde lekko obrócone i przesunięte. Trójkąty na pierwszym poziomie: świerk 57 -> 95, liściaste 258 -> 462, wierzba 338 -> 482, samotne 433 -> 565, brzoza 478 -> 494, olcha 178 -> 374. Dalsze poziomy bez zmian.

### Sprawdzone
- Unity: kompilacja C# i shadera bez błędów i ostrzeżeń.
- Zrzuty z gry (mapa 475646, południe i 17:17): las z bliska (widać konary, jaśniejsze wierzchy i różne odcienie drzew), ze średniej wysokości (las cętkowany kępami), z góry, świerk na śniegu. Kolory nie są pstrokate, wieczorem też wyglądają dobrze.
- Nie sprawdzone: liczba klatek na sekundę, powalone drzewa z bliska, okolica za granicą mapy.

Co można zmienić: siłę odcienia każdego drzewa (`CrownTint` w `VegetationView.cs`), rozrzut i wielkość płatów (`OsadaTreeTone` w `VegetationWind.hlsl`), cieniowanie w bryle (`CrownGradient`, `TrunkGradient`, `BlobToneSpread`, `BlobHueSpread`, `InnerShade`), liczbę brył i konarów (wywołania `Crown` w `BuildDeciduous` itd.).

### Poprawki po przeglądzie
- Z daleka korona była o ok. 20–35% węższa niż z bliska i przesunięta w bok, więc przy 160 m drzewo „skakało”. Teraz bryły dalszych poziomów są liczone z obrysu wszystkich brył bliskiego poziomu: środek i wysokość się zgadzają, szerokość z dokładnością do ok. 10% (pomiar brył w Unity przed i po poprawce).
- Korona z wielu brył wystawała ponad obszar, którym sprawdzamy, czy kwadrat lasu jest w kadrze. Dodany zapas 30%.
- Zabezpieczenie przed dzieleniem przez zero w cieniowaniu stożka (dziś żaden stożek nie ma zerowej wysokości).
- Zostawione, jak są: przy skrajnych drzewach odcień dochodzi do brzegu palety (płaski kolor, bez błędu); powalone drzewo ma jaśniejszy bok zamiast wierzchu; 3 wersje to do 3 razy więcej wywołań rysowania dla drzew.

## 2026-12-11 — Spokojna rzeka, ptaki z przerwami, ciszej

- Gracz: rzeka brzmi jak rwąca, a większość płynie spokojnie — zmienić i ściszyć; ptaki ściszyć, żeby nie było ich słychać ciągiem, tylko z losowymi przerwami, i dodać więcej ptaków; wiatr też ściszyć.
- Rzeka: nowy dźwięk, czyli niski, miękki szmer (filtr ok. 650 Hz zamiast 2400 Hz) i rzadkie, delikatne pluski w małych skupiskach. Głośność 0,4 -> 0,25.
- Ptaki: zamiast jednej pętli z wieloma głosami są pojedyncze krótkie śpiewy 9 gatunków (zięba, kos, bogatka, kukułka, rudzik, strzyżyk, grzywacz, drozd śpiewak, bębnienie dzięcioła), po 2 odmiany. Każdy śpiew dochodzi z losowego miejsca w koronach blisko kamery, z lekko zmienioną wysokością. Śpiewają najwyżej 3 naraz, między śpiewami są losowe przerwy, a co ok. czwarty raz cisza na 12–30 s. Głośność 0,28 -> 0,2.
- Wiatr: głośność 0,45 -> 0,28.
- Sprawdzone w Unity (w trybie edycji, bo gra nie chciała się uruchomić przy edytorze w tle), na 10 minutach: o 7:00 81 śpiewów (przerwy między początkami 1,9–29 s, mediana 4 s), o 13:00 43 (mediana 12,5 s), nocą 0; słychać wszystkie 9 gatunków. Brzmień nie słuchałem.
- „Więcej ptaków” zrozumiałem jako więcej rodzajów głosów, a nie więcej ptaków widocznych w grze.

## 2026-12-11 — Cichszy i naturalniejszy wiatr

- Gracz: jeszcze bardziej ściszyć wiatr i zrobić go bardziej realistycznym i naturalnym.
- `AmbientSound.cs`: nowy dźwięk wiatru. Zamiast regularnych podmuchów z sinusów siła wiatru zmienia się nieregularnie: dąży do losowego celu zmienianego co 1,5–6 s, rośnie szybciej, niż gaśnie, i lekko drga. Szum jest niski i miękki (dwa filtry, 160–680 Hz zależnie od siły), w podmuchu dochodzi cichy szelest, a w najsilniejszych ledwie słyszalne zawodzenie. Pętla 24 s z 2 s przenikania. Głośność 0,28 -> 0,16.
- Sprawdzone w Unity: brak błędów, siła w kolejnych sekundach od 0,05 do 0,19, płynnie. Próbka zapisana do odsłuchu (wind.wav w scratchpadzie).

## 2026-12-11 — Lepsze krzaki i uschnięte drzewa

Gracz: lepsze modele krzaków, więcej rodzajów i rozmiarów, potem lepsze modele uschniętych drzew. Wszystko w `Assets/Scripts/View/VegetationView.cs`, ten sam styl kanciastych brył i te same odcienie co drzewa (paleta, odcień każdej kopii).

### Krzaki
- **8 rodzajów, każdy w 3 wersjach kształtu** (wersja z położenia krzaka):
  - leszczyna (liściasta kopuła z kilku brył, jak korona drzewa),
  - głóg i tarnina (białe kwiaty na wierzchu),
  - dzika róża (różowe kwiaty, gałęzie lekko zwisają),
  - jałowiec (sinawy stożek z wystającymi kępami igieł: smukły, stożkowy albo z dwoma wierzchołkami),
  - kosodrzewina na halach (niska, płożąca się kępa na krótkich konarach),
  - krzewinki na halach (kobierzec drobnych kępek),
  - podrost w gęstym lesie: młode świerki i buki, 2–4 m.
- **Gdzie rosną:** miejsca krzaków się nie zmieniły (ten sam los), zmienił się tylko rodzaj. Na łąkach ok. 40% krzaków kwitnie, na skraju lasu ok. 20%. W gęstym lesie ok. połowa to podrost (świerczki wyżej i w iglastym lesie, buczki niżej). Jałowce jak dotąd wyżej i na zboczach. Na hali płaty kosodrzewiny, między nimi krzewinki.
- **Rozmiary:** co ok. czternasty krzak (poza halą i podrostem) jest duży i stary, 1,6 raza większy. Rodzaj i wielkość wynikają z położenia (`Hash01`), więc reszta widoku się nie zmienia.
- **Ile:** na mapie 475646 ok. 19 tys. leszczyn, 4 tys. głogów, 2,8 tys. róż, 13,5 tys. jałowców, 1,3 tys. kosodrzewin (przed ostatnią zmianą progu), 0,8 tys. krzewinek, 3,1 tys. młodych drzewek.
- **Trójkąty z bliska (do 70 m):** leszczyna 280, głóg i róża 460, jałowiec 124, kosodrzewina ok. 160, krzewinki 140, świerczek 50, buczek 248 (dawny krzak: ok. 180). Dalej 15–120.

### Uschnięte drzewa (każdy rodzaj w 3 wersjach)
- **Złamany pień:** krzywy pień z kilku odcinków, jaśniejszy u góry. Wersje: z hubami (jasne półki grzybów na boku), z kikutami gałęzi, z długą drzazgą na złamaniu.
- **Martwe drzewo z gałęziami:** krzywy pień, 5–7 gałęzi w spirali, wygiętych w górę albo w dół, z gałązkami. Co trzecia gałąź złamana. Z daleka zostają najdłuższe gałęzie, więc obrys się nie zmienia.
- **Kłoda:** lekko wygięta, z kikutami gałęzi i płatami mchu na wierzchu. Wersje: z wyrwaną bryłą korzeni, omszała z wieloma kikutami, z obydwoma końcami złamanymi (drzazgi). Tak samo wyglądają powalone kłody w lesie.
- **Pniak:** wersje złamany (poszarpany wierzch), ścięty piłą (jasny przekrój, niższy), spróchniały i omszały. 3–5 korzeni.
- Drewno ma odcienie jak pnie drzew, każdy pień trochę inny. Nowy materiał: mech (`MossColor`).

### Sprawdzone
- Unity: kompilacja bez błędów i ostrzeżeń; liczby trójkątów zmierzone w grze.
- Zrzuty z gry (mapa 475646, południe): łąka z leszczyną, głogiem i różą; hala z jałowcami i kosodrzewiną; bagno z uschniętymi drzewami z daleka i z bliska; pniak.
- Poprawione po zrzutach: jałowce wyglądały jak stosy kamieni (teraz stożek z kępami); kosodrzewina i krzewinki były płaskie jak skorupki i ginęły w trawie (teraz wyższe i jaśniejsze); między odcinkami krzywego pnia prześwitywała szpara; mech chował się w kłodzie.
- Nie sprawdzone: liczba klatek na sekundę. Więcej rodzajów i wersji to więcej wywołań rysowania (krzaki: do ok. 24 grup zamiast 2). Młodych drzewek nie widziałem z bliska (są rzadkie). Kwiaty są przez cały rok, także jesienią i zimą.
- Próbne krzaki ustawione zwykłym `MeshRenderer` są różowe: shader roślin działa tylko przy rysowaniu hurtowym. W grze to nie przeszkadza.

Co można zmienić: kolory (`HawthornColor`, `RoseFlower`, `JuniperColor`, `DwarfPineColor`, `HeathShrubColor`, `MossColor` …), udział rodzajów i rozmiary (`AddBushes`: `flowering`, `big`, progi `roll`), kształty (`BuildLeafyBush`, `BuildJuniper`, `BuildSnag`, `BuildLog` …).

## 2026-12-13 — Dźwięki usunięte z gry

- Gracz: całkowicie usunąć dźwięki z gry.
- Usunięty `AmbientSound.cs` (rzeka, wodospad, wiatr, ptaki w lesie, żaby, świerszcze, sowa) i jego wywołania w `GameBootstrap.cs`. W grze nie ma już żadnego źródła dźwięku. Kod da się przywrócić z historii gita (commit e67e754).
- W specyfikacji opis dźwięków zostaje, z dopiskiem, że są usunięte.
- Sprawdzone w Unity: kompilacja bez błędów.

## 2026-12-13 — Nowy styl, etap 1: ciepłe światło, kremowa mgiełka, łagodna obróbka obrazu

- Gracz wybrał styl „wersja 3”: kształty jak w Diplomacy is Not an Option, światło i kolory jak w Foundation. Projekt: `docs/superpowers/specs/2026-12-13-styl-grafiki-design.md`, plan: `docs/superpowers/plans/2026-12-13-styl-grafiki.md`, obraz wzorcowy: `docs/obrazy/styl-wzor-3.png`. Faktura terenu zostaje (decyzja gracza).
- Praca idzie na gałęzi `styl-grafiki`.
- **Co się zmieniło (tylko za dnia; noc, świt i zmierzch jak dotąd):**
  - słońce cieplejsze, złotawe (`SkyView.SunLight`),
  - światło otoczenia ciepłoszare zamiast niebieskiego, więc cienie nie są sine (`AmbientSky`),
  - cienie słabsze, siła 0,75 zamiast 1,
  - horyzont i mgiełka kremowo-szare zamiast niebieskich, niebo w zenicie bardziej przygaszone (`Horizon`, `Zenith`, barwa mgiełki w `SkyView.Update`),
  - obróbka obrazu (`GameBootstrap.SetupPostProcessing`): neutralne tony zamiast filmowych ACES, ciepły filtr, trochę więcej nasycenia, mocniejsza poświata.
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty na mapie 475646 w południe (nisko przy lesie i z wysokości kamery) i o świcie przed i po zmianie. Pierwsza wersja nieba była za szara, więc dodałem mu błękitu. Świt nie jest wyprany. Łąki z wysoka są teraz trochę za żółte; to poprawi etap 2 (paleta terenu).
- **Co można zmienić:** wartości kluczy barw w `SkyView` i parametry obróbki obrazu w `GameBootstrap`.

## 2026-12-13 — Nowy styl, etap 2: oliwkowa paleta terenu, cieplejsza skała, kremowy śnieg

- **Co się zmieniło:**
  - łąki chłodniejsze i bardziej zielone, bo po ociepleniu światła w etapie 1 wpadały w żółć (`MapView`: żyzna, mokra, sucha łąka, wrzosowisko, hala, piarg),
  - skała w stronę ciepłej szarości: granit, wapień i łupek (piaskowiec prawie bez zmian, już był ciepły),
  - śnieg kremowobiały zamiast niebieskawego,
  - drobna faktura trawy, ziemi, skały, śniegu i żwiru ok. 40% spokojniejsza (`GroundTextures`); ciemne spoiny skały zostają wyraźne, tylko trochę jaśniejsze,
  - kwiaty przygaszone o ok. 15% (`Flowers.shader`),
  - woda cieplejsza i bardziej zielonkawa (`Water.mat`, wartości domyślne w `Water.shader`).
- **Jak mierzyłem:** średni kolor łąki na zrzucie w słońcu. Wzorzec ma zieleń ok. 1,12 raza mocniejszą od czerwieni. Po etapie 1 było 1,06 (za żółto), teraz 1,14–1,21. Hale w górach w pierwszej próbie wyszły jaskrawe jak limonka, więc je przygasiłem.
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty łąki, lasu, gór i rzeki na mapie 475646. Testy symulacji 54/54.
- **Co można zmienić:** kolory gruntów w `MapView.GroundColor`/`ScreeColor`/`AlpineColor`, skały w `Granite`/`Limestone` i w przypadku Beskidów, kontrast faktury w `GroundTextures`.

## 2026-12-13 — Nowy styl, etap 3: drzewa z dużych, kanciastych mas

- **Co się zmieniło:** korony drzew liściastych są z kilku dużych mas zamiast wielu drobnych brył, jak w Diplomacy is Not an Option. Sylwetka drzewa jest czytelna z wysoka, a kanty wyraźne.
  - drzewo liściaste: duża masa w środku, 2–3 boczne i mała na szczycie,
  - samotne drzewo na łące: 5–6 mas, szeroko i nisko,
  - wierzba: spłaszczone masy nawisające nisko po bokach,
  - olcha: wąska korona z mas jedna nad drugą,
  - brzoza: trzy wąskie masy przesunięte w bok, między nimi widać biały pień,
  - świerk: 3–4 kanciaste piętra zamiast 5.
- Sąsiednie masy różnią się jasnością, a wyższe są jaśniejsze, więc korona ma wyraźne płaszczyzny światła. Pnie są ok. 1,3 raza grubsze. Każdy gatunek ma dalej 3 wersje kształtu, a z daleka te same proste bryły co wcześniej.
- **Wydajność:** z bliska drzewa mają 10–35% mniej trójkątów (np. drzewo liściaste 442 zamiast 462, świerk 74 zamiast 95). Nad gęstym lasem 156 klatek na sekundę, przed zmianą 159 (różnica w granicach pomiaru).
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty łąki z lasem i lasu z góry na mapie 475646. Testy symulacji 54/54.
- **Co można zmienić:** układ mas w `BuildDeciduous`, `BuildSolitary`, `BuildWillow`, `BuildAlder`, `BuildBirch`; różnice jasności mas w `MassToneStep` i `MassTopLight`.
- Krzaki, uschnięte drzewa i kamienie zostają na etap 4.

## 2026-12-13 — Nowy styl, etap 3b: drzewa z ostrych brył

- **Skąd zmiana:** gracz chciał nowy model drzew pasujący do połączenia Foundation i Diplomacy is Not an Option. Pokazałem 4 wersje na tej samej łące: fasetowane kule, miękkie chmurki, ostre bryły i warstwy. Gracz wybrał **ostre bryły** (wersja 3). Potem sprawdziliśmy jeszcze trzy odmiany z pełniejszymi, wypukłymi bryłami, ale gracz został przy wersji 3 bez zmian.
- **Co się zmieniło:**
  - masy korony to niepodzielone dwudziestościany (20 dużych ścian) z mocno nierówną powierzchnią, każdy losowo obrócony; wcześniej raz podzielone i prawie gładkie,
  - masy wyraźnie spłaszczone (np. szeroka korona samotnego drzewa, wierzby) obracają się tylko wokół pionu, żeby nie stawały dęba,
  - świerk: trzy (w jednej wersji cztery) pięcioboczne ostrosłupy piętrami zamiast siedmiobocznych stożków,
  - korona z daleka też z ostrych brył, żeby przy przejściu nie zmieniała charakteru.
- Układ mas każdego gatunku został z etapu 3, bo był już prawie taki jak na podglądzie.
- **Wydajność:** z bliska ok. 3 razy mniej trójkątów (drzewo liściaste 122–142 zamiast 362–442, samotne 165–185, brzoza 154, świerk 45–55 zamiast 60–74). Nad gęstym lasem 129 klatek na sekundę; ten sam pomiar na kodzie sprzed zmiany, w tym samym stanie edytora, dał 130 (wcześniejsze 156 to inny stan edytora).
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty łąki z lasem i lasu z góry na mapie 475646. Testy symulacji 54/54.
- **Co można zmienić:** nierówność mas w `MassRoughness`, zasada obracania w `MassCrown`, piętra świerka w `BuildConifer`.

## 2026-12-13 — Krzaki dopasowane do terenu

- **Skąd zmiana:** gracz pokazał zrzut, na którym duże krzaki na zboczu wisiały nad ziemią po stronie spadku.
- **Przyczyna:** krzak stawał na wysokości terenu w swoim środku. Szeroki krzak (do ok. 5,5 m) na zboczu miał więc dolny brzeg wysoko nad ziemią.
- **Co się zmieniło (`OnGround` w `VegetationView`):**
  - spód krzaka idzie za pochyłością terenu: krzak jest ścięty wzdłuż zbocza, ale nie przechylony, więc gałęzie i pień podrostu dalej rosną pionowo;
  - gdy teren pod koroną jest pofalowany (wklęsły), krzak jest wkopany tak, żeby żaden z 8 punktów na brzegu korony nie odstawał od ziemi.
- Dotyczy wszystkich krzaków, krzewinek, kosodrzewiny i podrostu. Drzewa bez zmian.
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty krzaków na zboczu przy skraju lasu i nad rzeką na mapie 814164.
- **Co można zmienić:** zasięg korony (`r`) i głębokość osadzenia w `OnGround`.

## 2026-12-13 — Buk, jesion i klon w lesie liściastym

- **Skąd zmiana:** gracz chciał w lesie liściastym klony, jesiony i buki. Na liście pomysłów był już ich opis (wygląd i miejsca), według niego to zrobiłem.
- **Symulacja:** trzy nowe rodzaje drzew (`TreeKind.Beech`, `Ash`, `Maple`), dopisane przed uschniętymi, więc testy „żywe drzewo = rodzaj przed `DeadSnag`” dalej działają. `MapGenerator.ChooseBroadleaf` wybiera gatunek z położenia drzewa (z hasha, a nie z losu mapy), więc miejsca i wielkości drzew się nie zmieniły:
  - buk płatami (buczyny) na zboczach wzgórz i nisko w górach,
  - jesion w wilgotnych dolinach (mokra łąka, mokradło albo woda w promieniu ok. 25 m), pojedynczo w nizinach,
  - klon pojedynczo i w małych grupkach, częściej na skraju lasu,
  - reszta to dąb (`Deciduous`).
- **Wygląd (`VegetationView`):** każdy gatunek w stylu ostrych brył i w 3 wersjach:
  - buk: jasnoszary, gładki pień (osobny materiał) i gęsta, kopulasta korona (ok. 12 m),
  - jesion: wysoki, prosty, szarawy pień i ażurowa korona z małych mas, jaśniejsza i mocniej drżąca (ok. 13 m),
  - klon: krótszy, gruby pień i szeroka, okrągła, ciemniejsza korona (ok. 9,5 m).
- **Ile:** na mapach 814164, 475646 i 12345 las liściasty to ok. 65% dębów, 16% klonów, 9% buków i 9% jesionów.
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty skraju lasu z bukiem, jesionem i klonem (mapa 106638). Ta sama mapa z tego samego ziarna (1, 777, 99999), łęg tylko na mokrej łące, mapy przechodzą sprawdzenie grywalności. Pełnego zestawu testów nie uruchomiłem: Test Runner nie ruszył przy edytorze w tle.
- **Na później:** mniej krzaków pod bukami (krzaki nie wiedzą dziś, jakie drzewo nad nimi rośnie), jesienne kolory każdego gatunku.
- **Co można zmienić:** progi w `ChooseBroadleaf`, kształty w `BuildBeech`, `BuildAsh`, `BuildMaple`, kolory `BeechLeafColor`, `AshLeafColor`, `MapleLeafColor`.

## 2026-12-13 — Modele drzew z Meshy w projekcie

- **Co się zmieniło:** gracz wygenerował w Meshy modele drzew w stylu ostrych brył. Leżą w `Assets/Models/Trees`, w folderach gatunków: Swierk, Lisciaste, Samotne, Wierzba, Olcha, Brzoza, Buk, Klon, Jesion. Nazwy plików mówią, który to model (np. `olcha_4_wielopniowa`), każdy ma teksturę `.png` o tej samej nazwie.
- Pierwsze modele miały 4–16 tys. trójkątów (obecne drzewa ok. 140). Po Remesh w Meshy 20 modeli ma 478–1196 trójkątów, wszystkie z całym pniem.
- **Odrzucone:** klon kopuła po Remesh (pognieciona korona; wzięta wersja wygenerowana od nowa) i dąb odmiana po Remesh (wzięta nowsza wersja); `buk_2_szeroka_kopula` i `klon_3_szeroki` mają płetwy w koronie po Remesh, których automatyczna naprawa nie usunęła, więc gracz zdecydował je usunąć. Oryginalne archiwa i odrzucone modele są w `Meshy_archiwa` (poza gitem).
- **Jeszcze ciężkie (do Remesh):** `lisciaste_1_klasyczne`, `lisciaste_2_pochylone`, `samotne_1_dab`, `wierzba_1_klasyczna` (13–15 tys. trójkątów).
- **Gra ich jeszcze nie używa.** Do zrobienia: wczytanie modeli w miejsce brył z kodu, ujednolicenie skali i obrotu (Meshy zapisuje je obrócone i w skali 100), kolory z palety gry, prostsze bryły z daleka.

## 2026-12-13 — Drzewa z modeli Meshy w grze

- **Co się zmieniło:** drzewa w grze to teraz modele z Meshy, a nie bryły budowane w kodzie. Modele przeniosłem do `Assets/Resources/Trees`, żeby gra mogła je wczytać.
- **Losowanie wersji (decyzja gracza):** gdy gatunek ma kilka modeli, każde drzewo dostaje losowo jeden z nich, np. olcha jeden z 4, świerk jeden z 4, brzoza jeden z 3. Los zależy od położenia drzewa, więc ta sama mapa zawsze wygląda tak samo. Każdy model wypada równie często.
- **Wielkość:** każde drzewo dalej ma swoją wielkość (wiek, skraj lasu, wysokość w górach). Model jest sprowadzany do wysokości 1 i skalowany tak jak dawne bryły. Proporcje są modelu, ale szerokość jest najwyżej o 1/4 większa od dawnej szerokości gatunku; szersze modele (np. świerki z Meshy) są ściskane w poziomie, żeby odstępy w lesie się zgadzały.
- **Kolory:** pień i korona rozpoznawane po kolorze tekstury i malowane kolorami gry: odcienie gatunków, śnieg w górach, cętkowany las. Z tekstury zostaje tylko jasność (cienie i prześwity). U wierzby próg liści jest niższy, bo ma srebrzyste, prawie szare liście (inaczej korona miała brązowe łaty). Kępki trawy pod pniem z modeli są usuwane.
- **Z daleka** (od 160 m) dalej proste bryły: korona w obrysie modelu, świerk jako ostrosłupy.
- **Pominięte:** 4 ciężkie modele (`lisciaste_1`, `lisciaste_2`, `samotne_1_dab`, `wierzba_1`, 13–15 tys. trójkątów) gra pomija z ostrzeżeniem w konsoli. Liściaste mają więc 2 wersje, samotne drzewo i wierzba po 1. Po Remesh w Meshy wejdą same.
- **Wydajność:** las z góry (mapa 475646, to samo miejsce, ten sam edytor): stare bryły 108 kl./s, modele 81 kl./s, czyli ok. 1/4 wolniej. Z bliska drzewo ma 500–1200 trójkątów zamiast ok. 140.
- **Sprawdzone:** zrzuty lasu z góry i brzegu rzeki z łęgiem, wszystkie 20 modeli obejrzane z bliska i z daleka, testy symulacji 54/54, konsola bez błędów od drzew.
- **Na później:** środkowy poziom szczegółów z samego modelu (dziś przejście na proste bryły jest od razu na 160 m), jeśli spadek fps będzie przeszkadzał.
- **Co można zmienić:** `MaxModelWidth`, `MaxModelTriangles`, `ModelToneContrast` w `VegetationView.Models.cs`; proporcje gatunków w konstruktorze `VegetationView`.

## 2026-12-13 — Las rzadszy

- **Skąd zmiana:** w grze są nowe modele drzew (z Meshy), szersze od dawnych brył. Gracz chciał, żeby lasy i drzewa w ogóle nie pojawiały się tak gęsto.
- **Co się zmieniło (tylko symulacja, `MapGenerator.PlaceTrees`, `MapBackdrop`, `Woodland`):**
  - w gęstym lesie ok. 0,5 drzewa na kwadrat 4×4 m (było 0,8), na skraju 0,2 (było 0,3); skupiska i prześwity zostały,
  - drzewo lasu nie stanie bliżej niż 3,5 m od drzewa w sąsiednim kwadracie, więc nie ma już par pni tuż obok siebie,
  - las za granicą mapy tak samo rzadszy (0,45 i 0,17 zamiast 0,7 i 0,25),
  - kępy świerków na halach rzadsze (0,16 zamiast 0,25 na kwadrat 5×5 m).
- Los zużywany jest tak samo jak wcześniej, więc polany, kamienie, krzaki i samotne drzewa na łąkach są tam, gdzie były. Gatunki z położenia, więc proporcje gatunków bez zmian.
- **Ile:** na mapie 814164 ok. 25 tys. żywych drzew zamiast ok. 50 tys. (świerki 21,7 tys. → 10,3 tys., dęby 12,6 tys. → 6,1 tys.).
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty lasu z boku i z góry (mapa 794008): korony stoją osobno, między nimi widać ziemię. Na mapach 1, 777, 99999 i trzech innych: ta sama mapa z tego samego ziarna, łęg tylko na mokrej łące, mapy przechodzą sprawdzenie grywalności. Pełnego zestawu testów nie uruchomiłem (Test Runner nie rusza przy edytorze w tle).
- **Co można zmienić:** progi 0,5 i 0,2 oraz `MinTreeGap` w `PlaceTrees`.

## 2026-12-15 — 10 nowych świerków z Meshy

- **Co się zmieniło (decyzja gracza):** gracz wygenerował w Meshy 10 wersji świerka z teksturami. Zastąpiły one 4 dotychczasowe świerki, a każdy świerk w lesie dostaje losowo jedną z 10 wersji.
- Pliki w `Assets/Resources/Trees/Swierk`, nazwy według wersji: `swierk_01_klasyczny`, `02_smukly`, `03_mlody`, `04_wygiety_wiatrem`, `05_stary`, `06_zlamany_czubek`, `07_nierowne_pietra`, `08_gorski`, `09_zwisajace_galezie`, `10_asymetryczny`. Mają 1016–1048 trójkątów, asymetryczny 2930 (w limicie 3000).
- Stare świerki i archiwa zip z Meshy przeniesione do `Meshy_archiwa` (poza gitem). Dodatkowe mapy z Meshy (normal, roughness, metallic) gra pomija.
- **[propozycja Claude] Import bez klikania:** reguła importu (`Assets/Editor/TreeModelImport.cs`) sama ustawia modelom i teksturom w `Assets/Resources/Trees` odczyt dla gry i wyłącza materiały z modelu. Wystarczy wrzucić parę `.fbx` + `.png` do folderu gatunku.
- **[propozycja Claude] Równe losowanie:** wersja wybierana z liczby 0–2519, która dzieli się przez każdą liczbę od 1 do 10, więc przy 1–10 modelach gatunku każdy wypada równie często (wcześniej przy 10 modelach dwa wypadałyby dwa razy częściej).
- **Sprawdzone w Unity:** wszystkie 10 świerków obejrzane z bliska i z daleka (pień brązowy, igły zielone, stoją pionowo), zrzut lasu świerkowego na mapie 475646, konsola bez błędów.

## 2026-12-15 — 5 samotnych dębów z Meshy

- **Co się zmieniło (decyzja gracza):** gracz dodał 5 nowych dębów na łąki: `samotne_01_kopula`, `02_parasol`, `03_prastary`, `04_wiatrem`, `05_dwa_konary` (923–1000 trójkątów). Razem ze starszym `samotne_2_dab_odmiana` samotne drzewo ma teraz 6 wersji, losowanych równo.
- Ciężki `samotne_1_dab` (13 tys. trójkątów, gra i tak go pomijała) i archiwa zip przeniesione do `Meshy_archiwa`.
- Reguła importu zadziałała sama: modele od razu czytelne dla gry, bez ręcznych ustawień.
- **Plik z promptami** `docs/meshy-prompty-drzewa.md` ma teraz tabelę postępu i znacznik ✅ przy drzewach, które są już w grze (świerk 10/10, samotny dąb 5/10).
- **Sprawdzone w Unity:** wszystkie wersje samotnego dębu obejrzane z bliska i z daleka (pień i konary brązowe, korona zielona), konsola bez błędów.

## 2026-12-15 — Drzewa nie wiszą na zboczach

- **Skąd zmiana:** gracz pokazał zrzut samotnego dębu na zboczu, któremu korzenie po stronie spadku wisiały w powietrzu.
- **Przyczyna:** drzewo stawało na wysokości terenu w osi pnia. Nowe modele z Meshy mają szeroko rozłożone korzenie, więc na zboczu ich dolna strona odstawała od ziemi.
- **Co się zmieniło (`FootHeight` i `RootReach` w `VegetationView`):** drzewo stoi na najniższym punkcie terenu pod korzeniami (środek i 8 punktów na okręgu o promieniu ok. 1/5 szerokości gatunku, skalowanym z wielkością drzewa). Po stronie wzniesienia korzenie chowają się w zboczu, pień rośnie dalej pionowo. Dotyczy wszystkich stojących drzew, także uschniętych pni i pniaków; leżące kłody i powalone drzewa układały się po terenie już wcześniej.
- **Sprawdzone w Unity:** kompilacja bez błędów, zrzuty samotnego dębu na zboczu i drzew na stromym skraju lasu (mapa 37839).
- **Co można zmienić:** promień korzeni w `RootReach` (szerokości gatunków i mnożnik 0,2).

## 2026-12-28 — Usunięte ciężkie modele drzew

- **Co się zmieniło (decyzja gracza):** modele powyżej 3000 trójkątów usunięte z projektu: `lisciaste_1_klasyczne` (13 571), `lisciaste_2_pochylone` (14 719), `wierzba_1_klasyczna` (15 240) i odłożony wcześniej do archiwum `samotne_1_dab` (13 231).
- Las wygląda tak samo, bo gra i tak te modele pomijała. Znikają za to ostrzeżenia w konsoli przy starcie.
- W grze zostało 31 modeli, najcięższy to `swierk_10_asymetryczny` (2930). Drzewa liściaste mają 2 wersje, wierzba 1.
- **Sprawdzone w Unity:** każdy gatunek ma co najmniej jeden model, żaden nie przekracza 3000 trójkątów. Modele da się odzyskać z historii gita.

## 2026-12-28 — 13 nowych drzew z Meshy

- **Co się zmieniło (decyzja gracza):** gracz dodał 13 modeli, gra losuje je razem z dotychczasowymi:
  - 9 dębów do lasu liściastego: `lisciaste_01`–`08` i `lisciaste_10_jajowaty`. Las liściasty ma teraz 11 wersji dębu (z 2 starszymi) zamiast 2.
  - 3 samotne dęby: `samotne_06_zwarty`, `07_ulamany_konar`, `10_wysoki_pien`. Samotne drzewo ma 9 wersji.
  - 1 wierzba płacząca: `wierzba_01_placzaca`. Wierzba ma 2 wersje.
- Modele mają 847–1028 trójkątów, tylko `lisciaste_10_jajowaty` 2630 (w limicie 3000).
- `docs/meshy-prompty-drzewa.md`: postęp świerk 10/10, dąb 9/10 (brakuje 9), samotny dąb 8/10 (brakuje 8 i 9), wierzba 1/10. Numer `samotne_06` dobrany po kolejności generowania, bo paczka miała ogólną nazwę „meadow oak".
- Paczki zip przeniesione z folderu `drzewa` do `Meshy_archiwa/drzewa_2026-12-28` (poza gitem).
- **Sprawdzone w Unity:** wszystkie modele przerobione kodem gry i obejrzane z bliska i z daleka (pień brązowy, korona zielona, stoją pionowo). Bez zrzutu z samego lasu i bez pomiaru fps, bo gra była włączona i jej nie zatrzymywano.

## 2026-12-28 — Jesion bez zielonych łat na pniu

- **Co było źle (zgłosił gracz):** pień modelu `jesion_2_pochylony` był w połowie zielony. Kora na teksturze jest szara z lekkim żółtawym odcieniem i gra brała część ścian za liście.
- **Naprawa:** jesion ma własny próg barwy liści (`leafHue: 0.25`). Kora ma barwę 0,10–0,20, liście od 0,35, więc podział jest pewny. Kępka trawy pod pniem dalej jest usuwana, osobnym warunkiem.
- Przy okazji korona tego jesionu z daleka ma właściwy kształt (wcześniej sięgała prawie do ziemi, bo gra liczyła do niej łaty na pniu).
- **Sprawdzone w Unity:** oba jesiony z czterech stron i z daleka, pozostałe drzewa liściaste z bliska (pnie bez zielonych łat), konsola bez błędów.

## 2026-12-28 — Kolejne 13 drzew: olchy, brzozy i wierzby

- **Co się zmieniło (decyzja gracza):** gracz dodał folder, w którym były też drzewa dodane wcześniej. 13 paczek było identycznych z tymi w grze i zostało pominiętych, 13 nowych weszło do gry:
  - olcha: `01_klasyczna`, `02_wygieta`, `03_dojrzala`, `04_wielopniowa`, `05_wysoka`, `06_mloda` (razem ze starszymi 10 wersji),
  - brzoza: `01_klasyczna`, `02_pietrowa`, `06_wysoka_waska`, `07_mloda` (razem 7 wersji),
  - wierzba: `03_nad_woda`, `04_szeroka_niska`, `05_wielopniowa` (razem 5 wersji).
- Modele mają 726–1234 trójkąty. Paczka `willow_tree_1200_tris` miała ogólną nazwę; to `wierzba_03_nad_woda`, bo wyraźnie się pochyla.
- **Naprawione: czarny pas na pniu brzozy.** Pnie nowych brzóz mają kilka wysokich ścian, a czarne kreski kory są tylko na teksturze. Gra patrzyła na kolor w środku ściany i malowała na czarno całą. Teraz ściana jest czarną plamą dopiero, gdy ciemna jest jej większa część (`BarkMark` w `VegetationView.Models.cs`).
- **Skutek uboczny:** nowe brzozy mają gładki biały pień bez czarnych kresek, bo gra nie używa tekstur drzew. Starsze `brzoza_1` i `brzoza_2` mają kreski, bo są u nich osobnymi ścianami.
- `docs/meshy-prompty-drzewa.md`: olcha 6/10, brzoza 4/10, wierzba 4/10.
- **Sprawdzone w Unity:** nowe drzewa z bliska w kolorach gry, zrzut lasu nad rzeką z brzozami, olchami i wierzbami (mapa 75826), konsola bez błędów. Bez pomiaru fps.

## 2026-12-28 — Czarne kreski na pniach brzóz

- **Co się zmieniło (decyzja gracza):** wszystkie 7 brzóz ma na białym pniu charakterystyczne czarne kreski. W modelach z Meshy były tylko na teksturze, której gra nie używa.
- **[propozycja Claude] Jak to działa:** kreski powstają w kodzie (`VegetationView.BirchMarks.cs`). Każda jest wycięta z powierzchni samego pnia i odsunięta o ok. 2 cm, więc przylega też do wygiętych pni i nie pęka na krawędziach. Są poziome, podłużne, zwężone na końcach, w nierównych odstępach i z różnych stron pnia. Każdy model ma swój stały układ.
- Pień brzozy jest pocięty na pasy co 12% wysokości, bo wiatr wygina drzewo tym mocniej, im wyżej, i kreski chowałyby się w wysokich ścianach pnia.
- Kreski widać do 160 m, dalej brzozy mają gładkie pnie (jak dawne plamy). Brzoza z bliska ma 1095–1351 trójkątów, czyli o ok. 180–340 więcej niż przedtem.
- **Sprawdzone w Unity:** wszystkie 7 brzóz z dwóch stron z bliska i zrzuty lasu na dwóch mapach (744706, 197763), konsola bez błędów. Bez pomiaru fps; zachowanie kresek w silnym wietrze wynika z obliczeń, nie z obserwacji.
- **Co można zmienić:** stałe `Mark...` na górze pliku: odstępy, grubość i najwyższa kreska.

## 2026-12-28 — 16 nowych drzew: wierzby, olchy, brzozy, buki, jesiony i klony

- **Co się zmieniło (decyzja gracza):** z folderu `G:\drzewa` (42 paczki) 26 było już w grze, 16 nowych weszło:
  - wierzba: `06_mloda`, `08_wysoka`, `09_jednostronna` (razem ze starszymi 8 wersji),
  - olcha: `08_dwa_pietra`, `09_stozkowa`, `10_rzadka` (13 wersji),
  - brzoza: `09_zwisajaca`, `10_przesunieta` (9 wersji),
  - buk: `01_jajowaty`, `02_kopula` (3 wersje),
  - jesion: `01_klasyczny`, `02_pochylony`, `03_smukly` (5 wersji),
  - klon: `01_kopula`, `02_asymetryczny`, `03_szeroki` (5 wersji).
- Modele mają 698–1679 trójkątów.
- **Kreski na brzozach tylko z kodu.** `brzoza_10` miała też własne czarne ściany i razem było ich za gęsto. Teraz czarne ściany z modeli są białą korą, a wszystkie brzozy mają kreski w tym samym stylu.
- **Naprawione zielone plamki na pniu:** prawie czarne ściany `brzoza_10` miały przypadkową zieloną barwę i gra brała je za liście. U brzozy ciemne ściany to zawsze kora; próg nasycenia liści brzozy i buka podniesiony do 0,3 (kilka ścian kory na starszych modelach też było zielonych).
- `docs/meshy-prompty-drzewa.md`: razem 57 z 90 drzew. Paczki skopiowane do `Meshy_archiwa/drzewa_2026-12-28`, folder `G:\drzewa` nieruszony.
- **Sprawdzone w Unity:** każde nowe drzewo z dwóch stron, brzozy i buki dodatkowo z czterech, zrzut lasu z bukami, jesionami i klonami (mapa 831256), konsola bez błędów. Bez pomiaru fps.

## 2026-12-28 — Stary dąb trafia się rzadziej

- **Co się zmieniło (decyzja gracza):** `lisciaste_07_stary` (gruby pień ucięty na środku i kikuty konarów) pojawia się 4 razy rzadziej niż inne dęby. Liczba 4 to propozycja Claude.
- Na losowej mapie z 8512 dębami: było 798 (9,4%), jest 214 (2,5%). Policzone tym samym wzorem co w grze. Zwolnione miejsca dostają po równo pozostałe dęby; żadne drzewo nie znika i pozostałe wyglądają jak przedtem.
- **Co można zmienić:** lista `RareModels` w `VegetationView.cs`: nazwa modelu i ile razy rzadziej ma się trafiać. Można dopisać kolejne modele.
- **Sprawdzone w Unity:** kompilacja i start gry, konsola bez błędów.

## 2026-12-28 — Komplet dębów leśnych i wierzb

- **Co się zmieniło (decyzja gracza):** 5 nowych modeli z `G:\drzewa` (pozostałe 42 paczki były już w grze): `lisciaste_09_skrecony`, `wierzba_02_oglowiona`, `wierzba_07_stara`, `wierzba_10_nieregularna` i dodatkowa `wierzba_11_gesta`. Las liściasty ma 12 wersji dębu, wierzba 12 wersji. Modele mają 752–1084 trójkąty.
- **Numery dobrane po wyglądzie (propozycja Claude):** trzy paczki wierzb miały ogólne nazwy. Pień rozdzielony na dwa to `07_stara`, nierówna korona z dziurą to `10_nieregularna`, a ostatnia nie pasowała do brakujących promptów, więc weszła jako 11. wersja.
- **Brązowe końcówki gałązek wierzb są zielone.** Meshy pomalowało część końcówek na brązowo i szaro. Gałązki wierzb to osobne kawałki modelu, więc mały kawałek w co najmniej 60% zielony jest teraz cały listowiem (`WholeStrands` w `VegetationView.Models.cs`). Poprawiło to też starsze `08_wysoka` i `09_jednostronna`; na `09` zostało kilka drobnych plamek.
- `docs/meshy-prompty-drzewa.md`: 61 z 90 drzew, komplet mają świerk, dąb leśny i wierzba.
- **Sprawdzone w Unity:** 12 wierzb z dwóch stron, nowy dąb z bliska i z daleka, zrzut łęgu nad rzeką (mapa 966770), konsola bez błędów. Bez pomiaru fps.

## 2026-12-28 — Komplet brzóz i olch, dwa klony

- **Co się zmieniło (decyzja gracza):** 7 nowych modeli z `G:\drzewa` (47 paczek było już w grze): `olcha_07_pochylona`, `brzoza_03_szeroka`, `brzoza_04_dwa_pnie`, `brzoza_05_wygieta`, `brzoza_08_stara`, `klon_04_trzy_pnie`, `klon_06_stary`. Mają 756–948 trójkątów. Brzoza ma 13 wersji, olcha 14, klon 7.
- **Numery dobrane po wyglądzie (propozycja Claude):** obie brzozy bez opisu (szeroka korona, dwa pnie) i oba klony. `klon_04` ma jeden pień z rozchodzącymi się konarami, to najbliższy z brakujących opisów.
- **Pnie bez zielonych plamek także przy żółtobrązowej korze.** Stały próg barwy nie wystarcza, bo starsze klony mają żółte liście w kolorze kory nowego. Ściana jest korą, gdy jej barwa jest dużo bliższa brązu niż typowa barwa liści tego samego modelu (`BarkByHue`). Poprawiło to po kilka ścian też na starszych dębach, klonach i olchach. Nie dotyczy brzozy.
- **Kreski na każdym pniu brzozy.** Kod rozpoznaje teraz osobne pnie i grube konary na tej samej wysokości (`StemRings`), więc brzoza z dwoma pniami ma kreski na obu.
- `docs/meshy-prompty-drzewa.md`: 68 z 90 drzew. Komplet: świerk, dąb leśny, wierzba, olcha, brzoza.
- **Sprawdzone w Unity:** 13 brzóz z dwóch stron i 50 innych drzew liściastych (bez wierzb) z jednej, konsola bez błędów. Bez zrzutu z lasu i bez pomiaru fps.

## 2026-12-28 — Komplet buków

- **Co się zmieniło (decyzja gracza):** 8 nowych buków z `G:\drzewa` (54 paczki były już w grze): `buk_03_lesny`, `04_rozwidlony`, `05_mlody`, `06_stary`, `07_pochylony`, `08_trzy_kepy`, `09_nisko`, `10_splaszczony`. Mają 728–996 trójkątów. Buk ma teraz 11 wersji.
- **Numery dobrane po wyglądzie (propozycja Claude):** paczki miały ogólne nazwy. Najmniej pewne: `04_rozwidlony` (pień rozchodzi się na konary) i `10_splaszczony` (szeroka korona).
- **Brunatne kępy na buku są liśćmi.** Meshy pomalowało część korony `buk_04` na brązowooliwkowo i gra brała ją za korę. Buki i brzozy mają korę bez koloru, więc o liściach decyduje u nich samo nasycenie (`GreyBark` w `VegetationView.Models.cs`).
- `docs/meshy-prompty-drzewa.md`: 76 z 90 drzew. Brakuje samotnych dębów 8 i 9, jesionów 4–10 i klonów 5, 7–10.
- **Sprawdzone w Unity:** 11 buków z dwóch stron, zrzut buczyny (mapa 490952), konsola bez błędów. Bez pomiaru fps.

- **Później tego samego dnia (decyzja gracza):** samotny dąb zostaje przy 8 wersjach z promptów, bez `samotne_08_nisko` i `samotne_09_wiele_kep`. Ich prompty usunięte z `docs/meshy-prompty-drzewa.md`; plan to teraz 88 drzew, z czego 76 jest w grze. Brakuje jesionów 4–10 i klonów 5, 7–10.

## 2026-12-28 — Płaska wierzba usunięta, zwisająca brzoza rzadziej

- **Usunięta wierzba (decyzja gracza):** `wierzba_06_mloda` była płaska jak deska (0,18 grubości przy 0,77 szerokości; pozostałe wierzby mają co najmniej 0,48). Model i jej prompt usunięte; paczka zip zostaje w `Meshy_archiwa`. Wierzba ma 11 wersji. Plan to teraz 87 drzew, 75 w grze.
- **Zwisająca brzoza rzadziej (decyzja gracza):** `brzoza_09_zwisajaca` 4 razy rzadziej niż inne brzozy (liczba 4: propozycja Claude). Na losowej mapie z 2276 brzozami 38 zamiast 179, policzone wzorem z gry. Wpis w `RareModels`.
- **Brązowe łaty na koronie wierzby (zgłosił gracz):** `wierzba_2_odmiana` miała część korony w kolorze kory. To był skutek wcześniejszej poprawki `BarkByHue`: jedna kępa ma cieplejszy odcień. Teraz osobny kawałek modelu z samych liści (co najmniej 98% ścian) nigdy nie jest korą. Zniknęło też po 1–5 brązowych ścian z koron kilku klonów, olch i dębów.
- **Sprawdzone w Unity:** 11 wierzb z trzech stron i 47 innych drzew z jednej, konsola bez błędów. Bez pomiaru fps.

## 2026-12-28 — Rzeka: spokojniejsze błyski, widoczny nurt, poszarpana piana

- **Co się zmieniło (decyzja gracza: wygląd wody bez ruszania koryta, kolory na razie zostają):** wszystko w `Assets/Shaders/Water.shader`.
  - **Błyski słońca:** duże białe plamki na całej rzece zastąpiły drobne iskry w pasie pod słońce. Z wysoka iskry znikają i zostaje miękki połysk.
  - **Nurt:** jaśniejsze i ciemniejsze smugi płyną wzdłuż prądu i skręcają z zakolem. Przy brzegu i na stojącej wodzie ich nie ma.
  - **Piana:** zamiast równej białej obwódki poszarpane kawałki. Im szybszy nurt przy brzegu, tym jest jej więcej. Na bystrzach pasma piany.
  - **Odbicia:** z góry mocniejsze, a na falach spokojniejsze.
- **Skutek uboczny:** te same błyski mają jeziora i bagna. Ciemna woda bagna mniej błyszczy pod słońce.
- **Co można zmienić (materiał `Water`):** `Current streaks strength` (0,7: siła smug), `Current streaks: noise tile` (22 m: ich wielkość), `River reflection seen from above` (0,2), `Sun highlight strength` (1,4).
- **Sprawdzone w Unity:** stara i nowa woda w tych samych ujęciach rano, w południe i po południu, bród, konsola bez błędów shadera. Przełom i bagno tylko na próbnej kopii siatki, bo ta mapa ich nie ma. Kadr prawie z samej wody 1920×1080: 22,8 ms przed, 23,0 ms po. Bez sprawdzenia odbić drzew z bliska, wodospadu i ruchu na filmie.

## 2026-12-28 — Rzeka: więcej piany, bez ciągłej obwódki

- **Co się zmieniło (decyzja gracza: więcej piany przy brzegach i na brodach):** pas piany przy brzegu jest szerszy i układa się w gęste płaty z przerwami. Na brodach jest więcej drobnych strzępów, gęstszych w smugach nurtu. Wszystko w `Assets/Shaders/Water.shader` (`shoreAmount`, `patches`, `fordFoam`).
- **Odbicie z góry trochę słabsze (propozycja Claude):** `River reflection seen from above` 0,15 zamiast 0,2, bo rzeka z góry robiła się bledsza i bardziej niebieska, a kolory mają na razie zostać.
- **Uwaga do porównań:** po podmianie shadera w działającej grze niebo przez chwilę nie odbija się w wodzie (jest czarne). Zrzuty z poprzedniego wpisu powstały w takim stanie, dlatego odbicie dobrano tam za mocne. W zwykłej grze odbicie jest stabilne (pomiar co 0,1 s przez 8 s).
- **Sprawdzone w Unity:** bród, brzegi, wodospad i starorzecze na innej mapie, w dzień i w nocy.

## 2026-12-28 — Teren low-poly: trzy próbne wersje

- **Skąd zmiana (decyzja gracza):** drzewa są kanciaste, a teren gładki i z drobną fakturą, jak z innej gry. Teren ma być low-poly. To zastępuje wcześniejsze „faktura zostaje”; zapisy w dokumentach poprawione. Praca na gałęzi `teren-low-poly`.
- **Sposób (propozycja Claude):** zmienia się tylko cieniowanie i kolor, wysokość ziemi zostaje. Shader ziemi dzieli świat na nieregularne trójkąty (`Assets/Shaders/Facets.hlsl`), a każdy ma jedno nachylenie i jeden kolor. Drzewa, krzaki i woda nie ruszają się z miejsc. Mapa i okolica używają tej samej siatki trójkątów, więc na granicy mapy nie ma linii.
- **Trzy wersje:** delikatna (ściany ok. 5 m), średnia (ok. 9 m), mocno kanciasta (ok. 16 m, mocniejsze różnice odcieni i nachyleń). Gracz wybiera.
- **W zwykłej grze nic się jeszcze nie zmieniło:** ścianki są wyłączone (`_OsadaFacet` = 0), włączał je tylko skrypt do zrzutów.
- **Sprawdzone w Unity:** 6 ujęć na mapie 475646 w południe, wersja średnia także o świcie i w nocy, konsola bez błędów.
- **Nie sprawdzone:** płynność, migotanie w ruchu, inne mapy, bagna, jeziora i brody z bliska. Trawa i kwiaty mają jeszcze stary kształt.

## 2026-12-28 — Teren low-poly w grze: wersja delikatna

- **Decyzja gracza:** wersja 1 (delikatna) w całym terenie. Trawa i kwiaty na razie zostają, jakie były.
- **Co się zmieniło:** ziemia ma płaskie, trójkątne ściany po ok. 5 m, każda w jednym kolorze. Na łąkach ledwo widoczne, na zboczach i w górach wyraźne. Brzegi piasku, lasu, skał i śniegu biegną po krawędziach ścian. Drobna faktura usunięta (`GroundTextures.cs` już nie ma). Trawa bierze kolor ze ściany, na której rośnie.
- **Boki skał (propozycja Claude):** różnią się jasnością zależnie od strony świata, żeby góra była czytelna także w cieniu.
- **Wydajność:** pierwsza wersja liczyła ściany dla każdego piksela i wyraźnie zwalniała grę (z góry 24 ms zamiast 18 ms). Teraz kolor i nachylenie wszystkich ścian liczą się raz, przy tworzeniu mapy (`MapView.BakeFacets`, `FacetBake.hlsl`). Obraz 1440p, stary i nowy teren w tej samej sesji edytora, w ms: łąka z góry 17,6 i 10,8, łąka z bliska 28,9 i 21,9, las 32,2 i 28,6, góry 24,3 i 22,4, góry z bliska 29,6 i 31,3. Pomiar 1440p jest bez trawy i kwiatów; zwykłe klatki w małym oknie gry, już z trawą, wyszły podobnie (góry z bliska 14,3 i 16,3 ms, pozostałe ujęcia szybciej).
- **Migotanie:** przy powolnym ruchu kamery zmiany jasności między klatkami są na poziomie starego terenu, a na łące z bliska ok. 3 razy mniejsze.
- **Sprawdzone w Unity:** mapy 475646, 777, 252717 (bagno) i 234225 (góry zaokrąglone): góry, rzeka, granica mapy; na 777 także świt i noc. Konsola bez błędów, testy symulacji 54/54.
- **Nie sprawdzone:** podgląd kosztów ruchu (klawisz M) na nowym terenie, duże jezioro, wodospad, bród z bliska po ostatniej zmianie, gotowa gra poza edytorem.
- **Uwaga do zrzutów:** `ScreenCapture` z powiększeniem 2 gubi trawę i kwiaty. Plansze z trzema wersjami były więc bez nich.
- **Zauważone, nie ruszane:** na mapie 777 przy samej granicy jest mała wysepka w rzece i widoczna zmiana odcienia łąki. Jest tak również bez ścian.
- **Co można zmienić:** `FacetShape` i `FacetTone` w `MapView.cs` (wielkość ścian, ostrość, różnice jasności).

## 2026-12-28 — Trawa i kwiaty low-poly: wersja delikatna

- **Decyzja gracza:** z trzech wersji na zrzutach wybrana delikatna: pojedyncze kwiaty, węższe listki, mniejszy wrzos.
- **Co się zmieniło:** kępka trawy to 6 zgiętych listków z płaskich ścianek zamiast 9 cienkich źdźbeł, a kępki rosną rzadziej (0,6 m zamiast 0,45 m). Kwiat ma pięć szerokich płatków po dwa trójkąty i graniasty środek, główka ok. 19 cm zamiast 15 cm, kwiaty trochę rzadziej. Wrzos dostał mniejszy mnożnik wielkości, bo nowe płatki są szersze. Końcówki trawy trochę jaśniejsze, nasady mniej ciemne (`Grass.mat`), żeby kępki odcinały się od ziemi.
- **Bez zmian:** gdzie rośnie trawa i jakie kwiaty, zasięg od kamery, wiatr.
- **Skutek:** łąka z bliska jest spokojniejsza, ale też bardziej pusta niż dawniej.
- **Wydajność:** bez wyraźnej różnicy. Mediana klatki przed i po w tych samych ujęciach (mapa 827086, małe okno gry): 16,7 i 17,9 ms, 10,3 i 10,8 ms, wrzosowisko 21,2 i 21,0 ms.
- **Sprawdzone w Unity:** rumianki, mniszki i wrzos w południe, świt, noc, trawa na wietrze, konsola bez błędów. Kod symulacji bez zmian.
- **Nie sprawdzone:** kaczeńce, dzwonki i kwiaty na halach z bliska, silny powiew.
- **Co można zmienić:** gęstość w `NewRing` i kształt w `BuildClump` (`GrassView.cs`) oraz `BuildFlower` (`FlowerView.cs`), wielkość rodzajów w `Flowers.shader`.

## 2026-12-28 — Gęstsza trawa

- **Decyzja gracza:** łąka po zmianie na low-poly była za pusta, więc trawa ma być gęstsza; kwiaty bez zmian.
- **Co się zmieniło:** kępek jest ok. 2 razy więcej: co 0,42 m blisko kamery (było 0,6 m) i co 0,95 m dalej (było 1,3 m). Ustawienie: `NewRing` w `GrassView.cs`.
- **Wydajność:** bez zauważalnej różnicy (mapa 827086, te same ujęcia, mediana klatki przed i po): 17,9 i 16,7 ms, 10,8 i 9,5 ms, wrzosowisko 21,0 i 21,7 ms.
- **Sprawdzone w Unity:** cztery ujęcia w południe, konsola bez błędów. Świtu i nocy nie powtarzano.

## 2026-12-28 — Trawa jeszcze gęstsza

- **Decyzja gracza:** jeszcze gęstsza trawa. Kępek jest znów ok. 2 razy więcej: co 0,3 m blisko kamery (było 0,42 m) i co 0,68 m dalej (było 0,95 m). Kwiaty bez zmian.
- **Wydajność:** mapa 827086, te same ujęcia, mediana klatki przed i po: rumianki 16,7 i 16,7 ms, łąka z góry 9,5 i 10,4 ms, wrzosowisko 21,7 i 22,2 ms, łąka nisko nad ziemią 15,9 i 17,2 ms.
- **Sprawdzone w Unity:** cztery ujęcia w południe, świt i noc, konsola bez błędów.

## 2026-12-28 — Trawa różnej wysokości i różnie wyglądająca

- **Decyzja gracza:** trawa ma mieć różną wysokość i różnie wyglądać.
- **Co się zmieniło (`Grass.shader`):** cztery rodzaje kępek (niska i szeroka, zwykła, wysoka, kilka bardzo wysokich źdźbeł ze słomianymi końcami), placki niższej i wyższej trawy po kilka metrów, każdy listek innej długości, mocniejsze różnice jasności i odcienia. Liczba kępek i kwiaty bez zmian.
- **Pierwsza próba była za słaba:** z normalnej odległości różnic prawie nie było widać, więc zostały wzmocnione.
- **Skutek:** w plackach wysokiej trawy część kwiatów chowa się między źdźbłami.
- **Wydajność:** mapa 827086, te same ujęcia, mediana klatki przed i po: rumianki 16,7 i 17,8 ms, łąka z góry 10,4 i 10,9 ms, wrzosowisko 22,2 i 21,1 ms, łąka nisko nad ziemią 17,2 i 17,7 ms.
- **Sprawdzone w Unity:** cztery ujęcia w południe, świt i noc, konsola bez błędów. Silnego powiewu nie sprawdzano.
- **Co można zmienić:** progi i wysokości rodzajów (`kind`, `kindHeight`, `kindWidth`), wielkość placków (`Patches`, 6 m) i odcienie w `Grass.shader`.

## 2026-12-28 — Kwiaty różnej wysokości i wielkości

- **Decyzja gracza:** kwiaty mają się różnić wysokością i wielkością, ale bez przesady.
- **Co się zmieniło (`Flowers.shader`):** wysokość kwiatu od 0,7 do 1,3 dotychczasowej, główka od 0,75 do 1,35 (wcześniej 0,85–1,15). Większe kwiaty są zwykle też wyższe. Kształt, kolory, liczba i miejsca bez zmian.
- **Wydajność:** bez różnicy. Pierwszy pomiar pokazał 3–4 ms więcej w trzech ujęciach, ale powtórka naprzemienna (nowa, stara, nowa, stara, nowa) dała te same czasy, więc to był szum pomiaru.
- **Sprawdzone w Unity:** wszystkie sześć rodzajów kwiatów z bliska w południe (mapa 606955), konsola bez błędów. Świtu, nocy i silnego powiewu nie sprawdzano.

## 2026-12-28 — Kamienie, głazy i skałki z modeli Meshy

- **Decyzja gracza:** kamienie na mapie z modeli Meshy, po kilka wersji. Na początek 6 modeli: dwa kamienie łąkowe (zwykły i pęknięty), omszały głaz leśny, duży głaz ze szczytem, skałka granitowa i skałka warstwowa.
- **Co się zmieniło:** nowy plik `VegetationView.RockModels.cs` wczytuje modele z `Assets/Resources/Rocks/<Rodzaj>`. Kolory daje gra, mech i porosty to osobna część bryły, z daleka jest prostsza wersja (260–522 trójkątów z bliska, ok. 50–80 z największej odległości). Kolejne modele wystarczy dołożyć do folderu rodzaju. Import ustawia `TreeModelImport.cs` (teraz także dla kamieni).
- **Pożyczone kształty (propozycja Claude):** kamyki i kamienie w wodzie używają na razie kamieni z łąki, a skałki wapienne kształtów granitu i piaskowca. Każdy rodzaj przejdzie na własne modele, gdy się pojawią.
- **Rozpoznanie modelu:** jasnoszara skałka (`GreyRockOutcropLowPoly`) ma warstwy, więc trafiła do piaskowca; nazwa jest zgadnięta z kształtu.
- **Kamienie na stokach:** modele mają szerszą podstawę niż stara bryła, więc grunt jest sprawdzany na całym jej obwodzie (`FootHeight`). Na najbardziej stromych ścianach kamienie są przez to mocniej schowane w zboczu.
- **Bez zmian:** symulacja, liczba, miejsca i rozmiary kamieni.
- **Wydajność:** bez wyraźnej różnicy. Mediana klatki przed i po, małe okno gry, mapy 777, 475646 i 234225, po 5 ujęć: różnice od −1,9 do +2,6 ms, w obie strony (najwięcej w górę: 234225 z góry, 11,9 i 14,5 ms). Pomiar sprzed poprawki stoków, która nie zmienia liczby rysowanych brył.
- **Sprawdzone w Unity:** te trzy mapy i 483738 (wodospad, bród), rano i w południe, konsola bez błędów z gry.
- **Nie sprawdzone:** noc, głazy w przełomie rzeki, testy symulacji (jej kod bez zmian), gotowa gra poza edytorem.
- **Co można zmienić:** proporcje, próg mchu i kolory na początku `VegetationView.RockModels.cs`.

## 2026-12-28 — Wierzba z liśćmi w powietrzu poprawiona

- **Decyzja gracza:** liście wierzby ze zdjęcia nie mogą wisieć w powietrzu. To model `wierzba_08_wysoka`: gałęzie kończyły się przed liśćmi, a dolne kępki nie dotykały reszty.
- **Co się zmieniło (`VegetationView.LooseLeaves.cs`):** przy wczytaniu modelu luźne kawałki są dosuwane do drzewa, a do kępek bez oparcia dorastają cienkie gałęzie (698 → 810 trójkątów). Samo dosuwanie działa też dla wierzb 04, 07 i 09, które miały mniejsze przerwy. Pliki modeli bez zmian.
- **Sprawdzone w Unity:** model 08 z czterech stron i w grze (mapa 475646, południe), pozostałe trzy tylko jako modele, z jednej lub dwóch stron. Konsola bez błędów.
- **Nie sprawdzone:** płynność (zmiana dotyczy ok. 100 trójkątów jednego modelu) i kołysanie nowych gałęzi przy silnym wietrze.
- **Zostało:** na wierzbie 07 część końcówek trzyma się na bardzo cienkich niteczkach, a na 09 końcówki mają brązowe plamki. Tak jest w modelach z Meshy.

## 2026-12-28 — Każde drzewo w innym odcieniu zieleni

- **Decyzja gracza:** w grupie drzew liściastych ma być widać różnice koloru między drzewami, a kolor każdego jest losowy, tylko z gamy zieleni.
- **Co się zmieniło:** dawniej odcień zależał głównie od miejsca w lesie, więc sąsiednie drzewa były podobne. Teraz każda korona ma własny odcień (`_TreeTint` w `VegetationWind.hlsl`, `CrownMaterial` w `VegetationView.cs`): liściaste od jasnej, limonkowej po ciemną, szmaragdową zieleń, świerki słabiej. Odcień wynika z położenia, więc na tej samej mapie drzewo ma zawsze ten sam kolor.
- **Odrzucone próby:** wersje z żółtymi i złotymi drzewami; w pierwszej zielonej wersji jasny jesion wpadał jeszcze w żółty.
- **Bez zmian:** krzaki, kamienie, pnie, kształty i rozmieszczenie drzew.
- **Sprawdzone w Unity:** mapy 475646 i 234225 w południe (las liściasty, wierzby nad rzeką), konsola bez błędów. Noc obejrzana przed ostatnią drobną korektą barwy.
- **Nie sprawdzone:** drzewa w śniegu z bliska, świt i zmierzch. Płynności nie porównywano wprost z poprzednią wersją; po zmianie 10–16 ms na klatkę w małym oknie gry.
- **Co można zmienić:** skrajne kolory palet i siłę w `CrownMaterial`.

## 2026-12-28 — Kamienie, kłody, pniaki i lilie z paczki Quaternius

- **Decyzja gracza:** z paczki „Ultimate Nature Pack” (Quaternius, CC0) wchodzi 14 kamieni (7 szarych, 7 z mchem), 2 kłody, 2 pniaki i lilia wodna. Rośliny o dużych liściach i trawa z paczki nie. Lista była pokazana graczowi przed dodaniem.
- **Gdzie są:** szare kamienie na łąkach, piargach, w wodzie i jako duże głazy; z mchem w lasach i przy wodospadach. Mieszają się z kamieniami z Meshy (te zostają). Kłody i pniaki zastąpiły bryły z kodu. Lilie: liście i kwiaty z modelu, kwiaty białe, żółte i nowe różowe.
- **Pliki:** `Assets/Resources/Rocks/Skala`, `Rocks/SkalaMech`, `Assets/Resources/Props`, kod `VegetationView.PackModels.cs`, licencja `docs/licencje`. Modele nie mają tekstur, więc części rozpoznaje się po nazwach materiałów, a kolory daje gra.
- **Propozycja Claude:** kłody są krótsze i grubsze niż dotąd (długość × 0,6, grubość × 1,35), żeby huby i sęki się nie rozciągały. Liczba i miejsca wszystkiego bez zmian.
- **Wydajność:** więcej wersji kamieni to więcej kwadratów do sprawdzania; pierwszy pomiar był o ok. 3 ms wolniejszy. Teraz za dalekie kwadraty są odrzucane tanim testem (`Layer.Draw`). Mediana klatki przed i po, średnio z 7 ujęć: mapa 475646 11,0 i 10,8 ms, mapa 252717 10,7 i 12,8 ms. Na drugiej mapie zostaje więc ok. 2 ms, przyczyna nieustalona.
- **Sprawdzone w Unity:** obie mapy w południe, konsola bez błędów z gry.
- **Nie sprawdzone:** noc, wodospad i przełom z nowymi kamieniami, testy symulacji (jej kod bez zmian).

## 2026-12-28 — Stare kłody wróciły, nowe w różnych rozmiarach i brązach

- **Decyzja gracza:** poprzednie kłody (szare, wyblakłe drewno) wracają obok tych z paczki Quaternius, bo pnie drzew też nie są w jednym kolorze. Nowe mają różne długości, grubości i odcienie brązu.
- **Co się zmieniło:** połowa kłód to stare (3 wersje), połowa nowe (2 wersje); wybór z położenia. Nowe mają zwykle ok. 0,35–1,3 m grubości i długość od 3 do 9 grubości, cienkie trafiają się częściej (`FitLog`). Brąz od jasnego po ciemny (`BrownWood` w `VegetationView.PackModels.cs`); ten sam zakres odcieni dostały pniaki z paczki.
- **Bez zmian:** liczba i miejsca kłód, rozmiary i kolor starych, pniaki tylko z paczki.
- **Sprawdzone w Unity:** mapy 252717 i 475646 w południe, na bagnie i w lesie, konsola bez błędów.
- **Nie sprawdzone:** noc, płynność po tej zmianie.

## 2026-12-29 — Drzewa, skały, krzaki i rośliny z darmowych paczek

- **Decyzja gracza (które modele):**
  - Nature & Terrain (Avramania): tylko zaznaczone na podglądzie: brzoza, krzak, uschnięte drzewo, paproć, kwiaty, lilia, kłoda, pniak i kamienie.
  - KayKit Forest Nature: tylko zaznaczone: 26 skał i 3 uschnięte drzewa.
  - Ultimate Nature (Quaternius): drzewa, kłody, kamienie i rośliny, bez pomarańczowych. **Drzewa ze śniegiem usunięte całkowicie**; kamienie, krzaki, kłoda i pniak ze śniegiem tylko w okolicy śniegu.
  - Ultimate Crops (Quaternius): krzaki i drzewa, bez palm. Low Poly Nature Group i Simple Low Poly Trees: tylko drzewa.
- **Propozycja Claude:** nie weszły palmy, kaktusy, kukurydza i pszenica z Ultimate Nature (nie pasują do dzikiej przyrody). Pomarańcze z Ultimate Crops mają żółte owoce i są gruszkami. Owocowe są niektóre samotne drzewa na łąkach i pojedyncze drzewa w lesie.
- **Jak to działa:** modele przerobione na pliki `.obj`, w których każda ściana ma nazwę części (drewno, liście, śnieg, owoc), najwyżej 2000 trójkątów. Kolory daje gra. Dochodzą do gatunków, które już są, i są losowane z położenia razem z drzewami z Meshy. Kod: `VegetationView.PackTrees.cs`. Nowe, pojedyncze rośliny między trawą i w lesie: `AddPlants`.
- **Okolica śniegu:** liczona ze śniegu, który naprawdę widać na ziemi (`MapView.SnowLevel`): na nim i do ok. 40 m od niego. Dawne przyprószone drzewa też stoją teraz tylko tam.
- **Wydajność:** wybieranie roślin do rysowania zajmowało ok. 12 ms na klatkę, bo każda wersja modelu sprawdzała te same kwadraty mapy. Teraz kwadrat jest sprawdzany raz (`Square`), ok. 3–6 ms. Mediana klatki, średnio z 7 ujęć, przed dodaniem modeli i po: mapa 252717 12,8 i 11,7 ms, mapa 475646 10,8 i 9,8 ms. Pomiar w dwóch różnych uruchomieniach edytora. Nowa mapa wczytuje się ok. 1 s dłużej.
- **Sprawdzone w Unity:** mapy 475646, 777 i 252717 w południe, konsola bez błędów.
- **Nie sprawdzone:** noc, gotowa gra poza edytorem, testy symulacji (jej kod bez zmian).
- Licencje CC0: `docs/licencje`. Simple Low Poly Trees i paczki Quaterniusa z Dysku Google nie mają pliku licencji, CC0 jest podane na ich stronach.

## 2026-12-29 — Kanciaste skałki, w ośnieżonych górach same kamienie

- **Decyzja gracza:** 8 wieżowatych skałek z KayKit ma być kanciastych, podobnych do skałki z Meshy. Gracz obejrzał podgląd przed dodaniem.
- **Skałki:** równe schodki i obłe walce zastąpiły nieregularne, popękane słupy ze skośnymi wierzchołkami, o podobnym układzie i wysokości (90–225 trójkątów). Pliki te same: `Rocks/SkalkaGranit/kk_rock_1_j` do `q`.
- **Decyzja gracza:** w górach, gdzie jest śnieg, nie ma drzew ani krzaków, są tylko kamienie, ośnieżone albo nie.
- **Jak to działa:** `MapView.BareSnowyMountain`: do 80 m od widocznego śniegu, w górach i na halach, nie są rysowane drzewa, krzaki, kłody, pniaki i rośliny **[propozycja Claude: 80 m, kłody, pniaki i rośliny]**. Las w dolinie pod górą zostaje. Trawa i kwiaty na halach bez zmian. Usunięte niepotrzebne już modele: krzaki, kłoda i pniak ze śniegiem oraz przyprószone drzewa.
- **Uwaga na przyszłość:** drzewa w tym pasie są nadal zapisane w symulacji, tylko ich nie widać. Zanim drzewa dostaną mechanikę (wyrąb), trzeba je usunąć także w generatorze mapy.
- **Sprawdzone w Unity:** mapy 252717 i 475646 w południe, z bliska i z daleka, konsola bez błędów.
- **Nie sprawdzone:** noc, góry za granicą mapy, płynność (rysowanych roślin jest mniej).

## 2026-12-29 — Rośliny dopasowane do zbocza, różne kamienie obok siebie

- **Decyzja gracza:** paprocie na stromych zboczach mają naturalnie układać się na terenie, a obok siebie nie mają leżeć takie same kamienie (albo bardzo rzadko).
- **Rośliny:** paprocie, turzyce i pojedyncze rośliny pochylają się razem ze stokiem (`AddOnSlope`), na stromym są trochę niższe, a powyżej ok. 51° nie rosną **[propozycja Claude]**. Paprocie zniknęły też z ośnieżonych gór, gdzie mają być same kamienie.
- **Kamienie:** przy stawianiu kamienia gra sprawdza, jakie modele leżą w promieniu 14 m (przy dużych dalej, przy kamykach 4 m), i bierze inny (`AddApart`). Dotyczy łąk, lasów, gór, brodów, wodospadów i kamyków. Miejsca i rozmiary bez zmian.
- **Policzone na mapie 475646 (9349 kamieni, bez kamyków, wody i śniegu):** ten sam kształt bliżej niż 6 m miało 752 kamieni, teraz 0; bliżej niż 12 m 1511, teraz 6. Liczone tym samym przepisem poza grą.
- **Skałki z piaskowca** miały jeden kształt, więc dostały też bryły wapienne w kolorze piaskowca **[propozycja Claude]**.
- **Sprawdzone w Unity:** mapa 475646 w południe, konsola bez błędów. **Nie sprawdzone:** noc, mapa z piaskowcem, brody i wodospad.

## 2026-12-29 — Kamienie w różnych wielkościach i odcieniach szarego

- **Decyzja gracza:** kamienie mają się różnić wielkością i odcieniem szarego, ale bez przesady.
- **Wielkość [liczby: propozycja Claude]:** zwykłe kamienie 0,65–1,5 raza, głazy w lesie 0,8–1,25, duże głazy i skałki 0,88–1,15 (`SizeChange`). Tylko wygląd: rozmiar zapisany w symulacji się nie zmienia.
- **Odcień:** od jasnej, ciepłej szarości po ciemną, chłodną, z położenia kamienia (`GreyRock`). Podstawowy kolor kamieni przesunięty z beżowego na szary, bo ciepłe światło robiło je brązowawe. Skałki trzymają się koloru skały gór mapy, więc przy piaskowcu są beżowe.
- **Pierwsza próba była za słaba:** różnic prawie nie było widać.
- **Sprawdzone w Unity:** mapy 475646 i 234225 (piaskowiec) w południe, konsola bez błędów. **Nie sprawdzone:** noc, brody i wodospad.

## 2026-12-29 — Trawa na dnie lasu, ciemniejsze kłody

- **Decyzja gracza:** trawa ma rosnąć też w lesie, na pustej dotąd ziemi. Jasna, piaskowa kłoda nie pasowała, ma być ciemniejsza.
- **Trawa [liczby: propozycja Claude]:** ściółka leśna prawie jej już nie blokuje (waga 0,12 zamiast 1), gęstość w gęstym lesie 0,85 łąkowej (było 0,3), w rzadkim 0,95 (było 0,65). Jest niższa niż na łące. Gołe plamy zostają tu i tam, tak jak na łąkach.
- **Kłody z paczki:** ciemniejszy brąz podstawowy i węższa paleta, od średniego po bardzo ciemny brąz. Ten sam kolor mają uschnięte drzewa z paczki.
- **Sprawdzone w Unity:** mapa 234225 w południe, konsola bez błędów. Czas klatki w trzech ujęciach w lesie: przed 24,6 / 18,8 / 30,8 ms, po (mediany z trzech rund) 25,1 / 19,7 / 29,8 ms. Jeden wcześniejszy pomiar pokazał 46 ms w pierwszym ujęciu, ale się nie powtórzył. **Nie sprawdzone:** inne mapy i noc.

## 2026-12-29 — Rzeka płynie szybciej i zależnie od spadku

- **Decyzja gracza:** nurt 1,75 raza szybszy i zależny od spadku rzeki, piana taka jak dotąd.
- **Jak to działa:** `RiverLine` liczy spadek lustra uśredniony na 40 m w górę i w dół rzeki, a `WaterView` mnoży przez jego pierwiastek (typowy spadek 3,3 m na km to 1, granice 0,7–1,6) **[liczby: propozycja Claude]**.
- **Piana, smugi i zmarszczki** mają siłę z dawnej prędkości, zapisaną osobno w siatce wody (`UV1.y`). Kto zmienia prędkość (`RiverSpeed`), nie zmienia już piany; do niej służy `LookSpeed`.
- **Smugi:** krótszy cykl w `Water.shader`, bo przy szybszym nurcie robiły się skośne.
- **Ważne:** lustro rzek opada równo, więc w obrębie jednej rzeki spadek prawie się nie zmienia (40 map: zwykle 3–4 m na km). Różnicę widać między rzekami i przy wodospadzie, gdzie woda na progu płynie ok. 2 razy szybciej.
- **Zmierzone na mapie 234225:** typowo 0,97 m/s zamiast 0,52, najwięcej 3,4 zamiast 1,9 (przełom).
- **Sprawdzone:** 57 przypadków testów EditMode poza Unity (w tym 3 nowe, `RiverLineTests`), zrzuty rzeki, przełomu i wodospadu (mapa 483738), konsola bez błędów.
- **Nie sprawdzone:** sam ruch wody na żywo (tylko zrzuty), noc, płynność.

## 2026-12-29 — Źródła z czystą wodą: leśne i skalne

- **Skąd zmiana:** gracz chciał na mapach źródła w dwóch rodzajach. Najpierw obejrzał podgląd. W skalnym nie chciał ciemnej dziury, z której wypływała woda: teraz woda sączy się spod kamienia zaklinowanego między głazami. Potem zgodził się wstawić oba.
- **Gdzie i ile (`Springs.Place`, symulacja):** losowo 1–3 na mapę, u stóp zboczy, gdzie teren przechodzi w łagodny spadek. Leśne w lesie i na jego skraju, skalne pod górami. Co najmniej 80 m od wody i mokradeł, 300 m od innego źródła, 35 m od jaru, 85 m od śniegu, 40 m od startu. Na 60 mapach zawsze wyszły 1–3 źródła: 56 leśnych i 58 skalnych.
- **Bez wpływu na resztę:** źródła powstają na samym końcu, po sprawdzeniu grywalności, z własnym losem. Wysokości w `MapData` się nie zmieniają. Znikają tylko drzewa i kamienie z wody i sprzed źródła oraz powalone drzewa, które sięgałyby do wody.
- **Wygląd:**
  - `SpringMesh`: gęsta siatka ziemi (co 0,25 m) przy źródle, w kolorach terenu; rysowany teren jest pod nią obniżony, bo jego siatka (1 m) jest za rzadka na oczko i strumyk,
  - `WaterView.Springs.cs`: woda oczka i strumyka w shaderze rzeki, z drobniejszymi falami, oraz struga skalnego źródła,
  - `VegetationView.Springs.cs`: kamienie, paprocie i żwirowe dno. Głazy w kolorze skały gór mapy. W piaskowcu i wapieniu dwa największe to modele `Skala`, bo rozciągnięte skałki wyglądały jak jajka,
  - `MapView`: ciemniejsza, mokra ziemia i wyższa trawa wokół wody, bez trawy i kwiatów w oczku.
- **Strumyk:** 20–60 m, w grze ok. 0,5–0,9 m szeroki, zwęża się i ginie w mokrej trawie. Pojedyncze źdźbła wyrastają też przy środku strumyka, bo mapa trawy ma oczko 1 m.
- **Sprawdzone:** wszystkie testy (61, w tym 4 przypadki nowego `SpringsLieInGoodPlaces`) poza Unity; w Unity zrzuty 9 źródeł na mapach 1592, 1629 i 1740 z bliska, a na 1629 także z góry i w nocy.
- **Nie sprawdzone:** ruch wody na żywo (tylko zrzuty) i wpływ na płynność.
- **Na później:** czysta woda dla osadników.
- **Co można zmienić:** odległości i liczbę w `Springs.cs`, układ głazów w `AddRockSpring`, wygląd wody w `WaterView.AddSprings`.

## 2026-12-29 — Strumyki przy źródłach różnej długości

- **Skąd zmiana:** gracz chciał, żeby strumyki miały różną długość. Dotąd miały ok. 28–56 m, więc wyglądały podobnie.
- **Co się zmieniło (`Springs.cs`):**
  - długość losowa od 15 do 110 m; na 60 mapach wyszło 16–109 m, dość równo rozłożone,
  - strumyk kończy się wcześniej, gdy ma ok. 20 m do rzeki, jeziora albo mokradła lub 25 m do miejsca startu, więc długie nie dochodzą do wody,
  - długi strumyk zwęża się dopiero na ostatnich kilkunastu metrach.
- **Naprawione przy okazji:** żwirowe dno końca strumyka mogło znikać, gdy oczko było poza kadrem.
- Przez inną długość niektóre źródła stoją teraz w innym miejscu niż w poprzedniej wersji.
- **Sprawdzone:** 61 testów poza Unity; w Unity zrzuty strumyków 16 i 67 m na mapie 1629. Liczenie źródeł to ok. 1 s z 17 s wczytywania mapy (szacunek).
- **Co można zmienić:** `MinStream` i `MaxStream` w `Springs.cs`.

## 2026-12-29 — Kanciaste chmury z kłębów zamiast miękkich

- **Decyzja gracza:** chmury z paczki „Stylized Clouds Pack - Vol 07” (Unity Asset Store) przerobione na low poly zastępują dotychczasowe. Mają różną szerokość i długość, nie zawsze takie same.
- **Kształty:** w paczce chmury są ze schodkowych kostek. Z zarysu każdej z 15 powstało kilkanaście kanciastych kłębów (420–930 trójkątów) [propozycja Claude: wariant B z podglądu].
- **Różnorodność [liczby: propozycja Claude]:** długość 250–850 m, szerokość (0,7–1,5 raza) i wysokość (0,6–1,05 raza) losowane osobno, do tego dowolny obrót i wysokość podstawy 330–630 m. Chmury powoli zmieniają proporcje o ok. 7%.
- **Bez zmian:** płyną z wiatrem w czasie gry, przy pauzie stoją, barwią się o świcie i zachodzie, w nocy ciemnieją, a tuż przy kamerze zanikają. Pierzaste smugi na niebie zostały.
- **Cienie** liczymy z tych samych brył (`CloudField`), więc mają kształt chmur. Usunięte: miękkie chmury liczone dla każdego piksela (`Clouds.hlsl`).
- **Licencja:** plik `Assets/Resources/Clouds/chmury.bytes` nie jest w gicie, bo repozytorium jest publiczne, a zasobów ze sklepu nie wolno udostępniać. Kopia i skrypt przeróbki: `Meshy_archiwa/chmury`. Bez tego pliku gra działa, ale bez chmur.
- **Sprawdzone w kopii gry (Unity w tle):** mapa 475646, zachód, noc i południe, widok z ziemi i z góry. Patrząc od strony słońca, cienie są schowane pod chmurami. Czas klatki skakał, bo obok pracowało drugie Unity: ostatnia para pomiarów to stare 23–40 ms, nowe 18–27 ms. **Nie sprawdzone:** świt i ruch chmur przy x2/x4.

## 2026-12-29 — Jaskinie: pięć rodzajów z makiety

- **Skąd zmiana:** gracz pokazał makietę z pięcioma jaskiniami (A–E) i chciał je w grze takie same, zbudowane z kamieni z plików gry. Obejrzał je najpierw na mapie 1629, poprosił o losowy bieg strumyka z jaskini C, a potem zgodził się wstawić wszystkie.
- **Gdzie i ile (`Caves.Place`, symulacja):** losowo 1–3 na mapę, każda innego rodzaju. Gra szuka zbocza, które na skraju najmniej różni się od makiety (`Fit`), więc jaskinia płynnie przechodzi w teren. Na 40 mapach zawsze wyszły 1–3: A 23, B 14, C 17, D 16, E 10 (E w górach ze skał innych niż piaskowiec trafia się rzadko).
- **Bez wpływu na resztę:** jaskinie powstają na samym końcu, po źródłach, z własnym losem. Wysokości w `MapData` się nie zmieniają. Znikają tylko drzewa i kamienie z miejsca jaskini i sprzed otworu, a dochodzą drzewa z makiety.
- **Wygląd:**
  - `CaveShape` (w `Caves.cs`): kształt ziemi, wymiary i miejsca kamieni, drzew i paproci przepisane z makiety,
  - `CaveMesh`: gęsta siatka ziemi z płaskimi ścianami i ciemny tunel. Rysuje ją shader terenu w odmianie `_OSADA_CAVE`: trawa bierze kolor z mapy, a skała z wierzchołków,
  - `VegetationView.Caves.cs`: głazy z modeli gry. Są pełniejsze niż bryły makiety, więc odsuwają się od otworu, aż go nie zasłaniają,
  - `WaterView.Caves.cs`: strumyk z jaskini C, ciemniejący w głębi tunelu.
- **Strumyk C:** losowe kierunek, zakola, szerokość (1–2 m) i długość; na 40 mapach 24–81 m. Kamienie i paprocie z makiety odsuwają się od wody.
- **Ważne:** okolica za mapą (`MapBackdrop`) leży pod mapą tylko 0,5 m niżej i zasłaniała dno zapadliska, więc pod jaskinią schodzi teraz 8 m niżej.
- **Inaczej niż na makiecie:** drzewa, paprocie i trawa z gry, jaskinia E bez śniegu na szczycie.
- **Sprawdzone:** 70 testów poza Unity na samej treści commita (w tym nowe `CaveTests`); w Unity zrzuty z map 1629, 1888, 2110 i 2406, wszystkie pięć rodzajów, konsola bez błędów.
- **Nie sprawdzone:** wpływ na płynność, ruch wody na żywo (tylko zrzuty), noc.
- **Na później:** jaskinia jako przeszkoda (dziś osadnicy przeszliby przez skałę) i coś do znalezienia w środku.
- **Co można zmienić:** liczbę i odległości w `Caves.cs` (`Place`, `CavesApart`, `MaxError`), strumyk w `TraceStream`, kamienie w `VegetationView.AddCaves`.

## 2026-12-29 — Wodospady: wysoki próg i kaskada

- **Decyzja gracza:** dwa rodzaje wodospadu, jak na makietach: jeden wysoki próg albo kaskada z trzech niższych.
- **Kształt (`Waterfalls.cs`, symulacja):** miejsce i wysokość spadku wybiera generator tak jak dotąd, a na gotowej mapie układane są progi i kotły. Do 7 m kaskada, od 10 m wysoki próg, pomiędzy losowo **[liczby: propozycja Claude]**. Losy są osobne, więc zmienia się tylko okolica wodospadu.
- **Rzeka** rozszerza się do szerokości progu stopniowo, na ostatnich 16 m.
- **Woda (`WaterView.Falls.cs`, `Assets/Resources/Shaders`):** przejrzysta tafla z pasmami, a przed nią płatki, piana i krople, które porusza shader.
- **Skały (`VegetationView.Falls.cs`):** ciemna, mokra ściana za wodą, bloki po bokach progu, głazy na krawędzi i w kotle, paprocie na brzegach.
- **Naprawione po uwagach gracza:** woda nie prześwituje już przez brzeg w rogach progu.
- **Sprawdzone:** 88 testów poza Unity (razem z jaskiniami); w Unity rogi progów na 6 mapach (3, 11, 22, 23, 28 i 483738).
- **Znane:** na mapie 22 w kilku punktach rzeki, z dala od wodospadów, woda wystaje do 7 cm tuż przy brzegu.
- **Na później:** młyn wodny przy wodospadzie.
