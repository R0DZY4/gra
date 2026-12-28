# Osada: dokument projektu gry

*Data: 2026-12-06 · Status: zaakceptowany*

Oznaczenia:
- **[decyzja gracza]** to rzecz ustalona przez autora gry w rozmowie.
- **[propozycja Claude]** to wybór Claude, który autor może zmienić.

---

## 1. O co chodzi i po co

Gra o budowaniu średniowiecznej osady w czasie rzeczywistym, z widokiem z góry, w 3D. Gracz zaczyna od garstki osadników na pustym terenie i od zera rozbudowuje wioskę. **[decyzja gracza]**

Łączy dwie rzeczy, które autor najbardziej lubi w innych grach:

1. **Swobodne budowanie bez siatki** (jak w Manor Lords). Gracz rysuje drogi dowolnie, mogą się wyginać, a budynki stawia gdzie i jak chce, także pod dowolnym kątem. Wioska ma wyglądać naturalnie, nie jak szachownica. **[decyzja gracza]**
2. **Pory roku i łańcuchy produkcji** (jak w Farthest Frontier). Rok ma swój rytm, a towary powstają w kilku krokach i są fizycznie noszone przez osadników między budynkami. **[decyzja gracza]**

**Cel końcowy:** gra wydana na **Steam**. **[decyzja gracza]**

**Sposób pracy:** Claude buduje grę, a autor nią kieruje, czyli decyduje, co i w jakiej kolejności jest dodawane. Autor musi przez cały czas rozumieć, co się dzieje w projekcie. **[decyzja gracza]**

## 2. Cele, czego nie robimy, czego unikamy

### Cele
- Wciągający rdzeń: budowanie bez siatki, pory roku i produkcja, które razem dają napięcie przetrwania („czy starczy jedzenia i opału na zimę?”).
- Kod gotowy na długie życie gry na Steam: zapis i wczytanie, przyspieszanie czasu, wydajność przy kilkuset osadnikach.
- Rozwój małymi etapami. Każdy etap da się uruchomić i sprawdzić w Unity.

### Na razie nie robimy (może później)
- Walki, napadów, armii. **[propozycja Claude]** Pory roku i produkcja mają wystarczyć do napięcia.
- Chorób, handlu, religii, rozbudowanego zadowolenia mieszkańców.
- Trybu wieloosobowego.
- Kampanii i fabuły.
- Ładnych modeli. Budynki i postacie do późnego etapu są prostymi bryłami (greybox). **[decyzja gracza]** Teren ma być low-poly, w stylu drzew (patrz 5.2). **[decyzja gracza z 2026-12-28]**

### Czego unikamy (porażka, nawet jeśli „działa”)
- Gra wygląda lub zachowuje się jak budowanie na siatce.
- Kod, którego autor nie jest w stanie śledzić ani kierować jego rozwojem.
- Konieczność przepisywania gry od zera, żeby dodać zapis gry, przyspieszanie czasu albo więcej osadników.
- Dopieszczanie grafiki, zanim rozgrywka jest ciekawa.

## 3. Ograniczenia

- **Silnik:** Unity 6000.3.29f1, URP, nowy Input System. Projekt już istnieje w `G:\gra`.
- **Platforma:** PC Windows (Steam). **[propozycja Claude]** Mac i Linux nie są w planie, ale niczego nie blokujemy.
- **Zespół:** autor i Claude. Nie ma grafika ani muzyka.
- **Licencje:** każdy model, tekstura, dźwięk czy czcionka w wersji na Steam musi mieć licencję komercyjną.
- **Wydajność:** **[propozycja Claude]** około 300 osadników i 200 budynków przy 60 klatkach na sekundę na średnim komputerze do gier.
- **Kod źródłowy:** git, z repozytorium na GitHubie `R0DZY4/gra`.
- **Język gry:** na start **angielski**. **[decyzja gracza]** **[propozycja Claude]** Wszystkie teksty interfejsu trzymamy w jednym miejscu, w tabeli tekstów, a nie wpisane w kod. Dzięki temu dodanie polskiego lub innego języka później to tylko tłumaczenie tabeli.

## 4. Sposoby budowy (rozważone)

| | Sposób | Zalety | Wady |
|---|---|---|---|
| A | Klasycznie: każdy osadnik i budynek to obiekt Unity, który sam sobą zarządza | najprościej, wszystko widać w edytorze | zwalnia przy kilkuset osadnikach; zapis gry kłopotliwy, bo stan jest rozrzucony po scenie |
| **B** | **Logika osobno, wygląd osobno**: symulacja to zwykły C#, Unity tylko wyświetla | prosty zapis i wczytanie, łatwe przyspieszanie czasu, łańcuchy produkcji można testować bez uruchamiania gry | trochę więcej porządku na starcie |
| C | Unity DOTS/ECS | wydajność na tysiące jednostek | trudny do czytania kod, gorsze narzędzia, przesada dla kilkuset osadników |

**Wybrano B. [decyzja gracza]** Uzasadnienie: gra na Steam potrzebuje zapisu i przyspieszania czasu, a pory roku i produkcja to czysta logika, którą najlepiej trzymać z dala od grafiki.

## 5. Jak gra działa

### 5.1 Architektura (sposób B)

Projekt dzieli się na dwie warstwy:

- **Symulacja** (`Assets/Scripts/Simulation`, osobny assembly `Osada.Simulation`). Zwykły C#, który **nie korzysta z obiektów sceny Unity**. Dozwolone są tylko typy matematyczne, czyli `Unity.Mathematics` albo własne. Przechowuje **cały stan gry**: czas, pogodę, zasoby, budynki, drogi, osadników i zadania. **[propozycja Claude]**
- **Widok** (`Assets/Scripts/View`, assembly `Osada.View`). Unity: kamera, rysowanie budynków i osadników, interfejs, sterowanie. Czyta stan symulacji i go wyświetla. Zmienia go wyłącznie przez **polecenia** (np. „postaw budynek X tu”, „zbuduj drogę po tych punktach”, „zmień prędkość”). **[propozycja Claude]**

Dzięki temu:
- **Zapis gry** to zapisanie stanu symulacji do pliku.
- **Przyspieszanie** to wykonywanie większej liczby kroków symulacji na klatkę.
- **Testy** (Unity Test Framework, tryb EditMode) sprawdzają produkcję, pory roku i potrzeby osadników bez uruchamiania gry.

**Krok symulacji:** stały, **[propozycja Claude]** 10 kroków na sekundę czasu gry. Prędkości: pauza, ×1, ×2, ×4. Widok płynnie interpoluje ruch między krokami.

### 5.2 Teren i mapa

**Mapa jest losowana przy każdej nowej grze. [decyzja gracza]** Ustalenia z rozmowy z 2026-12-06. Szkic generatora, na którym je uzgodniono, leży w `.superpowers/brainstorm/mapy/krajobraz-v6.html`, poza git.

- **Rozmiar:** około **2×2 km** (2048×2048 m), na Unity Terrain. **[decyzja gracza]** Wzgórza i lasy mają tę samą wielkość co w szkicu 1 km, więc na większej mapie jest ich po prostu więcej. Liczba rzek i pasm górskich się nie zmienia, a pasma są dłuższe. **[propozycja Claude]**
- **Za brzegiem mapy teren ciągnie się dalej. [decyzja gracza]** Wokół mapy leży niedostępna okolica tylko do oglądania: dalsze wzgórza, lasy i góry, a rzeki płyną dalej. Na horyzoncie okolica znika we mgle. Okolica nie trafia do zapisu, bo zawsze da się ją odtworzyć z ziarna.
- **Okolica jest losowa i ma własny krajobraz. [decyzja gracza]** Ma swoje pasma górskie i masywy oraz 1–3 rzeki płynące obok mapy. Rzeki z mapy płyną dalej i wiją się, a ich lustro dalej opada z biegiem. Za brzegiem rzeka odpływa od mapy i nigdy na nią nie wraca (inaczej urywałaby się przy granicy) **[decyzja gracza]**. Na granicy wszystko łagodnie przechodzi w teren mapy.
- **Woda wygląda jak woda i zachowuje się naturalnie. [decyzja gracza]** Jasna, nasycona, lekko stylizowana woda: turkusowa na płyciźnie, ciemnoniebieska w nurcie, z pianą przy brzegu, błyskami słońca i odbiciem nieba. Przy brzegu woda rytmicznie podchodzi i się cofa. Rzeki płyną szybciej w wąskich miejscach i w głębokim nurcie, wolniej przy brzegu.
  - **Wygląd rzeki z 2026-12-28 [decyzja gracza: fale, piana i odbicia do poprawy, kolory na razie bez zmian]:** drobne iskry słońca zamiast białych plamek, smugi nurtu widoczne z wysoka, poszarpana piana zależna od siły nurtu zamiast równej obwódki (później tego dnia [decyzja gracza]: więcej piany przy brzegach i na brodach), trochę mocniejsze odbicia z góry [szczegóły: propozycja Claude]. Projekt: `2026-12-28-wyglad-rzeki-design.md`.
  - **Realistyczne odbicie [decyzja gracza z 2026-12-10]:** w wodzie odbijają się brzegi, trzciny, drzewa i góry, a w pozostałych miejscach niebo. Odbicie drży na falach, a jego siła zależy od kąta patrzenia, jak na prawdziwej wodzie: z góry woda jest przejrzysta, pod małym kątem prawie lustrem.
    - **[decyzja gracza z 2026-12-10, poprawka bagien]** Woda bagna to ciemne, torfowe lustro, a nie mleczna tafla: z góry widać ciemną wodę, a pod małym kątem odbicia trzcin, drzew i nieba. [propozycja Claude] Obraz sceny do odbić ma pełną rozdzielczość, żeby cienkie trzciny odbijały się wyraźnie.
    - **[propozycja Claude]** Odbicie liczone z obrazu sceny (odbicie w ekranie): odbija się tylko to, co jest akurat na ekranie, a reszta to niebo. Odbicie jest trochę mocniejsze niż w naturze, bo gra zwykle patrzy z góry; woda stojąca odbija mocniej niż rzeka, bród słabiej.
