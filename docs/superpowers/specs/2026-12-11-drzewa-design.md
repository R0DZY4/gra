# Drzewa: dokładniejsze, różnorodne, w niejednolitych kolorach

*2026-12-11. Krótki projekt zmiany. Ustalenia ogólne gry: `2026-12-06-osada-design.md`.*

## Po co

[decyzja gracza] Styl drzew (kanciaste bryły, low-poly) się podoba i zostaje. Drzewa mają jednak być:
1. dokładniejsze z bliska,
2. bardziej różnorodne, bo dziś każdy gatunek to jedna bryła, tylko obrócona i przeskalowana,
3. w niejednolitych kolorach, bo dziś cała korona gatunku ma jeden kolor na całej mapie.

Przy tysiącach drzew właśnie te dwie rzeczy, czyli jeden kształt i jeden kolor, zdradzają, że to kopie.

## Cele i granice

- Cel: z bliska drzewo ma szczegół i cieniowaną koronę, a z daleka las jest cętkowany i nie wygląda jak równa zielona masa.
- Nie robimy: tekstur liści, zmiany stylu, kolorów zależnych od pory roku, zmian w krzakach, kamieniach i uschniętych drzewach. Powalone drzewa używają tych samych brył, więc zmienią się przy okazji.
- Porażka, nawet gdyby technicznie działało: drzewa wyglądają pstrokato albo jaskrawo (różnice mają być delikatne, jak przy kolorach ziemi), styl przestaje być spójny albo gra wyraźnie zwalnia.

## Sposoby (rozważone)

- **A. Kolor zapisany w bryle, kilka wersji kształtu i odcień dla każdego drzewa.** [decyzja gracza: wybrany] Załatwia wszystkie trzy punkty i zostaje w stylu.
- B. Tylko odcień dla każdego drzewa (zmiana w shaderze). Tanie, ale z bliska korona dalej jest jednolita, a kształt ten sam.
- C. Tekstury liści na koronach. Bliżej natury, ale zmienia styl. Odrzucone.

## Projekt [propozycja Claude]

1. **Kolor w wierzchołkach bryły.** `MeshBuilder` zapisuje kolor każdego wierzchołka, a shader `Osada/Vegetation` mnoży przez niego kolor materiału. Bryły bez własnego koloru dostają biały, więc krzaki, kamienie i rośliny mokradeł wyglądają jak dotąd.
   - Każda bryła korony dostaje trochę inny odcień: jaśniejszy albo ciemniejszy o kilka procent, czasem lekko żółtawy albo sinawy.
   - Góra korony jest jaśniejsza, a dół i środek ciemniejsze, jak w cieniu własnych liści.
   - Pień jest ciemniejszy u dołu.
2. **Odcień każdego drzewa** liczony w shaderze z położenia drzewa, więc nie potrzeba dodatkowych danych:
   - mały losowy rozrzut jasności i odcienia na każde drzewo,
   - do tego łagodne płaty o średnicy kilkudziesięciu metrów: kępy trochę żółtsze, trochę ciemniejsze albo bardziej sine. Las z góry wygląda na cętkowany.
   - Działa tylko na koronach (parametr materiału), a nie na pniach ani plamach brzozy.
3. **Kilka wersji kształtu:** 3 wersje na gatunek (świerk, drzewo liściaste, wierzba, olcha, samotne drzewo, brzoza), losowane dla każdego drzewa. Wersje różnią się układem brył, wysokością korony i asymetrią.
4. **Więcej szczegółu z bliska** (pierwszy poziom, do 160 m):
   - drzewa liściaste: więcej mniejszych brył w koronie i 2–4 konary wychodzące z pnia w koronę,
   - świerk: więcej pięter igliwia, nierówno obróconych i lekko przesuniętych, z poszarpanym obrysem.
   - Dalsze poziomy zostają proste, ale też mają kolory w wierzchołkach, więc różnorodność widać i z daleka.
5. Drzewa na śniegu działają jak dotąd: przyprószona korona, a cieniowanie z punktów 1 i 2 zostaje.

## Dla wykonawcy

- Siła rozrzutu kolorów: stałe w `VegetationView.cs` i parametr shadera, ustawione na oko po obejrzeniu zrzutów.
- Liczba brył: tyle, żeby liczba trójkątów w lesie wzrosła najwyżej ok. 2 razy na pierwszym poziomie, a na dalszych prawie wcale.
- Sprawdzenie: kompilacja shaderów, testy dotnet oraz zrzuty z gry przed i po (las z bliska, z średniej wysokości i z góry), na mapie 475646.
