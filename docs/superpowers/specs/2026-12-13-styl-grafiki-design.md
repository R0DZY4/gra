# Nowy styl grafiki: kształty z Diplomacy, światło i kolory z Foundation

*2026-12-13. Projekt zmiany wyglądu całej gry. Ustalenia ogólne gry: `2026-12-06-osada-design.md`. Poprzednie zmiany modeli: `2026-12-11-drzewa-design.md`.*

## Po co

[decyzja gracza] Zmieniamy całkowicie grafikę modeli. Styl ma łączyć dwie gry:
- z *Diplomacy is Not an Option* bierzemy wyraziste, kanciaste bryły, czytelne z wysoka,
- z *Foundation* bierzemy ciepłe, złotawe światło, miękkie cienie, stonowane naturalne kolory i mgiełkę w oddali.

Bierzemy tylko styl. Nie kopiujemy niczego z tych gier: modeli, tekstur ani kolorów co do wartości.

[decyzja gracza] Z sześciu próbnych połączeń gracz wybrał **wersję 3**: kanciaste bryły, płaskie cieniowanie ścianek, stonowana paleta, ciepłe niskie słońce, miękkie cienie, mgiełka i lekko ciepła korekcja barw. Obraz wzorcowy do porównań: `docs/obrazy/styl-wzor-3.png`.

[decyzja gracza] Sposób budowy: **A. Modele dalej powstają w kodzie, w nowym stylu.**

Po co, w mojej ocenie [propozycja Claude]: żeby gra wyglądała ładniej i bardziej na skończoną. Dziś każdy element osobno jest w porządku, ale razem dają chłodny, „techniczny” obraz.

## Cele i granice

**Cele**
- Zrzut z gry w podobnym ujęciu jak obraz wzorcowy wygląda jak ten sam styl: te same proporcje brył, ta sama temperatura światła, ta sama paleta.
- Z wysoka (zwykła kamera strategii) każdy rodzaj obiektu daje się rozpoznać po samej sylwetce: drzewo liściaste, świerk, krzak, kamień i uschnięte drzewo.
- Cały obraz jest spójny: modele, teren, trawa, woda i niebo pasują do siebie.

**Na razie nie robimy**
- Budynków i osadników. W grze to wciąż szare bryły. Dostaną nowy styl, gdy do nich dojdziemy (możliwe, że jako gotowe modele, czyli sposób C).
- Zmian w kształcie terenu, rzekach, górach i rozmieszczeniu roślin. Zmienia się tylko wygląd.
- Kolorów zależnych od pory roku.

**Porażka, nawet gdyby technicznie działało**
- Obraz robi się bury i błotnisty. Wersja 3 jest stonowana, ale nie szara: zieleń ma zostać zielona.
- Styl jest niespójny: kanciaste drzewa na tle gładkiego, fotograficznego terenu, który wygląda jak z innej gry.
- Gra wyraźnie zwalnia.
- Znikają rzeczy, które już działają: wersje kształtu, odcienie każdego drzewa, wiatr, kolory w wierzchołkach.

## Teren: kształt zostaje, faktura już nie

**[decyzja gracza z 2026-12-28] Ten rozdział jest częściowo nieaktualny:** teren ma być low-poly, z płaskich ścian w jednym kolorze, jak drzewa. Drobna faktura znika. Bez zmian zostają kształt terenu i paleta. Poniżej wcześniejsze ustalenia, dla historii.

Wcześniejsza decyzja gracza mówi: **„teren wygląda jak z prawdziwego świata”**. Teren ma drobne tekstury trawy, ziemi i skały oraz obróbkę obrazu „jak w aparacie”. Wersja 3 to obraz stylizowany. [decyzja gracza z 2026-12-13: „Faktura zostaje”] Dlatego:
- kształt terenu i jego drobna faktura zostają,
- tekstury dostają tylko nową paletę i mniej kontrastu, żeby nie odstawały od kanciastych modeli [propozycja Claude],
- obróbka obrazu przestaje udawać aparat i przechodzi na ciepłą, miękką korekcję barw [propozycja Claude].