- **Góry wyglądają naturalnie. [decyzja gracza]** Mają ostre granie, żebra i żleby, skałę w warstwach, piargi, hale na łagodnych zboczach i śnieg, który nie trzyma się stromych ścian. **Góry rzeźbi woda [decyzja gracza: realistyczne góry]:** generator puszcza po górskich zboczach tysiące kropli deszczu, które wyżłabiają żleby i odkładają materiał niżej, u podnóży. Na wzgórzach i łąkach erozji nie ma (trzyma je trawa i las), a przy brzegu mapy zanika, żeby teren zgadzał się z okolicą. Erozja żłobi najwyżej ok. 18 m, żeby nie ścinała gór do wysokości wzgórz. Zbocze doliny rzecznej nie jest bardziej strome niż ok. 30°: pod wysoką górą dolina robi się szersza zamiast urwiska. **[szczegóły: propozycja Claude]**
- **Dwa rodzaje gór. [decyzja gracza]** Oprócz gór wysokich, skalistych (jak Tatry: ostre granie, nagie skały, śnieg, piargi) są **góry zaokrąglone, zalesione (jak Beskidy)**: łagodne, okrągłe szczyty i długie grzbiety, prawie po sam wierzchołek porośnięte lasem iglastym, na szczytach polany i hale, prawie bez śniegu i z niewielką ilością skał. Spokojne i zielone, ale wciąż duże. Nadal są górami: nie da się po nich chodzić ani budować. **[propozycja Claude:]** rodzaj gór losowany dla całej mapy (wszystkie jej góry i góry okolicy są takie same), mniej więcej co druga mapa ma Beskidy. Beskidy: okrągły przekrój bez zaostrzonej grani, łagodne garby zamiast żeber, siodła zamiast wyraźnych przełęczy, erozja żłobi najwyżej ok. 7 m (las trzyma ziemię); trochę niższe i węższe od Tatr, żeby zajmowały tyle samo mapy (średnio ok. 5%), szczyty zwykle ok. 105–150 m. Las gęsty z polanami do ok. 105 m, wyżej hale z pojedynczymi kępami drzew; skała dopiero na urwiskach (nachylenie od ok. 1,55), piargów nie ma, śnieg tylko na rzadkich szczytach powyżej ok. 130 m. Wysokie wzgórza u stóp Beskidów porasta las, a nie hala.
- **Skała gór zależy od ich rodzaju. [decyzja gracza]** Jak w prawdziwych górach. Tatry: granit (szary, chłodny, drobnoziarnisty, ciemniejsze urwiska), wapień (jasnoszary, prawie biały, „kredowy”; w grze kremowoszary z ciemniejszymi spoinami ławic, żeby nie mylił się ze śniegiem) albo oba, z płynnym przejściem: granie i szczyty z granitu, niższe zbocza i boczne żebra z wapienia. Beskidy: piaskowiec (ciepły, szarobrązowy, miejscami rudawy) na urwiskach i w skałkach, a łupek (ciemnoszary, warstwowany) tylko tam, gdzie woda wcięła się głębiej, w wąwozach rzek. **[propozycja Claude:]** trzy odmiany Tatr losowane równie często; granica granitu i wapienia faluje wokół ok. 87 m; łupek do ok. 12–24 m nad rzeką w promieniu ok. 60 m. Skałki na wzgórzach mają kolor skały gór mapy. Tylko obraz (`MapRecipe.Bedrock`).
- **Rzeki płyną jak prawdziwe. [decyzja gracza: realistyczne rzeki]** Dolina rzeki wije się dużymi łukami, a samo koryto meandruje w dolinie: pętle mają zaokrąglone, skośne łuki, a długość meandra rośnie z szerokością rzeki (ok. 13 szerokości). Są odcinki prawie proste i odcinki z dużymi zakolami. **Bez nienaturalnych skrętów [decyzja gracza]:** koryto nigdzie nie skręca ciaśniej niż łuk o promieniu ok. 1,5 szerokości rzeki, więc nie ma zawrotek z wąskim cyplem, kanciastych zakrętów ani „baniek” przy ujściach; pętla nie zawraca o więcej niż ok. 145° **[liczby: propozycja Claude]**. Rzeka poszerza się z biegiem (i za ujściem dopływu), a jej szerokość płynnie się zmienia: są dłuższe szersze i węższe odcinki, drobne przewężenia i rozlewiska, przy łagodnych brzegach rzeka jest szersza, w stromej dolinie węższa (od ok. 0,65 do 1,4 zwykłej szerokości) **[decyzja gracza; liczby: propozycja Claude]**, a jej lustro opada: główna rzeka o ok. 8 m na mapie, dopływ wpada na poziomie rzeki głównej. Na zewnątrz zakola nurt jest głęboki i brzeg stromy, od wewnątrz płycizna (łacha). **[szczegóły: propozycja Claude]**
  - **Łachy, wyspy i skarpy. [decyzja gracza]** Na zewnątrz ostrego zakola koryto jest strome i głębsze, ale tylko pod wodą; brzeg nad wodą nie ma już osobnego garbu skarpy (dawny wał ok. 2,5 m robił nienaturalne grzbiety i rowy, gracz kazał to naprawić). Od wewnątrz zakola brzeg jest łagodny. Nurt przechodzi z jednej strony koryta na drugą płynnie, na długości ok. 2 szerokości koryta, bez poprzecznych rowków na dnie **[propozycja Claude]**. Od wewnątrz ostrego zakola płycizna wychodzi nad wodę jako żwirowa łacha (do ok. 45% szerokości koryta, 0,1–0,45 m nad lustrem, bez drzew). Na szerokich, prostych odcinkach zdarza się wydłużona wysepka w nurcie, porośnięta wierzbami (rzadko: 0–2 na mapę, zwykle 40–200 m², co najmniej kilkanaście metrów długości, bez wysepek 1×3 m). Wokół łach i wysp dno łagodnie się wypłyca. Przy brodach i wodospadach ich nie ma. **[liczby: propozycja Claude]**
  - **Łączenie rzek płynne. [decyzja gracza]** Tam, gdzie dopływ wpada do rzeki, dno przechodzi płynnie: nurt dopływu na ostatnich ok. 40–80 m przestaje się wychylać na zakolach i ma symetryczny przekrój, a jego głębokość wygasa w ostatnich ok. 1,8 szerokości koryta i dno łagodnie łączy się z dnem rzeki głównej, bez ciemnej, głębokiej plamy przy ujściu. **[odległości: propozycja Claude]**
- **Na razie bez potoków i bagien. [decyzja gracza]** Jedyną wodą na mapie są rzeki. Potoki i bagna usunęliśmy, bo nie wyglądały dobrze; mogą wrócić później w nowej formie.
- **Mokradła: starorzecza i olsy. [decyzja gracza]** Na razie tylko wygląd: woda i drzewa (bez trzcin, turzyc, mchu, kęp i mgły). Da się po nich chodzić i budować jak po łące, nie zmieniają kosztów ruchu. Miękkie brzegi, żadnych niebieskich plam w trawie. W każdej grze **0–3 starorzeczy i 0–3 olsów**, losowanych niezależnie **[liczby: propozycja Claude]**.
  - **Kształty są losowe i różnorodne [decyzja gracza]**: żadne dwa mokradła nie wyglądają jak skopiowane, a woda stojąca ma zawsze płaską taflę.
  - **Starorzecze:** oczko ciemnej, spokojnej wody o losowym kształcie, obok rzeki, w płaskim i szerokim odcinku doliny. Kształt płynnie miesza półksiężyc, wydłużone S i prawie prosty pas; szerokość zmienia się wzdłuż oczka, brzeg jest poszarpany, czasem jest mała wysepka, a czasem starorzecze jest częściowo zarośnięte i rozpada się na łańcuch 2–4 oczek wzdłuż dawnego koryta **[decyzja gracza]**. Długość ok. 70–240 m, szerokość 8–18 m **[propozycja Claude]**. Leży na polanie, a po brzegach rosną wierzby i olchy. Gdy rzeka nie ma płaskiego odcinka, starorzecza nie ma.
  - **Biom bagien [decyzja gracza]:** cały obszar, który jest bagnem, a nie pojedyncza plama. **0–1 na mapę, mniej więcej w co trzeciej grze; 300–600 m, wydłużony, z poszarpaną granicą [propozycja Claude]**. Leży w niskim, płaskim miejscu: w szerokiej dolinie przy rzece albo w rozległym zagłębieniu z dala od rzek (mniej więcej połowa bagien) **[decyzja gracza]**, nigdy na zboczu, w górach ani przy wodospadzie. W środku gęsta mozaika oczek i rozlewisk ciemnej, stojącej wody różnej wielkości (połączonych i osobnych) z jednym płaskim lustrem; między nimi kępy olch i wierzb, nie zwarty las; podłoże jak mokra łąka. Na skraju bagno łagodnie przechodzi w mokrą łąkę, łęg albo las. Woda bagna nie dochodzi do samej rzeki (zostaje pas ok. 10–20 m), więc nie ma schodków między lustrem bagna a rzeką **[wygląd: propozycja Claude]**. Woda bagna nigdy nie stoi ścianą nad niższym lądem: oczka leżą tylko w środkowej części bagna, gdzie grunt jest wyrównany, a ląd wokół nich jest co najmniej na wysokości lustra (na zboczu niski wał, najwyżej ok. pół metra). Oczko, które mimo to styka się z niższym terenem, spływa całe i zostaje po nim suche zagłębienie **[decyzja gracza: naturalnie i realistycznie; szczegóły: propozycja Claude]**. Starorzecza i olsy nie lądują w jego środku. **Przy samej rzece grunt bagna przechodzi płynnie w zwykły brzeg (bez ściany nad korytem) [propozycja Claude]. Rzeka płynąca obok bagna nabiera trochę jego barwy: płynnie, najmocniej tuż przy bagnie, ok. 80 m dalej już zwykła rzeka [decyzja gracza; odległość i siła barwy: propozycja Claude]. Gdzie taka rzeka wpada do jeziora, ich wody mieszają się naturalnie: przy ujściu woda jeziora ma barwę wpływającej rzeki (także zabarwionej przez bagno), a dalej płynnie przechodzi w wodę jeziora [decyzja gracza]; mieszanie na ok. 90 m, barwa rzeki rozmyta na ok. 30 m, żeby między wpływem i wypływem nie było ostrej linii [propozycja Claude]. Uschnięte drzewa [decyzja gracza]: stojące nagie pnie złamane na różnej wysokości (ok. 3–11 m), martwe drzewa z kilkoma gołymi gałęziami, przewrócone kłody (często leżące w wodzie, tuż pod lustrem) i niskie pniaki; najwięcej w biomie bagien, trochę w olsach, pojedyncze przy starorzeczach, nigdy w rzece ani w wodzie głębszej niż ok. 1 m. Gęstość: na bagnie średnio jedno na ok. 210 m², w olsie na ok. 900 m², przy starorzeczu na ok. 3000 m²; wyblakłe, srebrzystoszare drewno z ciemnymi, mokrymi końcami [propozycja Claude].** Tylko wygląd.
  - **Ols:** wydłużony, nieregularny (często wygięty) płat od kilkudziesięciu do ponad stu metrów w wilgotnym, płaskim miejscu przy rzece, a także z dala od rzek: w zagłębieniu na łące albo na skraju lasu (mniej więcej co drugi ols) **[decyzja gracza; proporcja: propozycja Claude]**. Gęste olchy, a między nimi płaty płytkiej, ciemnej wody wyraźnie różnej wielkości i kształtu: od małych kałuż po większe, rozgałęzione rozlewiska **[decyzja gracza]**. Na skraju ols przechodzi w zwykły las albo łęg.
