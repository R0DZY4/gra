# Prędkość rzeki

*2026-12-29. Uzupełnia `2026-12-06-osada-design.md` (woda) i `2026-12-28-wyglad-rzeki-design.md`.*

## Po co

[decyzja gracza] Rzeka ma płynąć 1,75 raza szybciej, a jej prędkość ma też zależeć od spadku. Piana zostaje taka, jaką gracz zatwierdził 28 grudnia.

## Co się zmienia

- **Nurt:** `RiverSpeed` z 0,9 na 1,575 m/s (średnia szerokość, środek koryta, typowy spadek).
- **Spadek [liczby: propozycja Claude]:** prędkość rośnie z pierwiastkiem spadku, jak w prawdziwej rzece. Typowy spadek (3,3 m na km) to mnożnik 1, granice to 0,7 i 1,6. Spadek jest uśredniony na 40 m w górę i 40 m w dół rzeki, więc nie ma skoków.
- **Skąd liczby:** na 40 mapach typowy spadek to 3,3 m na km, a 98% punktów mieści się poniżej 7 m na km. Lustro rzeki opada równo, więc **w obrębie jednej rzeki spadek prawie się nie zmienia**. Różnicę widać między rzekami i tuż przy wodospadzie.

## Co zostaje

- Piana, smugi i zmarszczki mają siłę liczoną z dawnej prędkości (osobna liczba w siatce wody). Nowa prędkość zmienia tylko ruch. Cykl smug jest krótszy (1,7 zamiast 3 cykli fal), bo przy szybszym nurcie pasma robiły się skośne.
- Kształt koryta, barwy, jeziora i bagna. Wodospad wygląda tak samo, ale woda na progu płynie ok. 2 razy szybciej, bo rzeka przyspiesza przed spadkiem.
- Woda płynie tak samo na pauzie i przy ×2/×4.
- Rozgrywka: prędkość nurtu to tylko obraz.

## Sposoby

- **A. Szybciej i zależnie od spadku** (wybrany przez gracza, z mnożnikiem 1,75).
- B. Tylko szybciej: prościej, ale każda rzeka taka sama.
- C. Tylko różnice, średnia bez zmian: rzeka dalej płynęłaby ospale.

Piana: zamiast przesuwać progi w shaderze, siatka niesie dawną prędkość w wolnym miejscu `UV1.y`. Progi trafiałyby tylko w przybliżeniu, bo spadek i wodospad zmieniają prędkość inaczej niż zwykły mnożnik.

## Jak sprawdzamy

Test spadku w EditMode, prędkości z siatki przed i po na tej samej mapie, zrzuty z tych samych ujęć, konsola bez błędów.