Płaskiego, kanciastego terenu jak na obrazie wzorcowym nie robimy.

## Sposoby (rozważone)

- **A. Modele w kodzie, w nowym stylu, oraz nowe światło i paleta.** [decyzja gracza: wybrany] Podgląd stylu powstał tą samą metodą, więc wynik w grze będzie zgodny z podglądem. Zostają wszystkie dzisiejsze mechanizmy rysowania. Ograniczenie: drobne detale (rzeźbienia, faktura kory) nie wchodzą w grę.
- B. Gotowe modele 3D (ręczne albo generowane). Więcej szczegółu, ale trudno o spójny styl między setkami modeli. Trzeba by też od nowa zrobić obsługę plików, poziomów szczegółu, wiatru i odcieni. Odrzucone na teraz.
- C. Przyroda w kodzie, budynki jako gotowe modele. Wrócimy do tego przy budynkach.

## Projekt [propozycja Claude, o ile nie zaznaczono inaczej]

Prace idą w czterech etapach. Po każdym etapie robimy zrzut z gry w ujęciu podobnym do obrazu wzorcowego i porównujemy oba obrazy obok siebie. Gracz ogląda wynik przed następnym etapem.

### Etap 1. Światło, mgiełka i korekcja barw

Daje największą zmianę i dotyczy całego obrazu, więc idzie pierwszy. Pliki: `SkyView.cs` (cykl dnia), `GameBootstrap.cs` (mgła i obróbka obrazu).

- **Słońce w dzień cieplejsze.** Kolor światła w południe ok. (1, 0.88, 0.72) zamiast prawie białego (1, 0.97, 0.90). Rano i wieczorem zostaje złoto-pomarańczowe, jak dziś.
- **Światło otoczenia cieplejsze i trochę jaśniejsze.** W dzień niebo ok. (0.62, 0.62, 0.62) zamiast niebieskawego, a horyzont lekko piaskowy. Cienie dzięki temu nie są sine, tylko ciepłoszare, jak na wzorcu.
- **Miękkie cienie.** Słabsze w dzień (siła ok. 0.75 zamiast 1). Miękkie krawędzie już są w ustawieniach PC.
- **Mgiełka cieplejsza, kremowo-szara**, ok. (0.80, 0.79, 0.74) w południe zamiast niebieskiej. Gęstość zostaje bez zmian: odległości 500 m – 3 km są już dobrane do mapy. Rano i wieczorem mgiełka nadal bierze barwę zorzy. Niebo w zenicie zostaje niebieskie, ale bardziej przygaszone.
- **Obróbka obrazu.** Neutralne odwzorowanie tonów zamiast filmowego (ACES przyciemnia i nasyca, a wzorzec jest jaśniejszy i łagodniejszy), lekko ciepły filtr ok. (1, 0.97, 0.91), nasycenie +4, kontrast +5, poświata 0.5, przyciemnienie rogów 0.2.
- Noc i księżyc bez zmian.

### Etap 2. Paleta terenu, trawy i wody

Pliki: `GroundTextures.cs`, `MapView.cs` (kolory gruntów), `GrassView.cs` / `Grass.shader`, `FlowerView.cs`, `Water.shader` (tylko barwa).

- **Trawa i łąki: oliwkowa zieleń**, ok. (108, 142, 62), jak na wzorcu. Ma być mniej żółto-sina niż dziś i mniej jaskrawa niż w wersji 1.
- **Skała gór cieplejsza.** Szarobrązowa, ok. (138, 132, 124), z zachowaniem różnic między granitem, wapieniem i piaskowcem. **Śnieg kremowobiały**, ok. (242, 241, 236), nie niebieski.
- **Mniej kontrastu w drobnej fakturze** (ok. o 40%), żeby ziemia była spokojna jak na wzorcu, a nie „ziarnista”.
- **Trawa 3D i kwiaty** dostają tę samą oliwkową zieleń. Kwiaty zostają kolorowe, ale trochę przygaszone.
- **Woda:** barwa lekko cieplejsza i bardziej zielonkawa. Odbicia, fale i brody bez zmian.