- **Jeziora i stawy. [decyzja gracza]** Tak jak mokradła: tylko wygląd, woda i drzewa (bez trzcin i innych roślin, te dojdą później). Nie są przeszkodą: osadnicy przechodzą przez nie jak przez łąkę, nie zmieniają kosztów ruchu ani budowania. Stawów górskich nie ma; stawy rybne kopane przez gracza będą później jako budynek. Brzegi łagodne, bez ostrych krawędzi i niebieskich plam w trawie. Losowane z ziarna, niezależnie od mokradeł: **0–2 jeziora i 0–4 stawy** na mapę **[liczby: propozycja Claude]**. **Jezioro jest losowo przy rzece albo osobno [decyzja gracza]** (ok. 3 na 5 przy rzece; gdy przy rzece nie ma miejsca, jezioro powstaje osobno) **[propozycja Claude]**.
  - **Jezioro osobne [decyzja gracza]:** w zagłębieniu terenu, co najmniej ok. 60 m od rzeki, ok. 120–340 m, wydłużone w losowym kierunku, czasem wygięte, z zatokami i cyplami. Lustro na wysokości najniższego miejsca brzegu, a cały brzeg wokół jest co najmniej tak wysoki, więc woda nigdzie nie stoi ponad lądem; w misie jeziora teren najwyżej ok. 7 m nad lustrem (płaska niecka, nie zbocze). Brzegi łagodne, wokół łąka z kępami łęgu albo las do brzegu **[liczby: propozycja Claude]**.
  - **Jezioro w dolinie:** od ok. 200 do ok. 450 m, z zatoczkami, w szerokiej dolinie tuż przy rzece, która do niego wpływa (woda jeziora łączy się z rzeką). Wokół łąka i kępy łęgu (wierzby, olchy). Woda spokojna, bez nurtu, jaśniejsza i mniej mętna niż w mokradłach **[odcień: propozycja Claude]**. Tam, gdzie rzeka wpływa do jeziora, kolor wody płynnie przechodzi z rzecznego w jeziorny (na ok. 50 m), a piana przy brzegach rzeki znika przy jeziorze **[decyzja gracza; odległość: propozycja Claude]**. Dno też przechodzi płynnie: nurt rzeki od strony jeziora i dno jeziora przy rzece schodzą do tej samej głębokości, bez płytkiego progu (poza brodami); woda rzeki i jeziora jest jedną powierzchnią, bez widocznego paska na styku **[decyzja gracza]**. Lustro jeziora nigdy nie stoi wyżej niż ląd wokół ani nad rzeką za wodospadem: jezioro powstaje tylko przy odcinku rzeki, który na długości jeziora opada najwyżej o ok. 1,5 m, i tylko tam, gdzie brzeg wokół trzyma wodę (najwyżej ok. 0,3 m niżej niż lustro) **[decyzja gracza; liczby: propozycja Claude]**.
  - **Mały staw:** kilkadziesiąt metrów, w zagłębieniu na łące albo w lesie. Woda spokojna i ciemna, po brzegach drzewa, tuż przy wodzie wolne miejsce.
- **Wodospad. [decyzja gracza]** Pojawia się **losowo** i jest **tylko wyglądem** (bez mechaniki; młyn wodny może dojść później). Rzeka spada z progu skalnego: biała, spieniona woda leci w dół, na dole kocioł ze wzburzoną, spienioną wodą, wokół lekka mgiełka wodna, po bokach skały. Bez kaskad i bez nowych roślin; brody bez zmian. **0–2 wodospady na mapę [propozycja Claude]**, tylko tam, gdzie teren wzdłuż rzeki naturalnie stromo opada (przy górach, w wąwozie, przy przecięciu pasma); na wielu mapach wodospadu nie ma (w próbie ok. 1 na 4 mapy). Próg ma 4–14 m, ok. 1/3 spadku terenu **[propozycja Claude]**; rzeka nad progiem płynie o tyle wyżej. Ostry jest tylko sam próg w korycie: dalej od rzeki teren schodzi łagodnie, bez ściany przez dolinę.
  - **Wygląd wodospadu naturalniej, z kamieniami i dekoracjami. [decyzja gracza]** Woda nie spada jednolitą białą taflą: w poprzek progu są pasma białej wody i pasma, przez które prześwituje woda (co ok. 3–6 m). Skały przy progu nie tworzą prostokątnej plamy: ich zasięg zmienia się nieregularnie, mają trawiaste języki i sięgają dalej tylko na stromym zboczu. Dekoracje (tylko wygląd): po bokach progu 3–5 dużych, kanciastych bloków (2–4,5 m) ze skały gór mapy; na krawędzi progu 2–4 kamienie, o które rozbija się woda; w kotle i niżej 8–14 mokrych głazów wystających z wody (0,8–2,2 m), część na brzegu omszała; na brzegach kotła drobne kamienie i paprocie **[liczby i rozmieszczenie: propozycja Claude]**.
- **Brody jak prawdziwe. [decyzja gracza]** Bród jest szerszy (koryto do ok. 25% szersze w środku brodu), woda jest tam jaśniejsza (widać dno), bardziej pomarszczona i ma drobne płaty piany płynące z nurtem. Dno brodu jest kamieniste: otoczaki jasne i ciemniejsze, z ciemnymi szparami. Z płytkiej wody wystają kamienie (0,3–1 m, wierzch 2–15 cm nad wodą), gęściej w środku brodu; po obejrzeniu gracz dwa razy poprosił o więcej kamieni: teraz ok. 2,3 raza tyle co na początku, a na płyciznach brodu dochodzą kamyki 20–50 cm **[liczby: propozycja Claude]**. Koszt przejścia bez zmian.
- **Jary. [decyzja gracza]** Wcięcia w kształcie V w zboczach wzgórz, 5–20 m głębokie, 60–220 m długie, z 0–2 bocznymi odnogami; zarośnięte lasem lub krzakami, na dnie suche, żwirowe koryto i kamienie. Losowo, ok. 4–13 na mapę, tylko na zboczach wzgórz, z dala od wody. Tylko kształt terenu i wygląd: nie zmieniają tego, gdzie da się przejść, i nie mają pionowych ścian **[decyzja gracza]**; zbocza jaru ok. 30–37° **[liczby: propozycja Claude]**.
- **Przełomy rzek. [decyzja gracza]** Gdzie rzeka naturalnie przecina pasmo górskie (góry po obu stronach rzeki w odległości ok. 30–90 m), dolina robi się węższa i głębsza, ze stromymi skalnymi ścianami w kolorze skały gór mapy; nie na każdej mapie (w próbie ok. 18 na 30). Strome ściany są tylko w przełomach w górach, gdzie i tak nie da się przejść **[decyzja gracza]**; nachylenie ściany do ok. 60°, przejście w zwykłą dolinę na ok. 100 m **[liczby: propozycja Claude]**.
  - **Ściany przełomu jak w prawdziwych górach. [decyzja gracza]** Ściana nie jest jedną gładką, gołą płachtą. Po zewnętrznej stronie zakola jest stroma i skalista, po wewnętrznej łagodniejsza i zalesiona, a wzdłuż przełomu miejscami jest urwisko, a miejscami zalesiony stok aż do wody. Na łagodniejszych odcinkach są żleby (zielone rynny) i żebra między nimi. Las schodzi po zboczu wszędzie, gdzie nie jest naprawdę stromo, z polanami i rzadszym skrajem; goła skała tylko na najbardziej stromych miejscach, a i tam rosną pojedyncze, krzywe drzewa. Skała układa się w poziome ławice: stroma ściana i nad nią porośnięta półka (piaskowiec i wapień wyraźnie, granit słabiej), z ciemnymi spoinami w kolorze skały. U stóp skał rumowisko: piarg z kamieniami i głazami, częściowo zarośnięty krzakami i paprociami. W przełomie rzeka żyje: szybszy nurt, bystrzyny z białą wodą, głazy w korycie z pianą wokół i kamieniste łachy przy brzegu; na dnie doliny wąski pas łęgu i kępy krzaków **[decyzja gracza]**. **[liczby: propozycja Claude]** urwisko do ok. 60°, zalesiony stok ok. 40°; ławice co ok. 5 m (piaskowiec), 3,8 m (wapień), 7 m (granit); głazy w korycie 1–2,6 m. Las na zboczach to zwykły las, więc tak jak każdy las spowalnia ruch; rodzaj terenu się nie zmienia.
- **Las i hale w Beskidach. [decyzja gracza]** Strome zbocza wzgórz porasta las także poza przełomami (od ok. 17–24° nachylenia), z polanami; płaskie łąki zostają otwarte. Górna granica lasu jest nierówna: las wchodzi na halę językami (ok. 100 m), a pod halą rzednie stopniowo. Hala żyje: pojedyncze świerki i ich kępy rozrzucone po całej hali, niższe i pochylone przez wiatr, kępy krzewinek, kamienie i głazy wystające z trawy **[liczby: propozycja Claude: w kępie świerk na ok. 100 m², poza kępami na ok. 2000 m²; kamień na ok. 1000 m²]**. Skała w Beskidach jest wyraźna, a nie rozmazana: krótkie przejście trawa–skała i kanciaste bloki na gołej skale.
- **Las nie jest równo rozsypany. [decyzja gracza]** Drzewa stoją w skupiskach i z prześwitami (co ok. 30 m), a płaty starszych, większych i młodszych, mniejszych drzew mają po ok. 100 m **[liczby: propozycja Claude]**.
- **Las rzadszy. [decyzja gracza z 2026-12-13]** Po wejściu nowych modeli drzew (szersze korony) las i drzewa w ogóle pojawiają się rzadziej, a żadne drzewo lasu nie stoi tuż przy drugim. **[propozycja Claude:]** w gęstym lesie ok. 0,5 drzewa na kwadrat 4×4 m (było 0,8), na skraju 0,2 (było 0,3), odstęp od najbliższego drzewa lasu co najmniej 3,5 m; las za granicą mapy tak samo rzadszy; kępy świerków na halach rzadsze (świerk na ok. 150 m² zamiast 100 m²). Drzew w lesie jest mniej więcej o połowę mniej. Polany, kamienie i krzaki bez zmian; samotne drzewa i brzozy na wrzosowiskach już były rzadkie, więc zostały.
- **Kamienie nigdy nie wiszą w powietrzu. [decyzja gracza]** Każdy kamień, głaz i blok stoi na najniższym punkcie gruntu pod sobą (na zboczu, progu wodospadu i dnie rzeki). Kamień w wodzie, który leżąc na dnie nie wystawałby nad wodę, nie jest rysowany.
- **Bez skały na płaskim. [decyzja gracza]** Przy wodospadzie goła skała jest tylko tam, gdzie teren się wznosi lub opada (brzegi kotła, boki progu, od ok. 14° nachylenia **[propozycja Claude]**); płaski brzeg przy wodzie to kamienisty żwir, dalej zwykła łąka.
- **Drzewa przyprószone śniegiem. [decyzja gracza]** Drzewa tam, gdzie widok maluje śnieg, mają jaśniejsze, białawe korony.
- **Brzozy na otwartym terenie rzadziej. [decyzja gracza]** Na wrzosowiskach ok. 2 razy rzadziej niż dawniej i nigdy bliżej niż ok. 15 m od innej **[liczby: propozycja Claude]**.
- **Powalone drzewa. [decyzja gracza]** Rzadko w lasach i na polanach leżą powalone drzewa: z koroną (iglaste lub liściaste jak las wokół) albo same kłody. Leżą wzdłuż gruntu, więc na zboczu żaden koniec nie wisi. **[propozycja Claude]** W lesie jedno na ok. 5700 m², na polanach i łąkach do ok. 25 m od lasu jedno na ok. 20 000 m²; z koroną ok. 45%, bez korony ok. 55%; nie w wodzie, na skale, śniegu ani stromym zboczu. Tylko wygląd.
- **Ściany przełomu nie są proste ani sztywne. [decyzja gracza]**
  - Linia ściany ma wysunięte ostrogi i wcięte zatoki, więc nie biegnie w stałej odległości od rzeki. **[propozycja Claude]** Co ok. 50–120 m przesuwa się do ok. 30 m w każdą stronę, a drobniej co ok. 20–40 m.
  - Na urwisku zostaje ok. 40% rzeźby stoku: płytkie żleby i żebra.
  - W górach zaokrąglonych (jak Beskidy) przełom to stromy, zalesiony stok, a nie skalne urwisko **[propozycja Claude]**.
