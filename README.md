# OKŁADZINA 3.0.0

![Windows 11](https://img.shields.io/badge/Windows%2011-win--x64-0078D6?logo=windows)
![.NET 8](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?logo=dotnet)
![Version](https://img.shields.io/badge/version-3.0.0-4F8CFF)
![License](https://img.shields.io/badge/license-MIT-green)

**OKŁADZINA 3.0.0** to natywna aplikacja desktopowa na **Windows 11** (.NET 8 + WPF) do tworzenia plansz, kolaży, podsumowań roku i rankingów okładek płyt, gier, filmów oraz książek — z pełną obsługą plików lokalnych (dysk/pendrive, tagi MP3/FLAC), wieloźródłową wyszukiwarką online oraz wbudowaną **Tarczą Bezpieczeństwa OGŚ**.

---

## Najważniejsze funkcje

### Układy i tryby plansz
- **Klasyczne siatki**: `3×3`, `4×4`, `5×5`, piętrowy **Top 42** oraz dowolna siatka do `12×12`.
- **Podium TOP 3 + reszta**: 3 duże wyróżnione okładki ze złotą/srebrną/brązową odznaką + 10 mniejszych poniżej.
- **Podsumowanie Roku (12 miesięcy)**: siatka 4×3 z automatycznymi etykietami *Styczeń–Grudzień* (dopasowane do wybranego języka).
- **Tier List (S / A / B / C / D)**: kolorowe rzędy rang z możliwością edycji nazw.
- **Efekt półki na płyty**: realistyczna półka z cieniem pod każdym rzędem okładek.

### Źródła okładek (lokalne i online)
- **Dysk i pendrive**: pojedyncze pliki, foldery, Drag & Drop oraz **Skaner albumów** (szuka `cover.jpg`/`folder.jpg` i wyciąga okładki zaszyte w tagach **MP3 / FLAC / M4A / OGG**).
- **Muzyka online**: **Multi**, **Deezer HD**, **iTunes**, **MusicBrainz / CoverArt**, **TheAudioDB**, **Discogs** (z tokenem) oraz **Import z Last.fm**.
- **Gry, Filmy, Książki**: **Steam HD**, **Filmy i Seriale (iTunes)** oraz **OpenLibrary**.
- **Półka Ulubionych** i **Schowek (`Ctrl+V`)**: zapisywanie ulubionych okładek w lokalnej bibliotece oraz szybkie wklejanie obrazów z przeglądarki.

### Eksport i bezpieczeństwo
- **Social Pack (1-klik)**: zapisuje jednocześnie 3 gotowe formaty (**Kwadrat 1080×1080**, **Story 1080×1920**, **Full HD 1920×1080**) oraz plik tekstowy z listą tytułów.
- **Formaty**: **PNG**, **JPG**, **WebP**, **PDF (300 DPI)** oraz kopiowanie obrazu (`Ctrl+C`) i listy tekstowej.
- **Tarcza Bezpieczeństwa OGŚ**: weryfikacja nagłówków binarnych (*magic bytes*) obrazów, audio i projektów `.okladzina` przed wczytaniem.
- **Pamięć ustawień i 4 języki**: automatyczny zapis preferencji oraz pełne tłumaczenie **PL / EN / DE / LT**.

---

## Budowanie i instalacja (Windows 11)

```powershell
powershell -ExecutionPolicy Bypass -File .\buduj_okladzina.ps1
```

Gotowy instalator zostanie utworzony w `Installer\OKLADZINA_3.0.0_Setup.exe`.

---

## Autor i licencja

Stworzone przez **OGŚ** ([@mcogs-prog](https://github.com/mcogs-prog)). Licencja **MIT**.