### Etap 3. Drzewa w nowym stylu

Plik: `VegetationView.cs`.

Cechy stylu z wersji 3, które przenosimy na wszystkie gatunki:
- **Korona z kilku dużych mas** zamiast wielu drobnych brył: 3–5 dużych brył na drzewo liściaste, wyraźnie zachodzących na siebie. Każda bryła to mało podzielona kula (ikosfera z jednym podziałem) z lekko nierówną powierzchnią.
- **Płaskie cieniowanie ścianek.** Każda ścianka ma jeden kolor, więc kanty są widoczne, jak na wzorcu. Kolor w wierzchołkach dostaje każda ścianka osobno.
- **Wyraźnie różne odcienie mas korony.** Sąsiednie bryły różnią się o ok. 10% jasności, a góra korony jest jaśniejsza. Dziś różnice są delikatniejsze.
- **Grube, krótkie pnie** o 6 bokach, lekko zwężane.
- **Paleta oliwkowa:** liście od ok. (60, 92, 40) do (100, 128, 50), pień ok. (96, 76, 56). Odcień każdego drzewa i płaty w lesie (`OsadaTreeTone`) zostają, siła bez zmian.
- **Sylwetki gatunków** mają się wyraźnie różnić:
  - świerk: 3–4 kanciaste stożki piętrami,
  - brzoza: smukła, z jasnym pniem i luźną koroną z 3 mas,
  - wierzba: szeroka, opadająca,
  - olcha: wąska i wysoka,
  - drzewo samotne: szerokie i niskie,
  - drzewo liściaste: okrągłe.
- **Zostają:** 3 wersje kształtu na gatunek, 3 poziomy szczegółu, wiatr i rysowanie hurtowe. Liczba trójkątów na pierwszym poziomie nie większa niż dziś.
- **Powalone drzewa** używają tych samych brył, więc zmienią się przy okazji.

### Etap 4. Krzaki, uschnięte drzewa, kamienie i rośliny przy wodzie

Pliki: `VegetationView.cs`, `VegetationView.Pebbles.cs`, `VegetationView.Waterside.cs`, `VegetationView.Wetland.cs`.

- **Krzaki:** 1–3 duże kanciaste masy zamiast wielu drobnych. Kwiaty głogu i dzikiej róży to kilka większych plam koloru, a nie dużo małych. Rodzaje, rozmiary i miejsca bez zmian.
- **Uschnięte drzewa:** grubsze konary, mniej drobnych gałązek, kanciaste pnie o 6 bokach, ciepła srebrzysta szarość. Huby i mech zostają jako większe, wyraźne plamy.
- **Kamienie, głazy i skałki:** mniej podzielone bryły z dużymi, płaskimi ścianami, cieplejsza szarość.
- **Trzciny, pałki, paprocie i lilie wodne:** paleta oliwkowa. Kształty już są proste, poprawiamy je tylko tam, gdzie odstają od stylu.

## Jak sprawdzamy

- Po każdym etapie robimy zrzut z gry w południe, z ujęcia podobnego do wzorca: nisko, trochę z boku, z górą w tle. Zestawiamy go obok wzorca.
- Sprawdzamy też widok z typowej wysokości kamery strategii: czy sylwetki da się rozpoznać.
- Mierzymy liczbę klatek w gęstym lesie przed i po etapach 3 i 4. Spadek nie może przekroczyć ok. 5%.
- Testy symulacji (dotnet) muszą przechodzić. Zmiany dotyczą tylko wyglądu, więc nie powinny niczego w nich ruszać.

## Zostawione wykonawcy

- Dokładne wartości kolorów i parametrów światła: podane wyżej to punkt wyjścia z podglądu. Dobiera się je na zrzutach z gry, bo teren gry jest większy i bardziej zróżnicowany niż scena próbna.
- Sposób rozdzielenia ścianek przy płaskim cieniowaniu (osobne wierzchołki dla każdej ścianki albo pochodne w shaderze). Wybór według liczby wierzchołków i wyglądu przy wietrze.
- Kolejność gatunków w etapie 3.