- **Lekka mgła nad bagnami. [decyzja gracza]**
  - Niska, do kilku metrów, cienka i nierówna, gęstsza nad wodą i powoli płynąca. Pnie i trzcina z niej wystają.
  - Lekko kołysze się na boki. **[propozycja Claude]** Ok. 3 m w każdą stronę, tam i z powrotem co ok. 20–30 s. Faza zmienia się z miejscem i warstwą, więc mgła faluje, a nie przesuwa się cała naraz.
  - Słabsza nad starorzeczami, olsami, jeziorami i stawami.
  - Jest zawsze, ale lekka: nie zmienia się z porą dnia ani porą roku.
  - Zrobiona z półprzezroczystych płatów nisko nad ziemią, a nie z mgły przestrzennej.
  - **[propozycja Claude]** Cztery cienkie warstwy: ok. 0,3, 0,8, 1,5 i 2,4 m nad ziemią lub lustrem wody, każda wyżej rzadsza. Po warstwach powoli płyną (ok. 0,25 m/s) dwie warstwy szumu: płaty ok. 70 m i kłęby ok. 25 m.
  - **[decyzja gracza z 2026-12-10]** Mgła leży tylko nad wodą, w dolinie bagna, a nie na całym terenie bagna. Nad kępami, łąką i zboczami bagna jej nie ma.
  - **[decyzja gracza z 2026-12-10, poprawka]** Mgła pokrywa dno doliny bagna: wodę i niski grunt między oczkami (do ok. 1,5 m nad lustrem wody), a nie odrysowuje kształtu każdego oczka.
  - **[propozycja Claude]** Gęstość rośnie z ilością wody w okolicy (ok. 40 m): w środku bagna pełna, przy samotnym oczku słabsza; inne mokradła ok. 40% tego. Skraj mgły jest miękki (ok. 12 m). Z góry mgła jest cienka i prześwituje, z boku gęstsza, a tam, gdzie przecina brzeg, pień czy trzcinę, zanika płynnie.
  - Tylko wygląd.
