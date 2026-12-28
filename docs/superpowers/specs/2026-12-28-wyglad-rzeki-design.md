# Wygląd rzeki: błyski, nurt, piana, odbicia

*2026-12-28. Uzupełnia `2026-12-06-osada-design.md` (woda) i `2026-12-13-styl-grafiki-design.md`.*

## Po co

[decyzja gracza] Poprawiamy wygląd wody: fale, pianę i odbicia, bez ruszania kształtu koryta. **Kolorów na razie nie zmieniamy.**

Co było nie tak (zrzuty z gry): błyski słońca zasypywały rzekę białymi plamkami, bez nich nurtu nie było widać, wzdłuż brzegów biegła równa biała obwódka, a odbić z wysoka prawie nie było widać.

## Co się zmienia [propozycja Claude, przyjęta przez gracza]

- **Błyski:** drobne iskry w pasie pod słońce, a z daleka miękki połysk zamiast plamek.
- **Nurt:** podłużne smugi i zmarszczki płynące z prądem, widoczne też z wysoka. Im szybszy nurt, tym wyraźniejsze. Przy brzegu i na stojącej wodzie ich nie ma.
- **Piana:** poszarpane strzępy tam, gdzie nurt jest szybki, na brodach i w przełomach. Przy spokojnym brzegu tylko cienka, przerywana krawędź.
- **Odbicia:** trochę mocniejsze i spokojniejsze, widoczne ze zwykłej wysokości kamery.

## Co zostaje

- Barwy wody (`_ShallowColor`, `_DeepColor`, `_FoamColor`, pochłanianie i krycie).
- Ciemna woda bagien, wodospady, kształt koryta i symulacja.

## Sposoby

- **A. Zmiana w istniejącym shaderze `Water.shader`** (wybrany): siatka wody ma już kierunek i prędkość nurtu, więc nie trzeba nowych danych.
- B. Osobne siatki albo cząsteczki piany: więcej szczegółu, ale nowe obiekty na całej mapie i koszt rysowania.
- C. Nowa woda od zera albo gotowy pakiet: trzeba by odtworzyć mieszanie z jeziorem, bagnem i brodami.

## Jak sprawdzamy

Zrzuty z tych samych ujęć przed i po (nisko, średnio, wysoko, pod słońce i ze słońcem), do tego bród, stojąca woda i konsola bez błędów.
