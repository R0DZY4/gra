# Wygląd rzeki: plan

**Cel:** spokojne błyski, widoczny nurt, poszarpana piana i wyraźniejsze odbicia, bez zmiany barw i koryta.

**Spec:** `docs/superpowers/specs/2026-12-28-wyglad-rzeki-design.md`

**Pliki:** `Assets/Shaders/Water.shader`, `Assets/Materials/Water.mat`. Kod C# bez zmian.

**Ograniczenia:** `_ShallowColor`, `_DeepColor`, `_FoamColor`, `_Absorption`, `_ShallowAlpha` bez zmian. Woda stojąca (`still` = 1) zachowuje odbicie i brak nurtu, biała woda wodospadu zostaje.

- [x] **1. Błyski:** iskry z drobnej fali tylko w pasie odbicia słońca, zanikają z odległością (wielkość piksela w metrach), a zostaje miękki połysk.
- [x] **2. Nurt:** smugi to szum uśredniony wzdłuż kierunku nurtu (bez obracania UV, które na zakolach rozrywałoby wzór). Zmieniają jasność i siłę zmarszczek.
- [x] **3. Piana:** zasięg i gęstość przy brzegu zależą od prędkości nurtu, wolny szum przerywa krawędź. Pasma piany na bystrzach.
- [x] **4. Odbicia:** większa stała część odbicia i gładsza fala odbicia na rzece, bagno jak było.
- [x] **5. Sprawdzenie:** zrzuty z tych samych ujęć, bród, woda stojąca, konsola.

**Na co uważać:** migotanie z wysoka, pulsowanie smug przy zmianie fazy, szwy na zakolach, piana na jeziorze przy ujściu.