- **Skała ma charakter. [decyzja gracza]** (Od 2026-12-28 teren przechodzi na low-poly, bez drobnej faktury.) Faktura skały to poziome ławice z ciemnymi spoinami, a nie spękana glina; każda ławica ma trochę inny odcień.
- **Trzy wyglądy lasu. [decyzja gracza]** Liściasty (dęby, buki) w dolinach i na niskich wzgórzach, iglasty (sosny, świerki) wyżej i w górach, a wąskim pasem wzdłuż rzek, na mokrej łące, **łęg nadrzeczny** z wierzb i olch. Rodzaje lasu różnią się **tylko wyglądem drzew**. Drzewostany tworzą płaty po kilkaset metrów. Rodzaj drzewa zapisuje symulacja.
- **Teren low-poly. [decyzja gracza z 2026-12-28, zastępuje „teren wygląda jak z prawdziwego świata” i „faktura zostaje”]** Ziemia ma się składać z płaskich, trójkątnych ścian w jednym kolorze, jak drzewa: na łąkach ledwo zaznaczonych, na zboczach, skałach i w górach ostrych. Przejścia między rodzajami ziemi biegną po krawędziach ścian. Kształt terenu i kolorystyka zostają. **[propozycja Claude:]** zmienia się tylko cieniowanie i kolor, a nie wysokość, więc drzewa i woda zostają na swoich miejscach. Stan: są trzy próbne wersje, gracz wybiera; do tego czasu w grze jest poprzedni wygląd, opisany dalej.
- **Poprzedni wygląd terenu (do zastąpienia).** Z daleka widać duże płaty (łąki, las, skała, śnieg). Z bliska ziemia ma drobną fakturę trawy, ziemi, skały, śniegu i żwiru, którą wydobywa światło; skała na stromych ścianach się nie rozciąga. Obraz ma ciepłą, miękką korekcję barw (neutralne tony, lekko ciepły filtr, poświata), światło dnia jest złotawe, cienie miękkie i ciepłoszare, a mgiełka kremowa [decyzja gracza 2026-12-13: styl wersji 3, patrz `2026-12-13-styl-grafiki-design.md`; wartości: propozycja Claude]. Paleta [decyzja gracza 2026-12-13; wartości: propozycja Claude]: łąki oliwkowe (na ekranie zieleń ok. 1,15–1,2 raza mocniejsza od czerwieni), skała przesunięta w stronę ciepłej szarości (granit nadal najchłodniejszy), śnieg kremowobiały, faktura ok. 40% spokojniejsza, kwiaty trochę przygaszone, woda cieplejsza i bardziej zielonkawa. Cienie sięgają ok. 280 m od kamery.
- **Trawa i krzaki. [decyzja gracza]** Wokół kamery (do ok. 140 m) rośnie trawa z pojedynczych źdźbeł, poruszana wiatrem (także powiewami przechodzącymi przez łąkę, zob. „Wiatr i ptaki”): gęsta na łąkach, rzadka w lesie i na halach, bez trawy w wodzie, na skale i w śniegu. Krzaki rosną na skraju lasu, w kępach na łąkach i nisko w górach. Trawa i krzaki są tylko obrazem, nie ma ich w symulacji.
- **Kwiatki. [decyzja gracza]** Widać je tylko z bliska, jak trawę: pojedyncze kwiaty między źdźbłami do ok. 140 m od kamery, z daleka łąka jest zielona. Drobne, w skupiskach, niezbyt gęste. Rodzaj według ziemi: żyzna łąka – białe rumianki i żółte mniszki; mokra łąka – żółte kaczeńce; sucha murawa – niebiesko-fioletowe dzwonki; hala – drobne kwiaty w różnych kolorach; wrzosowisko – kępki wrzosu; w lesie, na piargu, w wodzie i na skale brak. **[propozycja Claude:]** skupiska w trzech skalach (obszary ok. 150 m, plamy ok. 30 m, kępki ok. 5 m); rumianki i mniszki rosną osobnymi płatami; główki ok. 15 cm, większe niż w naturze, żeby było je widać nad trawą. Kwitną cały czas (pory roku: otwarte). Tylko obraz.
- **Rośliny mokradeł. [decyzja gracza]** Grzybienie i grążele na spokojnej, trochę głębszej wodzie starorzeczy, stawów i większych oczek bagna, nie przy brzegu i nie na rzekach. Rzęsa na małych, osłoniętych oczkach (olsy, małe oczka bagna, czasem zakątki stawów). Pałka w kępach w płytkiej wodzie tuż przy brzegu starorzeczy, stawów i oczek bagna. Trzcina zwartym pasem 3–15 m od płytkiej wody po mokry grunt nad nią przy starorzeczach, jeziorach (zwłaszcza w płytkich zatokach) i oczkach bagna. Kępy turzyc na mokrym gruncie tuż nad wodą, głównie na bagnie, trochę na skraju starorzeczy. Paprocie na wilgotnym, zacienionym gruncie pod olchami w olsach. **[propozycja Claude:]** pas trzciny ma przerwy co kilkadziesiąt metrów, w jeziorze kończy się na ok. 1 m głębokości, przy oczkach bagna jest węższy; pałka zaczyna się do ok. 3 m od brzegu w wodzie do 0,5 m; grzybienie od 3 m od brzegu w wodzie od ok. 0,45 m, płatami, co czwarty płat z białym, co siódmy z żółtym kwiatem; turzyce najgęściej do 6 m od oczek. Tylko obraz. Rzęsa to kożuch drobnych listków w plamach z przerwami wolnej wody, z luźnymi listkami na skraju, gęściej przy brzegu **[propozycja Claude]**.
- **Trzcina nad rzekami. [decyzja gracza]** Trzcina rośnie także nad rzekami, wzdłuż spokojnych odcinków, po wewnętrznej stronie zakoli, gdzie nurt jest słaby. Nad rwącymi odcinkami jej nie ma. **[propozycja Claude:]** odcinek jest spokojny przy spadku poniżej ok. 0,4%, a rwący od ok. 0,9% i w promieniu 80 m od wodospadów. Po wewnętrznej stronie zakola pas jest szerszy (do ok. 8 m od brzegu) i gęstszy, po zewnętrznej prawie go nie ma, na prostych odcinkach są rzadkie kępy. Kępy stoją w wodzie do ok. 0,8 m albo na brzegu do ok. 2 m nad wodą, pas ma przerwy co kilkadziesiąt metrów.
- **Drzewa poza lasem i polany. [decyzja gracza]** Na łąkach, z dala od lasu, stoją samotne, rozłożyste drzewa (krótki, gruby pień i szeroka, niska korona; na mokrej łące samotna wierzba) i małe kępy po 3–7 drzew. W głębi dużych lasów (las sięga co najmniej ok. 50 m w każdą stronę) są polany: nieregularne płaty łąki, zwykle ok. 15–50 m, ze skrajem rzadszego lasu. Na polanach rośnie trawa i leżą kamienie jak na łąkach. **[liczby: propozycja Claude: ok. 40–60 samotnych drzew i 15–25 kęp na mapę]**
- **Brzozy. [decyzja gracza]** Brzoza ma biały pień z czarnymi, poziomymi kreskami [decyzja gracza 2026-12-28: kreski także na modelach z Meshy; propozycja Claude: wycięte z powierzchni pnia w kodzie, widoczne do 160 m] i lekką, wąską, jasnozieloną koronę. Rośnie płatami na skraju lasu (między liściastymi i iglastymi), pojedynczo w głębi lasu i rzadko rozsiana na wrzosowiskach, gęściej w ich płatach. **[liczby: propozycja Claude: ok. 11% drzew to brzozy, na skraju lasu 15–75% zależnie od płatu]**
- **Buk, jesion i klon w lesie liściastym. [decyzja gracza z 2026-12-13]** Las liściasty nie jest już jednym ogólnym drzewem: dąb zostaje głównym drzewem, a obok rosną buki, jesiony i klony, każdy z własnym wyglądem w stylu ostrych brył i w 3 wersjach. Buk ma gładki, jasnoszary pień i gęstą, kopulastą koronę; jesion wysoki, prosty pień i lekką, ażurową, jaśniejszą koronę; klon krótszy pień i szeroką, okrągłą, gęstą koronę. **[propozycja Claude:]** buk rośnie płatami (buczyny, płaty ok. 150–250 m) na zboczach wzgórz i nisko w górach; jesion w wilgotnych dolinach, gdy w promieniu ok. 25 m jest mokra łąka, mokradło albo woda, a poza tym pojedynczo w nizinach; klon pojedynczo i w małych grupkach, częściej na skraju lasu. Na sprawdzonych mapach las liściasty to ok. 65% dębów, 16% klonów i po ok. 9% buków i jesionów. Gatunek wybierany z położenia, więc miejsca i wielkości drzew się nie zmieniły. Samotne drzewa na łąkach dalej wyglądają jak rozłożyste dęby; na śniegu nowe gatunki są przyprószone jak dąb. Na później: mniej krzaków pod bukami, a jesienią inne kolory każdego gatunku.
- **Drzewa z modeli Meshy. [decyzja gracza z 2026-12-13]** Drzewa to gotowe modele low-poly wygenerowane w Meshy (Assets/Resources/Trees, folder na gatunek), a nie bryły z kodu. Gdy gatunek ma kilka modeli, każde drzewo dostaje losowo jeden z nich [decyzja gracza]; każde drzewo ma dalej własną wielkość. **[propozycja Claude:]** los wersji z położenia drzewa; model sprowadzony do wysokości 1, z własnymi proporcjami, ale najwyżej 1,25 raza szerszy niż dawna bryła gatunku; pień i korona rozpoznane po kolorze tekstury i malowane kolorami gry (z tekstury tylko jasność); kępki trawy z modeli usunięte; z daleka (od 160 m) proste bryły w obrysie modelu; modele ponad 3000 trójkątów pomijane, gatunek bez modeli zostaje przy bryłach z kodu; wersja z liczby 0–2519, więc przy 1–10 modelach każdy wypada równie często; reguła importu sama ustawia nowe modele w folderze drzew. Świerk ma 10 wersji z Meshy [decyzja gracza 2026-12-15]. Stary dąb z uciętym pniem (`lisciaste_07_stary`) trafia się rzadziej niż inne dęby [decyzja gracza 2026-12-28; propozycja Claude: 4 razy rzadziej]. Tak samo zwisająca brzoza (`brzoza_09_zwisajaca`) [decyzja gracza 2026-12-28; propozycja Claude: 4 razy rzadziej]. Poniższy opis brył z kodu dotyczy tych zapasowych brył i widoku z daleka.
- **Drzewa dokładniejsze, różnorodne i w niejednolitych kolorach. [decyzja gracza z 2026-12-11]** Styl kanciastych brył zostaje (bez tekstur liści). Każdy gatunek (świerk, drzewo liściaste, wierzba, olcha, samotne drzewo, brzoza) ma **3 wersje kształtu**, losowane dla każdego drzewa. Z bliska drzewa liściaste mają koronę z kilku dużych, kanciastych mas i konary, a świerk 3–4 pięcioboczne ostrosłupy piętrami [decyzja gracza 2026-12-13: styl wersji 3, kształty jak w Diplomacy is Not an Option; wcześniej korona z wielu drobnych brył i 5 pięter]. Masy korony to **ostre bryły**: niepodzielone dwudziestościany (20 dużych ścian), mocno nierówne i losowo obrócone [decyzja gracza 2026-12-13, wybór z podglądu 4 wersji drzew; odmiany z pełniejszymi, wypukłymi bryłami odrzucone]. **[propozycja Claude:]** drzewo liściaste 4–5 mas (duża środkowa, 2–3 boczne, mała na szczycie), samotne drzewo 5–6 mas szeroko i nisko, wierzba 3–4 spłaszczone masy nawisające po bokach, olcha 3–4 masy jedna nad drugą, brzoza 3 wąskie masy przesunięte w bok; sąsiednie masy różnią się jasnością, wyższe są jaśniejsze; pnie ok. 1,3 raza grubsze; z bliska ok. 3 razy mniej trójkątów niż przed etapem 3 (np. drzewo liściaste 142 zamiast 462, świerk 45–55 zamiast 95); masy wyraźnie spłaszczone obracają się tylko wokół pionu; korona z daleka też z ostrych brył. Korona nie ma jednego koloru: bryły mają różne odcienie, wierzch jest jaśniejszy, spód i dolne bryły ciemniejsze, pień ciemnieje u dołu. Każde drzewo ma trochę inny odcień, a kępy drzew o średnicy kilkudziesięciu metrów są trochę żółtsze, ciemniejsze albo bardziej sine, więc las z góry jest cętkowany. Różnice są delikatne. Szczegóły: `docs/superpowers/specs/2026-12-11-drzewa-design.md`. **[propozycja Claude:]** odcień zapisany w bryle i paleta mnożona przez kolor materiału; rozrzut każdego drzewa do ok. ±10% jasności, płaty co ok. 60–75 m, siła 1,6 dobrana na oko; z bliska (do 160 m) 1,3–2 razy więcej trójkątów, dalej bez zmian; wersja drzewa wynika z jego położenia.
- **Krzaki: więcej rodzajów i rozmiarów. [decyzja gracza z 2026-12-11]** Lepsze modele krzaków, w tym samym stylu i z odcieniami jak drzewa, każdy rodzaj w 3 wersjach. **[propozycja Claude:]** rodzaje: leszczyna, głóg (białe kwiaty), dzika róża (różowe kwiaty), jałowiec (sinawy stożek z kępami), kosodrzewina i krzewinki na halach, podrost w gęstym lesie (młode świerki i buki, 2–4 m). Miejsca krzaków bez zmian; na łąkach ok. 40% kwitnie, na skraju lasu ok. 20%, w gęstym lesie ok. połowa to podrost; co ok. czternasty krzak jest duży (1,6 raza). Kwiaty przez cały rok (na razie).
- **Krzaki dopasowane do terenu. [decyzja gracza z 2026-12-13]** Na zboczu krzak nie wisi w powietrzu: jego spód idzie za pochyłością terenu, a sam krzak dalej rośnie pionowo. **[propozycja Claude:]** tam, gdzie teren pod koroną jest pofalowany, krzak jest wkopany tak, żeby żaden brzeg nie odstawał od ziemi (sprawdzane w 8 punktach na brzegu korony).
- **Drzewa nie wiszą na zboczach. [decyzja gracza z 2026-12-15]** Drzewo stoi na najniższym punkcie terenu pod swoimi korzeniami, więc szeroko rozłożone korzenie nowych modeli po stronie spadku dotykają ziemi, a po stronie wzniesienia chowają się w zboczu. Pień dalej rośnie pionowo. **[propozycja Claude:]** teren sprawdzany w środku i w 8 punktach na okręgu o promieniu ok. 1/5 szerokości drzewa (samotny dąb ok. 2,6 m, drzewo w lesie ok. 1–1,5 m), skalowanym z wielkością drzewa.
- **Uschnięte drzewa: lepsze modele. [decyzja gracza z 2026-12-11]** **[propozycja Claude:]** każdy rodzaj w 3 wersjach; krzywe pnie, huby na złamanych pniach, kikuty gałęzi, gałęzie wygięte i częściowo złamane, mech na kłodach i pniakach, pniaki złamane, ścięte piłą albo spróchniałe; drewno w różnych odcieniach.
- **Głazy narzutowe i kamyki. [decyzja gracza]** Głazy, mniejsze i większe kamienie leżą nie tylko w górach, ale też w zwykłym terenie. **[propozycja Claude:]** duże głazy narzutowe (2,5–5 m) rzadko, średnio jeden na kilka hektarów, na łąkach, wzgórzach i w lesie, gdzieniegdzie gęściej (pola głazów), w co trzecim miejscu z 1–2 mniejszymi obok; są w symulacji (`RockKind.Erratic`). Drobne kamyki (0,25–0,8 m, na żwirze 0,15–0,45 m, w grupkach po 1–3) są tylko obrazem i pojawiają się rzadko **[decyzja gracza]**: na zwykłej łące bardzo rzadko, częściej na suchych łachach żwiru, na piargach i w kamienistych płatach łąk, trochę częściej na stromych zboczach, rzadziej w lesie; widać je z bliska (do ok. 110 m).
- **Głazy i skałki. [decyzja gracza]** Na otwartych łąkach i wzgórzach leżą pojedyncze kamienie (0,6–1,5 m), a w kamienistych płatach (ok. 1/4 łąk) gęściej, po 1–3 obok siebie. W lesie leżą większe, omszałe głazy (1,2–2,6 m), częściej na zboczach. Ze wzgórz, na stromszych zboczach i przy szczytach, wystają skałki: grupy 3–7 kanciastych brył po 2–6 m. Nie ma ich w wodzie, na mokradłach, łachach ani w górach. Kamienie są zapisane w symulacji (`MapData.Rocks`), na razie tylko jako wygląd: nie zmieniają kosztów ruchu. Później mogą przeszkadzać w budowie i dawać kamień. **[liczby: propozycja Claude]**
- **Wydajność. [propozycja Claude]** Rośliny są rysowane hurtowo, z uproszczonymi kształtami z daleka; trawa jest liczona w całości na karcie graficznej.
- **Granica mapy jest delikatnie przyciemniona. [decyzja gracza]** Teren i drzewa za granicą są ciemniejsze i lekko wyblakłe.
- **Drzewa za granicą widać do 1 km od mapy. [decyzja gracza]** Dalej okolica ma już tylko kolor lasu.
- **Ziarno losowania:** każda mapa powstaje z jednej liczby (ziarna). To samo ziarno zawsze daje tę samą mapę. Zapis gry przechowuje ziarno i zmiany zrobione przez gracza, a nie cały teren. Można też podać ziarno ręcznie, żeby zagrać na tej samej mapie co ktoś inny. **[propozycja Claude]**
- **Bez pionowych ścian. [decyzja gracza]** Na lądzie teren nigdy nie urywa się pionową ścianą; dolina rzeki zmienia szerokość płynnie, także przy meandrach.
- **Charakter: pogórze. [decyzja gracza]** Pofałdowany teren z wieloma wzgórzami i dużo lasów. **Teren jest dość równy [decyzja gracza]:** wzgórza są niższe i łagodniejsze, więc łąki zajmują większość mapy (ok. 2/3–3/4).
- **Rozmieszczenie wszystkiego jest losowe. [decyzja gracza]** Skąd i dokąd płyną rzeki, ile ich jest i czy się łączą, gdzie są góry i lasy. Za każdym razem inaczej.

**Elementy krajobrazu na start [decyzja gracza]:** wzgórza, góry, las, rzeki, łąki, a z wody stojącej starorzecza, olsy, jeziora i stawy, do tego wodospady (potoki i bagna na razie usunięte). **Zwierzyna, żyzność gleby i złoża surowców dojdą później [decyzja gracza]**, jako kolejna warstwa tej samej mapy.

| Element | Jak wygląda i jak działa |
|---|---|
| **Łąki i inne tereny otwarte** **[decyzja gracza: sześć rodzajów ziemi]** | płaskie lub pofałdowane, otwarte. Najłatwiej się na nich buduje. Rodzaj ziemi widać po delikatnym odcieniu zieleni podłoża (tabela niżej). |
| **Wzgórza** | łagodne wzniesienia. Budować można, teren pod budynkiem się wyrównuje. Wymuszają kręte drogi. |
| **Góry** **[decyzja gracza: nie tylko na brzegach]** | strome i niedostępne: nie da się po nich chodzić ani budować, najwyższe mają śnieżne szczyty. Losowane jako 1–2 **pasma górskie** w środku mapy (losowe miejsce, kierunek i długość, z pogórzem dookoła) i 0–2 **pojedyncze masywy**. **Bez gór wzdłuż brzegu mapy [decyzja gracza]** (tworzyły długi grzbiet na granicy). **Góry są na każdej mapie, w rozsądnej ilości [decyzja gracza]:** każde pasmo i masyw ma grań wyraźnie ponad progiem gór, a nakładające się pasma nie sumują wysokości. Zwykle 1–3 grupy gór, razem ok. 1–9% mapy, szczyty ok. 100–170 m. **[liczby: propozycja Claude]** **Góry wyglądają naturalnie, jak w rzeczywistości [decyzja gracza]:** bez prostych grzbietów, prostokątów i schodków. Pasmo ma wijącą się grań o zmiennej szerokości i wysokości (szczyty i przełęcze) z bocznymi żebrami; masyw ma nieregularny zarys z płatami i wcięciami. Granica skał nie biegnie jedną poziomicą ani prostą linią, a zbocze doliny, którą rzeka wcina się w górę, ma żleby i żebra zamiast gładkiej ściany. Na lądzie nie ma prostych uskoków tam, gdzie dolina przechodzi między pętlami meandrów albo między dwiema rzekami. **[sposób: propozycja Claude]** |
| **Las** **[decyzja gracza]** | pojedyncze drzewa jako osobne obiekty w symulacji (pozycja, rodzaj), w skupiskach gęstych w środku i rzadszych na skraju. Rośnie na żyznej łące, mokrej łące i suchej murawie, nie na piargu ani wrzosowisku; rzadkie drzewa też na halach u stóp gór **[propozycja Claude]**. Trzy wyglądy drzew: liściasty, iglasty i łęg nadrzeczny (wierzby, olchy) wąskim pasem na mokrej łące wzdłuż rzek. **Wielkość drzewa zależy od miejsca, nie tylko od losu [decyzja gracza]:** w głębi lasu i w dolinach najwyższe, stare drzewa; na skraju lasu i na wiatrołomach (płaty młodnika w głębi lasu) młodsze i niższe; im wyżej w górach, tym niższe, przysadziste i karłowate. Każde drzewo jest lekko inaczej obrócone i pochylone (1–4°), na skraju lasu ku otwartej stronie, wysoko w górach mocniej, z wiatrem. **[liczby: propozycja Claude: skraj ok. 0,8, głąb ok. 1,1, dolina do 1,25, wiatrołom ok. 0,6 zwykłej wielkości; wysoko w górach do 40% niższe]** |
| **Rzeki** **[decyzja gracza: przeszkoda, głębokość ma znaczenie]** | 1–3 na mapę, płyną z dowolnej strony na dowolną, czasem się łączą. **Rzeki nigdy nie przechodzą przez siebie [decyzja gracza]**: rzeka, która dochodzi do innej, wpada do niej i tam się kończy. **Dopływ wpada pod ostrym kątem, z nurtem, jak w naturze, a nie prostopadle (w łącznym widoku brzegów najwyżej ok. 50°) [decyzja gracza; kąt: propozycja Claude]**. Pętle meandrów nie dotykają sąsiednich pętli tej samej rzeki. **Głęboka woda** jest nie do przejścia i trzeba nad nią postawić most. **Płycizna (bród)** daje się przejść wolniej. Szersze odcinki są płytsze. Na każdej rzece jest kilka losowych brodów (płaskie dno z ok. 1 m wody **[propozycja Claude]**). Gdzie rzeki się łączą lub jezioro styka się z rzeką, lustro wody jest wspólne i gładkie; uskok wody jest tylko na wodospadzie **[decyzja gracza]**. Rzeka może przeciąć pasmo górskie i utworzyć wąwóz. **Szerokość rzek jest bardziej losowa [decyzja gracza]:** rzeka główna ok. 10–34 m, dopływ ok. 7–20 m, częściej średnie niż skrajne, a wzdłuż biegu szerokość zmienia się mocniej niż dawniej (wąskie przewężenia i szerokie rozlewiska) **[liczby: propozycja Claude]**. **Brzeg nie jest równą linią [decyzja gracza]:** każdy brzeg osobno ma płytkie zatoczki i cyple (co ok. 10–30 m, do ok. 1/5 szerokości rzeki), więc koryto nigdzie nie wygląda jak dwie równoległe, idealnie gładkie linie **[liczby: propozycja Claude]**. **Brzegi zmieniają się wzdłuż biegu [decyzja gracza: nie wszędzie stromo]:** miejscami rzeka płynie szeroką doliną z płaskimi łąkami nad wodą i łagodnym zejściem do wody, a miejscami wąską, stromą doliną. |

**Rodzaje ziemi na terenach otwartych [decyzja gracza]:** każde miejsce mapy ma zapisany w symulacji rodzaj ziemi. Na razie to tylko zapis i wygląd, bez mechaniki; później posłuży do żyzności, pól, pastwisk i pasiek. Rodzaj ziemi **wynika z miejsca**: wysokości, odległości od wody i nachylenia, plus łagodna losowa plama, żeby granice nie były sztywne. Kolejność sprawdzania: piarg → hala → mokra łąka → wrzosowisko → sucha murawa → reszta to żyzna łąka.

| Rodzaj ziemi | Odcień zieleni **[decyzja gracza]** | Gdzie leży | Na później (nic z tego jeszcze nie budujemy) |
|---|---|---|---|
| **Żyzna łąka** | zwykła, średnia zieleń (bazowa) | doliny, niskie wzgórza; domyślny rodzaj, ok. 30–40% mapy | najlepsze pola |
| **Mokra łąka** | trochę chłodniejsza i ciemniejsza zieleń | wąski pas wzdłuż rzek, nisko | siano, bardzo żyzne pola, ale wiosną podtapiane |
| **Sucha murawa** | cieplejsza, lekko żółtawa zieleń | daleko od wody, plamami | budowa, pastwisko dla kóz i owiec |
| **Wrzosowisko** | oliwkowa zieleń; **nie zmienia koloru z porą roku** (kwitnienie zrobią rośliny) | suche, wyższe wzgórza bardzo daleko od wody | owce, pasieki |
| **Hala górska** | odrobinę jaśniejsza, świeża zieleń | wysoko, przy górach, na łagodnym nachyleniu | letni wypas |
| **Piarg** | szarozielony (to kamienie) | strome zbocza wysoko, u stóp gór | kamień |

**Kolory podłoża [decyzja gracza]:** rodzaje ziemi różnią się tylko delikatnym odcieniem zieleni, bez żółci, brązu, beżu i kolorowych plamek. Wszystkie mają podobną jasność: cieplej i żółtawo na sucho, chłodniej przy wodzie. Z daleka mapa wygląda jak spójna, naturalna zieleń, a rodzaje ziemi widać dopiero jako łagodne zmiany odcienia. W górach są jeszcze skała (urwiska) i śnieg, a w rzece dno. **[dokładne odcienie w 3D i progi: propozycja Claude]**

**Zasady grywalności [propozycja Claude]:** generator sprawdza każdą wylosowaną mapę i w razie potrzeby losuje ją ponownie lub poprawia:
- miejsce startu osadników jest na łące, blisko lasu i wody;
- z miejsca startu da się dojść do większości mapy, choćby przez brody;
- rzeki nie biegną tuż przy brzegu mapy;
- góry nie zajmują więcej niż około 1/4 mapy.

- Symulacja wewnętrznie dzieli mapę na **niewidoczną siatkę kosztów ruchu** do wyszukiwania ścieżek (komórka około 1 m). Gracz jej **nie widzi** i nie wpływa ona na stawianie budynków. Służy tylko do tego, żeby osadnicy znaleźli drogę. **[propozycja Claude]**
- Zasoby na mapie, czyli drzewa, złoża kamienia i zwierzęta, są obiektami symulacji z pozycją. Drzewa odrastają powoli.

### 5.3 Budowanie bez siatki (rdzeń 1)

**Drogi:**
- Gracz klika punkty, a droga układa się w gładką krzywą (Unity Splines). **[propozycja Claude]**
- Drogi mogą się łączyć i krzyżować. Koniec nowej drogi „przyciąga się” do istniejącej, tworząc skrzyżowanie.
- W symulacji droga to fragment **grafu dróg** (węzły i krzywe). Ruch po drodze jest szybszy, np. ×1,5. Osadnicy mogą też chodzić poza drogami, tylko wolniej.
- Budowa drogi kosztuje pracę (budowniczowie), ale w pierwszym etapie może być darmowa i natychmiastowa.

**Budynki:**
- Budynek stawia się w dowolnym miejscu i pod dowolnym kątem (obrót kółkiem myszy).
- Każdy budynek ma **obrys**, czyli prostokąt albo wielokąt. Nie może nachodzić na inne budynki ani drogi.
- **Nachylenie terenu [propozycja Claude]:** na łagodnym zboczu teren pod budynkiem **sam się wyrównuje** przy stawianiu, jak w Manor Lords. Na zbyt stromym miejsca nie da się użyć, a obrys świeci na czerwono. Zmiany terenu trafiają do zapisu gry i do siatki kosztów ruchu.
- **[propozycja Claude]** Budynek blisko drogi przy kładzeniu **sam obraca się frontem do niej**. To da efekt naturalnej wioski bez wysiłku gracza. Przytrzymanie klawisza wyłącza tę pomoc.
- Budowa przebiega w etapach: plac budowy → przyniesienie materiałów → praca budowniczych → gotowy budynek.

**Pola uprawne: rysowane dowolnie. [decyzja gracza]**
- Gracz klika kolejne punkty na mapie i zamyka kształt (wielokąt), jak w Manor Lords. Pole nie może nachodzić na budynki ani drogi.
- Plon zależy od **powierzchni pola** i **średniej żyzności ziemi** pod nim. Żyzność jest odczytywana z mapy, więc podgląd pokazuje ją już podczas rysowania.
- Narzędzie do rysowania kształtów jest wspólne i później posłuży też do działek mieszkalnych.

**Działki mieszkalne (później):** rysowanie działek domów wzdłuż drogi, jak w Manor Lords, to rozszerzenie w późniejszym etapie. Na start domy stawia się jak inne budynki. **[propozycja Claude]**

### 5.4 Pory roku (rdzeń 2)

- Rok = 4 pory: wiosna, lato, jesień, zima. Pora roku ma 6 dni.
  - **[decyzja gracza z 2026-12-10]** Doba trwa 6 minut przy prędkości ×1 (wcześniej 2 minuty), więc pora roku to ok. 36 minut, a rok ok. 2,4 godziny.
- Kalendarz: dzień i noc oraz numer dnia w porze roku. Noc oznacza krótszą pracę.
- Co zmieniają pory roku:
  - **Wiosna:** siew na polach.
  - **Lato:** wzrost upraw, zbieranie jagód.
  - **Jesień:** żniwa. Plony niezebrane przed zimą przepadają.
  - **Zima:** brak upraw i jagód, a domy zużywają **opał**. Bez opału ludzie marzną, a bez jedzenia głodują. Osadnicy chodzą wolniej przez śnieg.
- Widok pokazuje porę roku prostymi środkami: kolor terenu, śnieg i światło.

#### Słońce, noc i chmury [decyzja gracza z 2026-12-10]
- **Słońce wędruje z zegarem gry.** Rano wschodzi nisko na wschodzie, w południe stoi najwyżej, wieczorem zachodzi na zachodzie. Cienie drzew i gór obracają się i wydłużają w ciągu dnia.
  - **[propozycja Claude]** Wschód o 6:00, zachód o 18:00 (na razie tak samo w każdej porze roku). W południe słońce stoi na południu, ok. 55° nad horyzontem. Kąt światła nie schodzi poniżej ok. 4°, więc cienie są długie, ale nie nieskończone.
  - **[propozycja Claude]** Gra zaczyna się o 7:00 pierwszego dnia, a nie o północy.
- **Barwa światła zależy od pory dnia.** Rano i wieczorem światło jest ciepłe, złotopomarańczowe, a cienie długie. W południe jest białe i jasne. Przy zachodzie niebo nad horyzontem robi się pomarańczowo-różowe, najmocniej po stronie słońca. Daleka okolica rozpływa się w barwie nieba nad horyzontem.
  - **Mgiełka w oddali [decyzja gracza z 2026-12-11]:** odległe góry i lasy są jaśniejsze i bardziej niebieskawe. **[propozycja Claude]** Mgła rośnie z kwadratem odległości: ok. 6% na 500 m, 22% na 1 km, 63% na 2 km, 90% na 3 km. Za dnia jej barwa to horyzont przesunięty o ok. 40% ku jasnemu błękitowi; o świcie i zmierzchu ma barwę zorzy, nocą barwę nocnego horyzontu.
- **Noc.** Po zachodzie światło jest przyciemnione, chłodne i niebieskawe, a na niebie są księżyc i migoczące gwiazdy. Noc jest ciemna tylko lekko, nie czarna, żeby gra pozostała czytelna.
  - **[propozycja Claude]** Nocą to samo światło świeci jako księżyc z przeciwnej strony nieba, ok. 40% siły słońca. Światło otoczenia jest granatowe, ale dość jasne. Odbicie nieba w wodzie jest nocą ciemniejsze.
- **Słońce, które gracz widzi [decyzja gracza z 2026-12-10]:** na niebie jest wyraźna tarcza słońca z poświatą, przesuwająca się z godziną. Żeby ją zobaczyć, kamerę można odchylić w górę, ponad horyzont.
  - **[propozycja Claude]** Tarcza ma ok. 2,5°, kilka razy więcej niż prawdziwa, żeby była czytelna. Odchylanie kamery (środkowy przycisk myszy): poniżej kąta 12° kamera nie schodzi niżej, tylko podnosi wzrok, najwyżej ok. 35° nad horyzont. Księżyc nocą też jest większy.
- **Chmury 3D w świecie [decyzje gracza z 2026-12-10]:** kłębiaste chmury to realistyczne bryły nad mapą, a nie obraz na niebie. Mają jasny, kłębiasty wierzch od strony słońca, szary, nierówny spód (decyzja gracza: od dołu chmury nie mogą być płaskie; spód faluje o ok. ±70 m i rozpada się na kłęby), cieniowane boki, które chmura sama sobie zacienia, i prześwitujące brzegi pod słońce. Przy oddalaniu kamera zbliża się do chmur, a po pełnym oddaleniu jest nad nimi i widzi je z góry. Chmury płyną z wiatrem wyraźnie, a nie stoją w miejscu. Wiszą na różnych wysokościach: każda ma własną wysokość podstawy i grubość.
  - **[propozycja Claude]** Podstawa chmur na wysokości ok. 330–630 m, wierzchołki do ok. 1050 m; kamera w pełnym oddaleniu jest wyżej (ok. 1150–1500 m). Chmury mają ok. 200–700 m średnicy, od strzępów grubych na ok. 60 m do kłębów na ok. 420 m, i zakrywają ok. 30–40% nieba. Wiatr wieje z zachodu, ok. 15 m/s, a kształt chmur powoli się zmienia. Gdy kamera przechodzi przez chmurę, ta zanika tuż przy kamerze, więc nie zasłania całego widoku.
  - **[propozycja Claude]** Bryły 3D są liczone do ok. 5 km od kamery (promieniem przez warstwę chmur, ze światłem słońca przechodzącym przez chmurę); dalej chmury są płaskim obrazem na wysokości chmur, bo z daleka i tak nie widać bryły.
  - **[decyzja gracza z 2026-12-10]** Chmury nie zależą od wysokości terenu: wiszą w stałym przedziale wysokości (ok. 250–1050 m nad poziomem morza) i nie są ucinane po linii wzgórz; dalekie chmury widać także na tle dalekiego terenu.
  - **[decyzja gracza z 2026-12-10]** Chmury płyną w czasie gry: przy prędkości x2 i x4 odpowiednio szybciej, a przy pauzie stoją.
  - Pierzaste smugi zostają wysoko na niebie i płyną powoli.
  - Chmury barwią się z porą dnia: przy zachodzie są różowo-pomarańczowe, a nocą ciemne.
- **Cienie chmur na ziemi:** każdy cień leży dokładnie pod swoją chmurą, przy obecnym kierunku słońca; rano i wieczorem jest daleko przesunięty. Cienie przesuwają się razem z chmurami po łąkach, lasach, górach i wodzie.
  - **[decyzja gracza z 2026-12-10]** Cienie mają być wyraźnie widać na mapie.
  - **[decyzja gracza z 2026-12-11: najpierw trochę słabszy, potem znów trochę mocniejszy, bo był mało widoczny]** W cieniu chmury słońce słabnie o ok. 70%, a światło nieba o ok. 35% (na terenie, trawie, kwiatach i wodzie; drzewom tylko słońce). Cienie są liczone co klatkę na obszarze 12 km wokół kamery.
- Tylko wygląd: nic nie zmienia w symulacji poza godziną startu.

#### Wiatr i ptaki [decyzja gracza z 2026-12-11]
- **Kołysanie roślin.** Korony drzew, trzcina, pałka, turzyce, paprocie i krzaki lekko kołyszą się na wietrze; liście i źdźbła drżą. Każda roślina ma trochę inny rytm. Na halach (od wysokości najniższej hali na mapie, przez ok. 25 m) wieje mocniej, do ok. 2,2 raza. Leżące drzewa, kłody i kamienie się nie ruszają.
  - **[propozycja Claude]** Siła: drzewa przechylają się o ok. 0,6% wysokości w lekkim wietrze i do ok. 3% w powiewie, krzaki ok. 2,5 razy mocniej, trzcina ok. 5 razy mocniej.
- **Powiew przez łąkę.** Od czasu do czasu przez łąkę przechodzi silniejszy powiew: pas szerokości kilkudziesięciu metrów idzie z wiatrem, trawa i kwiaty się w nim kładą, a łąka jaśnieje (srebrzysty spód źdźbeł). Widać go też z daleka, na kolorze terenu. Drzewa i krzaki w powiewie mocniej się przechylają.
  - **[propozycja Claude]** Powiew idzie z prędkością ok. 8 m/s, kolejne co ok. 600 m (przez jedno miejsce mniej więcej co 75 s). Każdy powiew jest silny tylko w części łąki (plamy po ok. 150–300 m) i ma inną siłę.
- **Ptaki.** Tylko wygląd, nie ma ich w symulacji.
  - Nad całą mapą: klucze gęsi albo żurawi w kształcie litery V (7–19 ptaków), wysoko (ok. 90–170 m nad najwyższym szczytem), raz na kilka minut, za dnia, z jednej krawędzi mapy na drugą.
  - Góry: orzeł i kruk powoli krążą nad szczytami i urwiskami (2–3 miejsca na mapie), od ok. 8 do 19.
  - Łąki: skowronki siedzą w trawie, zrywają się i latają nisko zygzakiem, potem siadają gdzie indziej; jaskółki latają nisko, szybko i zygzakiem nad łąką i wodą.
  - Las: od czasu do czasu z koron zrywa się stadko drobnych ptaków (5–11) i przelatuje falistym lotem do drzew 60–160 m dalej; dzięcioł przelatuje falistym lotem między drzewami.
  - Woda: kaczki (po 1–4) pływają powoli po spokojnej wodzie i zawracają przy brzegu; łabędzie (para) na większych stawach i jeziorach; zimorodek przemyka nisko nad rzeką wzdłuż jej biegu.
  - Bagna: czaple i bocian stoją na płyciźnie, czasem obracają się albo robią parę kroków, czasem odlatują. Bocian chodzi też po łące.
  - **A. [zmienione decyzją gracza z 2026-12-11]** Ptaki nie reagują na kamerę: można podlecieć dowolnie blisko. Same od czasu do czasu zrywają się i odlatują (skowronek częściej).
  - **Ile ptaków [decyzja gracza z 2026-12-11: trochę więcej; liczby: propozycja Claude]:** w najlepszej porze wokół kamery do ok. 8 skowronków, 8 jaskółek, 9 kaczek, 2 łabędzi, 4 czapli i 2 bocianów; do 3 stadek w lesie naraz (nowe co ok. 4–8 s), dzięcioł co ok. 10–25 s, zimorodek co ok. 8–20 s, klucz co ok. 1,5–3,5 min.
  - **B.** Ptaki widać tylko z bliska: pojawiają się wokół kamery (drobne do ok. 130–170 m, wodne i brodzące do ok. 220–260 m) i znikają, gdy kamera się oddali. Nie pojawiają się znikąd blisko na widoku. Wyjątek: klucze i ptaki drapieżne są zawsze, więc widać je z daleka.
  - **C.** Najwięcej ptaków rano (ok. 7) i wieczorem (ok. 19), w południe ok. 40% tego, w nocy nie latają. Kaczki, łabędzie i czaple są na wodzie też w nocy (śpią), w mniejszej liczbie.
  - **[propozycja Claude]** Ptaki to proste, kanciaste bryły jak drzewa, w kilku ułożeniach skrzydeł (machanie, szybowanie, spoczynek); drobne ptaki są ok. 1,3 raza większe niż w naturze, żeby były czymś więcej niż kropką. Ptaki i rośliny poruszają się w czasie rzeczywistym, a nie w czasie gry: przy x4 nie latają 4 razy szybciej, a przy pauzie dalej żyją (chmury stoją).

#### Dźwięki otoczenia [decyzja gracza z 2026-12-11; usunięte decyzją gracza z 2026-12-13]

- **[decyzja gracza z 2026-12-13]** Dźwięki zostały całkowicie usunięte z gry. Gra jest na razie cicha. Poniżej zostaje opis tego, jak działały, na wypadek gdyby wróciły (kod jest w historii gita, plik `AmbientSound.cs`).

- Szum rzeki, który rośnie, gdy kamera się zbliża, huk wodospadu, wiatr w górach, ptaki w lesie, żaby nad bagnem, a nocą świerszcze i sowa.
- **[propozycja Claude]** W projekcie nie ma nagrań, więc wszystkie dźwięki są składane w kodzie przy starcie gry (szumy filtrowane, ćwierknięcia, rechot, cykanie, pohukiwanie puszczyka). Można je później zamienić na nagrania.
- **[propozycja Claude]** Rzeka: źródło dźwięku stoi w najbliższym kamerze punkcie rzeki; pełna głośność do ok. 15 m, cichnie do ok. 400 m; szersza rzeka szumi głośniej. Wodospad: źródło przy każdym wodospadzie, słychać do ok. 700 m, wyższy próg głośniej. Wiatr: cichy w dolinach, głośny na halach, skałach i szczytach oraz gdy kamera jest wysoko. **[decyzja gracza z 2026-12-11]** Wiatr jest cichy i naturalny: miękki, niski szum z nieregularnymi podmuchami (co ok. 1,5–6 s, raz słabsze, raz mocniejsze, powoli gasną), w podmuchu trochę jaśniejszy, z cichym szelestem; w najsilniejszych podmuchach ledwie słyszalne zawodzenie.
- **[propozycja Claude]** Ptaki w lesie: od świtu do zmierzchu, najgłośniej rano i wieczorem. **[decyzja gracza z 2026-12-11]** Słychać je dopiero, gdy kamera jest blisko lasu: śpiewają z najbliższego kamerze miejsca lasu, na wysokości koron; **[propozycja Claude]** pełna głośność do ok. 15 m od koron, cisza dalej niż ok. 110 m. **[decyzje gracza z 2026-12-11]** Ptaki, rzeka i wiatr grają ciszej niż w pierwszej wersji. Rzeka brzmi spokojnie (cichy szmer i delikatne pluski), nie jak rwąca woda, bo większość rzek płynie spokojnie. Ptaków nie słychać bez przerwy: śpiewają pojedynczo, z losowymi przerwami, i jest ich więcej rodzajów. **[propozycja Claude]** 9 gatunków (zięba, kos, bogatka, kukułka, rudzik, strzyżyk, grzywacz, drozd śpiewak, bębnienie dzięcioła), po 2 odmiany; śpiew z losowego miejsca w koronach blisko kamery, najwyżej 3 naraz; rano nowy śpiew co ok. 2–6 s, w południe co ok. 5–15 s, a co ok. czwarty raz cisza na 12–30 s. Żaby: nad mokradłami i stawami, cicho za dnia, najgłośniej wieczorem i nocą. Nocą świerszcze na łąkach i co ok. 20–60 s sowa w lesie, za każdym razem z innej strony. Dźwięki okolicy cichną, gdy kamera wzniesie się wyżej niż ok. 40–300 m nad ziemię. Głośności zmieniają się płynnie; dźwięki grają też przy pauzie.

### 5.5 Osadnicy

- Każdy osadnik to jednostka symulacji. Ma pozycję, dom, miejsce pracy, potrzeby i to, co aktualnie niesie.
- **Potrzeby (start):** jedzenie i ciepło (opał w domu zimą). Niezaspokojone potrzeby prowadzą do choroby, a ostatecznie do śmierci albo odejścia z osady. **[propozycja Claude]**
- **Praca:** gracz przydziela liczbę pracowników do budynku. Wolni osadnicy są tragarzami i budowniczymi.
- **Kto co nosi [propozycja Claude]:** pracownik budynku sam przynosi potrzebne surowce z najbliższego magazynu i sam odnosi gotowe towary. Na przykład drwal niesie kłody do składu, a piekarz przynosi mąkę. Dzięki temu każdy łańcuch widać „na żywo”. Wolni osadnicy zajmują się budowami, rozwożeniem opału i jedzenia do domów zimą oraz przenoszeniem towarów między magazynami. Ogłoszenia pracy to jedna wspólna kolejka z priorytetami.
- **Wzrost populacji:** gdy są wolne domy i zapas jedzenia, przybywają nowi osadnicy. **[propozycja Claude]** Rodziny i dzieci będą później.
- **Zadania:** prosty system ogłoszeń pracy. Budynki zgłaszają potrzebę (np. „przynieś 5 kłód”), a wolni osadnicy biorą zadania. Wszystko w symulacji, nic w scenie.

### 5.6 Produkcja i magazyny (rdzeń 3)

- Towary są **fizyczne**: każda sztuka leży w konkretnym miejscu (magazyn, budynek, plecy osadnika).
- Budynki produkcyjne mają wejścia, wyjścia i czas pracy, opisane **w plikach danych** (ScriptableObject), a nie w kodzie. Dzięki temu nowy łańcuch dodaje się bez programowania. **[propozycja Claude]**
- Magazyny: **skład** (materiały) i **spichlerz** (jedzenie). **[propozycja Claude]**

**Pierwsze łańcuchy [propozycja Claude]:**

| Łańcuch | Kroki |
|---|---|
| Drewno | drwal (ścina drzewa) → kłody → skład |
| Opał | kłody → rąbalnia → opał → do domów zimą |
| Kamień | kamieniołom → kamień → skład |
| Jedzenie szybkie | zbieracz → jagody (wiosna–jesień); myśliwy → mięso |
| Zboże | pole (siew wiosną, żniwa jesienią) → zboże → młyn → mąka → piekarnia → chleb |
| Materiały | kłody → tartak → deski (do lepszych budynków) |

### 5.7 Interfejs i sterowanie

- **Kamera:** klasyczna kamera strategiczna. WASD lub krawędzie ekranu przesuwają widok, kółko przybliża, obrót trzymanym środkowym przyciskiem lub Q/E. **[propozycja Claude]**
- **Interfejs:** UI Toolkit (zalecany w Unity 6). Pasek zasobów, data i pora roku, przyciski prędkości, menu budowy, panel wybranego budynku z przydziałem pracowników. **[propozycja Claude]**
- **Sterowanie:** przez Input System z istniejącego pliku akcji.

### 5.8 Zapis i wczytanie

- Cały stan symulacji zapisywany do pliku JSON, z **numerem wersji formatu**, żeby stare zapisy dało się wczytać po aktualizacjach. **[propozycja Claude]**
- Autozapis na początku każdej pory roku.

### 5.9 Wygrana i przegrana

- Gra jest **otwarta (sandbox)**. Przegrana następuje, gdy osada wymrze lub opustoszeje. **[propozycja Claude]**
- Postęp mierzą **kamienie milowe**, np. „przetrwaj pierwszą zimę”, „10 domów”, „50 mieszkańców”, „pierwszy chleb”. Mogą później stać się osiągnięciami Steam.

## 6. Plan etapów

Każdy etap kończy się wersją, którą autor uruchamia i sprawdza przed kolejnym. **[propozycja Claude]**

| Etap | Co powstaje | Co da się sprawdzić |
|---|---|---|
| **0. Fundament** | struktura folderów, dwa assembly (Symulacja / Widok), pętla czasu z prędkościami, kamera, dziennik projektu | latanie kamerą nad płaskim terenem, zegar i pora roku w rogu ekranu, pauza i przyspieszanie |
| **1. Mapa gry** **[decyzja gracza: mapa jako pierwszy duży element]** | generator losowej mapy-pogórza 2×2 km według sekcji 5.2, z okolicą za brzegiem: wzgórza, góry (pasma i masywy w środku mapy), starorzecza, olsy, jeziora, stawy i wodospady, lasy z pojedynczych drzew, rzeki z głęboką wodą i brodami, łąki (potoki i bagna na razie usunięte); zasady grywalności; drzewa zapisane w symulacji; niewidoczna siatka kosztów ruchu z widokiem podglądu pod klawiszem | nowa mapa przy każdym starcie, ta sama mapa po podaniu tego samego ziarna, przelot kamerą nad terenem 3D, podgląd, gdzie da się przejść, a gdzie nie |
| **2. Budowanie bez siatki** | rysowanie dróg krzywymi, stawianie i obracanie budynków (szare bryły), sprawdzanie kolizji, wyrównywanie terenu, przyciąganie do dróg, rysowanie pól | narysowanie krętej wioski z kilkoma budynkami i polem |
| **3. Osadnicy i pierwszy łańcuch** | osadnicy, szukanie ścieżek, zadania, drwal → skład, budowa z materiałów | osadnicy ścinają drzewa, noszą kłody i stawiają budynki |
| **4. Jedzenie i zima** | potrzeby, jagody i myśliwy, opał, zima ze śniegiem, głód i zimno, przybywanie osadników | czy osada przetrwa pierwszą zimę |
| **5. Dłuższe łańcuchy** | zboże z pól, młyn, piekarnia, tartak, kamieniołom, spichlerz | pełny cykl roku z chlebem |
| **6. Gra jako produkt** | menu główne, zapis i wczytanie, ustawienia, kamienie milowe, przegrana | zapis w środku zimy i wczytanie |
| **7. Balans i testy** | strojenie liczb, wydajność przy 300 osadnikach | długa sesja bez spadków płynności |
| **Później** | zwierzyna, żyzność gleby i złoża surowców na mapie (przed etapami, które ich potrzebują), działki mieszkalne, choroby, handel, napady, inne charaktery map niż pogórze, **grafika**, dźwięk, integracja ze Steam (osiągnięcia, strona sklepu) | według decyzji autora |

## 7. Jak autor śledzi pracę [decyzja gracza + propozycja Claude]

- **Język kodu [propozycja Claude]:** nazwy klas i zmiennych są po angielsku, zgodnie ze zwyczajem Unity i C#, bo tak wyglądają wszystkie poradniki i dokumentacja. **Komentarze w kodzie i dziennik są po polsku.** Kod ma być prosty i bez zbędnych warstw. Każdy ważny plik zaczyna się komentarzem, który mówi, za co odpowiada.

- **`docs/DZIENNIK.md`**: po każdym etapie wpis po polsku. Co dodano, jak to działa prostymi słowami, gdzie to jest w projekcie i co można zmienić.
- **Git**: każdy krok to osobny zapis w historii z opisem po polsku. Wysyłany na GitHub, gdy autor się zgodzi.
- Po każdym etapie Claude mówi, jak to sprawdzić w Unity, i pyta o kierunek dalej.

## 8. Zostawione wykonawcy

- Dokładne nazwy klas i plików, podział kodu na pliki.
- Konkretne liczby balansu (czasy produkcji, zużycie jedzenia i opału). Ustawiane w danych, strojone w etapie 7.
- Wybór algorytmu szukania ścieżek (A* na siatce kosztów, ewentualnie z grafem dróg) i sposób jego przyspieszenia.
- Sposób rysowania wielu osadników naraz (np. GPU instancing), gdy będzie potrzebny.
- Pakiety Unity do dodania (np. Splines, Cinemachine), instalowane przez menedżer pakietów, a nie ręczną edycję `manifest.json`.
