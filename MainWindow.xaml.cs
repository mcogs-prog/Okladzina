using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace Okladzina
{
    public class TileItem
    {
        public string Title { get; set; } = "";
        public string? LocalPath { get; set; }
        public string? ImageBase64 { get; set; }
        public int Rating { get; set; } = 0;
        public int CropAlignY { get; set; } = 1;
        public double CropZoom { get; set; } = 1.0;
        public BitmapImage? Image { get; set; }

        public TileItem Clone() => new()
        {
            Title = Title, LocalPath = LocalPath, ImageBase64 = ImageBase64,
            Rating = Rating, CropAlignY = CropAlignY, CropZoom = CropZoom, Image = Image
        };
    }

    public class SearchResultItem
    {
        public string DisplayTitle { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public BitmapImage? Thumbnail { get; set; }
    }

    public class FavoriteItem
    {
        public string Title { get; set; } = "";
        public string ImageBase64 { get; set; } = "";
        [System.Text.Json.Serialization.JsonIgnore]
        public BitmapImage? Thumbnail { get; set; }
    }

    public class AppSettings
    {
        public string Lang { get; set; } = "PL";
        public bool IsDarkTheme { get; set; } = true;
        public int StylePresetIndex { get; set; } = 0;
        public string FooterText { get; set; } = "OKŁADZINA 3.0 • OGŚ";
        public string LastFmUser { get; set; } = "";
        public bool ShowNumbers { get; set; } = false;
        public bool ShowShelf { get; set; } = false;
    }

    public class ProjectData
    {
        public bool IsTop42 { get; set; }
        public bool IsTierList { get; set; }
        public bool IsPodium { get; set; }
        public bool IsYear12 { get; set; }
        public string[] TierNames { get; set; } = { "S", "A", "B", "C", "D" };
        public int Cols { get; set; } = 5;
        public int Rows { get; set; } = 5;
        public string ChartTitle { get; set; } = "";
        public string FooterText { get; set; } = "";
        public string? FooterLogoPath { get; set; }
        public bool ShowNumbers { get; set; }
        public bool ShowShelf { get; set; }
        public bool UseGradient { get; set; }
        public string BgHex { get; set; } = "#0E0E12";
        public string BgHex2 { get; set; } = "#1E1B2E";
        public double GradAngle { get; set; } = 135;
        public string FgHex { get; set; } = "#F2F2F7";
        public int AspectIndex { get; set; }
        public int FontIndex { get; set; }
        public int LabelsIndex { get; set; }
        public int OverlayIndex { get; set; }
        public double Gap { get; set; } = 8;
        public double Radius { get; set; } = 4;
        public double Shadow { get; set; } = 35;
        public string? BgImagePath { get; set; }
        public List<TileSaveData> Tiles { get; set; } = new();
    }

    public class TileSaveData
    {
        public string Title { get; set; } = "";
        public string? LocalPath { get; set; }
        public string? ImageBase64 { get; set; }
        public int Rating { get; set; }
        public int CropAlignY { get; set; } = 1;
        public double CropZoom { get; set; } = 1.0;
    }

    public partial class MainWindow : Window
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif" };
        private static readonly string[] AudioExts = { ".mp3", ".flac", ".wav", ".m4a", ".ogg", ".wma", ".aac" };
        private static readonly string[] CoverNames = { "cover", "folder", "front", "album", "artwork", "albumart", "okladka", "okładka" };
        private static readonly string[] TierColors = { "#FF595E", "#FF924C", "#FFCA3A", "#8AC926", "#1982C4" };
        private static readonly string[] PodiumColors = { "#FFD700", "#D0D7DE", "#CD7F32" };

        private static readonly Dictionary<string, string[]> MonthNames = new()
        {
            ["PL"] = new[] { "Styczeń", "Luty", "Marzec", "Kwiecień", "Maj", "Czerwiec", "Lipiec", "Sierpień", "Wrzesień", "Październik", "Listopad", "Grudzień" },
            ["EN"] = new[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" },
            ["DE"] = new[] { "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember" },
            ["LT"] = new[] { "Sausis", "Vasaris", "Kovas", "Balandis", "Gegužė", "Birželis", "Liepa", "Rugpjūtis", "Rugsėjis", "Spalis", "Lapkritis", "Gruodis" }
        };

        private List<TileItem> _tiles = new();
        private List<FavoriteItem> _favorites = new();
        private readonly Stack<List<TileItem>> _undoStack = new();
        private readonly Stack<List<TileItem>> _redoStack = new();

        private bool _isTop42 = false;
        private bool _isTierList = false;
        private bool _isPodium = false;
        private bool _isYear12 = false;
        private string[] _tierNames = { "S", "A", "B", "C", "D" };
        private int _cols = 5;
        private int _rows = 5;
        private int _selectedIndex = 0;
        private bool _isDarkTheme = true;
        private bool _suppressSelectionVisual = false;
        private bool _uiReady = false;
        private string _lang = "PL";
        private string? _bgImagePath;
        private string? _footerLogoPath;
        private Point _dragStartPoint;

        private static readonly Dictionary<string, Dictionary<string, string>> Loc = new()
        {
            ["PL"] = new()
            {
                ["ctx_pick"] = "Wybierz okładkę / MP3 / FLAC...", ["ctx_paste"] = "Wklej obraz ze schowka (Ctrl+V)",
                ["ctx_edit"] = "Edytuj podpis...", ["ctx_fav"] = "Dodaj do półki ulubionych",
                ["ctx_rate"] = "Ocena (gwiazdki)", ["ctx_rate_none"] = "Brak oceny",
                ["ctx_crop"] = "Kadrowanie / Zbliżenie", ["ctx_top"] = "Kadr: Góra", ["ctx_mid"] = "Kadr: Środek", ["ctx_bot"] = "Kadr: Dół",
                ["ctx_clear"] = "Usuń okładkę", ["st_ready"] = "OKŁADZINA 3.0.0 gotowa. Ctrl+Scroll przybliża podgląd.",
                ["st_copied_list"] = "Skopiowano listę tekstową do schowka.", ["st_copied_img"] = "Skopiowano obraz planszy do schowka",
                ["st_undo"] = "Cofnięto ostatnią zmianę.", ["st_redo"] = "Ponowiono zmianę.", ["st_shuffled"] = "Wymieszano okładki.",
                ["st_cleared"] = "Wyczyszczono planszę.", ["st_searching"] = "Szukam okładek online...", ["st_found"] = "Znaleziono okładek",
                ["st_saved"] = "Zapisano", ["st_social"] = "Zapisano Social Pack (Kwadrat + Story + Full HD + lista TXT).",
                ["st_fav_added"] = "Dodano okładkę do półki ulubionych.", ["lbl_cols"] = "Kolumny", ["lbl_rows"] = "Wiersze",
                ["lbl_gap"] = "Odstęp", ["lbl_rad"] = "Zaokrąglenie", ["lbl_shd"] = "Cień pod kafelkami", ["lbl_ang"] = "Kąt"
            },
            ["EN"] = new()
            {
                ["ctx_pick"] = "Choose cover / MP3 / FLAC...", ["ctx_paste"] = "Paste image from clipboard (Ctrl+V)",
                ["ctx_edit"] = "Edit title...", ["ctx_fav"] = "Add to favorites shelf",
                ["ctx_rate"] = "Rating (stars)", ["ctx_rate_none"] = "No rating",
                ["ctx_crop"] = "Crop / Zoom", ["ctx_top"] = "Align: Top", ["ctx_mid"] = "Align: Center", ["ctx_bot"] = "Align: Bottom",
                ["ctx_clear"] = "Remove cover", ["st_ready"] = "OKŁADZINA 3.0.0 ready. Use Ctrl+Scroll to zoom preview.",
                ["st_copied_list"] = "Text list copied to clipboard.", ["st_copied_img"] = "Board image copied to clipboard",
                ["st_undo"] = "Undid last change.", ["st_redo"] = "Redid change.", ["st_shuffled"] = "Shuffled covers.",
                ["st_cleared"] = "Board cleared.", ["st_searching"] = "Searching covers online...", ["st_found"] = "Covers found",
                ["st_saved"] = "Saved", ["st_social"] = "Social Pack saved (Square + Story + Full HD + TXT list).",
                ["st_fav_added"] = "Cover added to favorites.", ["lbl_cols"] = "Columns", ["lbl_rows"] = "Rows",
                ["lbl_gap"] = "Gap", ["lbl_rad"] = "Radius", ["lbl_shd"] = "Tile shadow", ["lbl_ang"] = "Angle"
            },
            ["DE"] = new()
            {
                ["ctx_pick"] = "Cover / MP3 / FLAC wählen...", ["ctx_paste"] = "Bild aus Zwischenablage (Strg+V)",
                ["ctx_edit"] = "Titel bearbeiten...", ["ctx_fav"] = "Zu Favoriten hinzufügen",
                ["ctx_rate"] = "Bewertung (Sterne)", ["ctx_rate_none"] = "Keine Bewertung",
                ["ctx_crop"] = "Zuschnitt / Zoom", ["ctx_top"] = "Ausrichtung: Oben", ["ctx_mid"] = "Ausrichtung: Mitte", ["ctx_bot"] = "Ausrichtung: Unten",
                ["ctx_clear"] = "Cover entfernen", ["st_ready"] = "OKŁADZINA 3.0.0 bereit. Strg+Mausrad zum Zoomen.",
                ["st_copied_list"] = "Textliste kopiert.", ["st_copied_img"] = "Bild in Zwischenablage kopiert",
                ["st_undo"] = "Rückgängig gemacht.", ["st_redo"] = "Wiederholt.", ["st_shuffled"] = "Cover gemischt.",
                ["st_cleared"] = "Board geleert.", ["st_searching"] = "Suche Cover online...", ["st_found"] = "Cover gefunden",
                ["st_saved"] = "Gespeichert", ["st_social"] = "Social Pack gespeichert (Quadrat + Story + Full HD + TXT).",
                ["st_fav_added"] = "Zu Favoriten hinzugefügt.", ["lbl_cols"] = "Spalten", ["lbl_rows"] = "Zeilen",
                ["lbl_gap"] = "Abstand", ["lbl_rad"] = "Rundung", ["lbl_shd"] = "Schatten", ["lbl_ang"] = "Winkel"
            },
            ["LT"] = new()
            {
                ["ctx_pick"] = "Pasirinkti viršelį / MP3 / FLAC...", ["ctx_paste"] = "Įklijuoti iš iškarpinės (Ctrl+V)",
                ["ctx_edit"] = "Redaguoti pavadinimą...", ["ctx_fav"] = "Pridėti prie mėgstamiausių",
                ["ctx_rate"] = "Įvertinimas (žvaigždutės)", ["ctx_rate_none"] = "Be įvertinimo",
                ["ctx_crop"] = "Apkirpimas / Priartinimas", ["ctx_top"] = "Lygiuotė: Viršus", ["ctx_mid"] = "Lygiuotė: Centras", ["ctx_bot"] = "Lygiuotė: Apačia",
                ["ctx_clear"] = "Pašalinti viršelį", ["st_ready"] = "OKŁADZINA 3.0.0 paruošta. Ctrl+Scroll priartina.",
                ["st_copied_list"] = "Sąrašas nukopijuotas.", ["st_copied_img"] = "Vaizdas nukopijuotas į iškarpinę",
                ["st_undo"] = "Atšaukta.", ["st_redo"] = "Pakartota.", ["st_shuffled"] = "Viršeliai sumaišyti.",
                ["st_cleared"] = "Lenta išvalyta.", ["st_searching"] = "Ieškoma viršelių...", ["st_found"] = "Rasta viršelių",
                ["st_saved"] = "Išsaugota", ["st_social"] = "Social Pack išsaugotas (Kvadratas + Story + Full HD + TXT).",
                ["st_fav_added"] = "Pridėta prie mėgstamiausių.", ["lbl_cols"] = "Stulpeliai", ["lbl_rows"] = "Eilutės",
                ["lbl_gap"] = "Tarpas", ["lbl_rad"] = "Kampai", ["lbl_shd"] = "Šešėlis", ["lbl_ang"] = "Kampas"
            }
        };

        private string T(string key) => Loc.TryGetValue(_lang, out var d) && d.TryGetValue(key, out var v) ? v : key;

        private static string AppDataDir => IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Okladzina");
        private static string DiscogsTokenFile => IOPath.Combine(AppDataDir, "discogs_token.txt");
        private static string LastFmKeyFile => IOPath.Combine(AppDataDir, "lastfm_key.txt");
        private static string SettingsFile => IOPath.Combine(AppDataDir, "settings.json");
        private static string FavoritesFile => IOPath.Combine(AppDataDir, "favorites.json");

        public MainWindow()
        {
            InitializeComponent();
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Okladzina/3.0.0 (https://github.com/mcogs-prog)");
            LoadSettingsAndFavorites();
            _uiReady = true;
            ApplyThemeResources();
            LangCombo_Changed(this, null!);
            EnsureTileCount(25);
            RenderBoard();
        }

        private void LoadSettingsAndFavorites()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile));
                    if (s != null)
                    {
                        _lang = s.Lang ?? "PL";
                        LangCombo.SelectedIndex = _lang switch { "EN" => 1, "DE" => 2, "LT" => 3, _ => 0 };
                        _isDarkTheme = s.IsDarkTheme;
                        if (s.StylePresetIndex >= 0 && s.StylePresetIndex < StylePresetCombo.Items.Count)
                            StylePresetCombo.SelectedIndex = s.StylePresetIndex;
                        FooterBox.Text = s.FooterText ?? "OKŁADZINA 3.0 • OGŚ";
                        LastFmUserBox.Text = s.LastFmUser ?? "";
                        ShowNumbersCheck.IsChecked = s.ShowNumbers;
                        ShowShelfCheck.IsChecked = s.ShowShelf;
                    }
                }
            }
            catch { }

            try
            {
                if (File.Exists(FavoritesFile))
                {
                    var favs = JsonSerializer.Deserialize<List<FavoriteItem>>(File.ReadAllText(FavoritesFile));
                    if (favs != null)
                    {
                        foreach (var f in favs)
                        {
                            if (!string.IsNullOrEmpty(f.ImageBase64))
                                f.Thumbnail = LoadBitmapFromBytes(Convert.FromBase64String(f.ImageBase64));
                        }
                        _favorites = favs.Where(f => f.Thumbnail != null).ToList();
                        RefreshFavoritesList();
                    }
                }
            }
            catch { }
        }

        private void SaveSettingsAndFavorites()
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                var s = new AppSettings
                {
                    Lang = _lang,
                    IsDarkTheme = _isDarkTheme,
                    StylePresetIndex = StylePresetCombo.SelectedIndex,
                    FooterText = FooterBox.Text,
                    LastFmUser = LastFmUserBox.Text,
                    ShowNumbers = ShowNumbersCheck.IsChecked == true,
                    ShowShelf = ShowShelfCheck.IsChecked == true
                };
                File.WriteAllText(SettingsFile, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
                File.WriteAllText(FavoritesFile, JsonSerializer.Serialize(_favorites, new JsonSerializerOptions { WriteIndented = false }));
            }
            catch { }
        }

        private void Window_Closing(object? sender, CancelEventArgs e) => SaveSettingsAndFavorites();

        private void RefreshFavoritesList()
        {
            FavoritesList.ItemsSource = null;
            FavoritesList.ItemsSource = _favorites;
        }

        private void AddTileToFavorites(int idx)
        {
            var item = _tiles[idx];
            if (item.Image == null) return;

            string? b64 = item.ImageBase64;
            if (string.IsNullOrEmpty(b64) && !string.IsNullOrEmpty(item.LocalPath) && File.Exists(item.LocalPath))
            {
                try { b64 = Convert.ToBase64String(File.ReadAllBytes(item.LocalPath)); }
                catch { }
            }
            if (string.IsNullOrEmpty(b64))
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(item.Image));
                using var ms = new MemoryStream();
                enc.Save(ms);
                b64 = Convert.ToBase64String(ms.ToArray());
            }

            _favorites.Insert(0, new FavoriteItem
            {
                Title = string.IsNullOrWhiteSpace(item.Title) ? $"Cover {_favorites.Count + 1}" : item.Title,
                ImageBase64 = b64,
                Thumbnail = item.Image
            });
            if (_favorites.Count > 60) _favorites.RemoveAt(_favorites.Count - 1);
            RefreshFavoritesList();
            SaveSettingsAndFavorites();
            StatusText.Text = T("st_fav_added");
        }

        private void FavoriteItem_Add(object sender, MouseButtonEventArgs e)
        {
            if (FavoritesList.SelectedItem is not FavoriteItem fav || fav.Thumbnail == null) return;
            PushUndo();
            int target = _tiles[_selectedIndex].Image == null ? _selectedIndex : FindFirstEmptyOrSelected();
            _tiles[target] = new TileItem { Title = fav.Title, ImageBase64 = fav.ImageBase64, Image = fav.Thumbnail };
            _selectedIndex = Math.Min(GetRowStructure().Sum() - 1, target + 1);
            RenderBoard();
        }

        private void RemoveFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (FavoritesList.SelectedItem is not FavoriteItem fav) return;
            _favorites.Remove(fav);
            RefreshFavoritesList();
            SaveSettingsAndFavorites();
        }

        private void UpdateShieldBadge()
        {
            if (SecurityShield.BlockedCount > 0)
            {
                BtnShieldStatus.Content = $"Tarcza OGŚ: {SecurityShield.BlockedCount} zablok.";
                BtnShieldStatus.Background = new SolidColorBrush(Color.FromRgb(120, 35, 35));
            }
            else
            {
                BtnShieldStatus.Content = $"Tarcza OGŚ: OK ({SecurityShield.VerifiedCount})";
            }
        }

        private void ShowShieldReport_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(SecurityShield.BuildReport(), "Tarcza Bezpieczeństwa OGŚ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BoardScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                double delta = e.Delta > 0 ? 10 : -10;
                ZoomSlider.Value = Math.Max(ZoomSlider.Minimum, Math.Min(ZoomSlider.Maximum, ZoomSlider.Value + delta));
                e.Handled = true;
            }
        }

        private void LangCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_uiReady) return;
            _lang = (LangCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PL";
            if (_lang == "EN")
            {
                Title = "OKŁADZINA 3.0.0 — Album Cover Chart Maker";
                TabLayout.Header = "Layout"; TabStyle.Header = "Look"; TabSearch.Header = "Search";
                BtnAddFiles.Content = "+ Files"; BtnAddFolder.Content = "+ Folder"; BtnScanAlbums.Content = "+ Scan Albums";
                BtnUndo.Content = "Undo"; BtnRedo.Content = "Redo"; BtnSave.Content = "Save"; BtnLoad.Content = "Load";
                BtnCopyText.Content = "List"; BtnCopyImg.Content = "Copy"; BtnExport.Content = "Export";
                ThemeBtn.Content = _isDarkTheme ? "Dark" : "Light";
                BtnPresetPodium.Content = "Podium TOP 3"; BtnPresetYear.Content = "Year (12m)";
                SecLayoutHdr.Text = "GRID & BOARD MODE"; SecTextsHdr.Text = "TITLE, LABELS & BADGES"; SecFooterHdr.Text = "EXPORT FOOTER & LOGO";
                SecStyleHdr.Text = "TILE STYLE & EFFECTS"; SecBgHdr.Text = "BACKGROUND & GRADIENT"; SecSearchHdr.Text = "ONLINE COVER SEARCH";
                SecLastFmHdr.Text = "LAST.FM IMPORT"; SecFavHdr.Text = "FAVORITES SHELF (RMB -> FAVORITE)"; BtnRemoveFav.Content = "Remove";
                LblStylePreset.Text = "Quick board style (1-click)"; LblChartTitle.Text = "Board title"; LblFooter.Text = "Footer text";
                LblAspect.Text = "Aspect"; LblFont.Text = "Font"; LblLabels.Text = "Labels"; LblOverlay.Text = "Overlay";
                OptAspectSquare.Content = "1:1 (Album)"; OptAspectPoster.Content = "2:3 (Poster / Game)";
                OptLabelSide.Content = "Side list"; OptLabelUnder.Content = "Under cover"; OptLabelNone.Content = "None";
                OptOvNone.Content = "None"; OptOvCd.Content = "CD Case"; OptOvVinyl.Content = "Vinyl";
                ShowNumbersCheck.Content = "Show numbers (#1, #2...) on covers";
                ShowShelfCheck.Content = "Vinyl / CD shelf effect under rows";
                UseGradientCheck.Content = "Enable gradient background";
                LblBgColor.Text = "BG color 1"; LblBgColor2.Text = "BG color 2"; LblFgColor.Text = "Text color";
                BtnAutoBg.Content = "Auto background from covers"; BtnBgImg.Content = "BG image..."; BtnClearBgImg.Content = "Clear BG";
                BtnPickLogo.Content = "Logo PNG..."; BtnClearLogo.Content = "Clear logo"; BtnSearch.Content = "Search";
                LblSearchHint.Text = "Double-click adds cover. Ctrl+V pastes from clipboard.";
                BtnShuffle.Content = "Shuffle"; BtnClearAll.Content = "Clear board"; BtnFitZoom.Content = "Fit";
            }
            else if (_lang == "DE")
            {
                Title = "OKŁADZINA 3.0.0 — Cover-Collagen-Ersteller";
                TabLayout.Header = "Layout"; TabStyle.Header = "Design"; TabSearch.Header = "Suche";
                BtnAddFiles.Content = "+ Dateien"; BtnAddFolder.Content = "+ Ordner"; BtnScanAlbums.Content = "+ Alben";
                BtnUndo.Content = "Zurück"; BtnRedo.Content = "Vor"; BtnSave.Content = "Speichern"; BtnLoad.Content = "Laden";
                BtnCopyText.Content = "Liste"; BtnCopyImg.Content = "Kopieren"; BtnExport.Content = "Export";
                ThemeBtn.Content = _isDarkTheme ? "Dunkel" : "Hell";
                BtnPresetPodium.Content = "Podium TOP 3"; BtnPresetYear.Content = "Jahr (12M)";
                SecLayoutHdr.Text = "RASTER & MODUS"; SecTextsHdr.Text = "TITEL & BESCHRIFTUNG"; SecFooterHdr.Text = "FUSSZEILE & LOGO";
                SecStyleHdr.Text = "KACHEL-STIL & EFFEKTE"; SecBgHdr.Text = "HINTERGRUND & VERLAUF"; SecSearchHdr.Text = "ONLINE-COVERSUCHE";
                SecLastFmHdr.Text = "LAST.FM IMPORT"; SecFavHdr.Text = "FAVORITEN-REGAL"; BtnRemoveFav.Content = "Löschen";
                LblStylePreset.Text = "Schnellstil (1-Klick)"; LblChartTitle.Text = "Titel"; LblFooter.Text = "Fußzeile";
                LblAspect.Text = "Format"; LblFont.Text = "Schriftart"; LblLabels.Text = "Titeltext"; LblOverlay.Text = "Effekt";
                OptAspectSquare.Content = "1:1 (Album)"; OptAspectPoster.Content = "2:3 (Poster / Spiel)";
                OptLabelSide.Content = "Seitenliste"; OptLabelUnder.Content = "Unter Cover"; OptLabelNone.Content = "Keine";
                OptOvNone.Content = "Keiner"; OptOvCd.Content = "CD-Hülle"; OptOvVinyl.Content = "Vinyl";
                ShowNumbersCheck.Content = "Nummern (#1, #2...) auf Covern zeigen";
                ShowShelfCheck.Content = "Regal-Effekt unter jeder Reihe";
                UseGradientCheck.Content = "Farbverlauf aktivieren";
                LblBgColor.Text = "HG-Farbe 1"; LblBgColor2.Text = "HG-Farbe 2"; LblFgColor.Text = "Textfarbe";
                BtnAutoBg.Content = "Hintergrund aus Covern"; BtnBgImg.Content = "HG-Bild..."; BtnClearBgImg.Content = "HG löschen";
                BtnPickLogo.Content = "Logo PNG..."; BtnClearLogo.Content = "Logo löschen"; BtnSearch.Content = "Suchen";
                LblSearchHint.Text = "Doppelklick fügt hinzu. Strg+V fügt Bild ein.";
                BtnShuffle.Content = "Mischen"; BtnClearAll.Content = "Leeren"; BtnFitZoom.Content = "Anpassen";
            }
            else if (_lang == "LT")
            {
                Title = "OKŁADZINA 3.0.0 — Viršelių lentų kūrėjas";
                TabLayout.Header = "Išdėstymas"; TabStyle.Header = "Išvaizda"; TabSearch.Header = "Paieška";
                BtnAddFiles.Content = "+ Failai"; BtnAddFolder.Content = "+ Aplankas"; BtnScanAlbums.Content = "+ Skenuoti";
                BtnUndo.Content = "Atšaukti"; BtnRedo.Content = "Pakartoti"; BtnSave.Content = "Išsaugoti"; BtnLoad.Content = "Įkelti";
                BtnCopyText.Content = "Sąrašas"; BtnCopyImg.Content = "Kopijuoti"; BtnExport.Content = "Eksportuoti";
                ThemeBtn.Content = _isDarkTheme ? "Tamsi" : "Šviesi";
                BtnPresetPodium.Content = "Podiumas 3"; BtnPresetYear.Content = "Metai (12)";
                SecLayoutHdr.Text = "TINKLELIS IR REŽIMAS"; SecTextsHdr.Text = "PAVADINIMAS IR ŽYMOS"; SecFooterHdr.Text = "PORAŠTĖ IR LOGOTIPAS";
                SecStyleHdr.Text = "STILIUS IR EFEKTAI"; SecBgHdr.Text = "FONAS IR GRADIENTAS"; SecSearchHdr.Text = "PAIEŠKA INTERNETE";
                SecLastFmHdr.Text = "LAST.FM IMPORTAS"; SecFavHdr.Text = "MĖGSTAMIAUSIŲ LENTYNA"; BtnRemoveFav.Content = "Trinti";
                LblStylePreset.Text = "Greitas stilius (1 paspaudimas)"; LblChartTitle.Text = "Pavadinimas"; LblFooter.Text = "Poraštė";
                LblAspect.Text = "Proporcijos"; LblFont.Text = "Šriftas"; LblLabels.Text = "Aprašymai"; LblOverlay.Text = "Efektas";
                OptAspectSquare.Content = "1:1 (Albumai)"; OptAspectPoster.Content = "2:3 (Plakatas)";
                OptLabelSide.Content = "Šoninis sąrašas"; OptLabelUnder.Content = "Po viršeliu"; OptLabelNone.Content = "Be";
                OptOvNone.Content = "Be"; OptOvCd.Content = "CD dėžutė"; OptOvVinyl.Content = "Vinilas";
                ShowNumbersCheck.Content = "Rodyti numerius (#1, #2...) ant viršelių";
                ShowShelfCheck.Content = "Lentynos efektas po eilėmis";
                UseGradientCheck.Content = "Įjungti gradiento foną";
                LblBgColor.Text = "Fonas 1"; LblBgColor2.Text = "Fonas 2"; LblFgColor.Text = "Tekstas";
                BtnAutoBg.Content = "Fonas pagal viršelius"; BtnBgImg.Content = "Fono pav..."; BtnClearBgImg.Content = "Valyti foną";
                BtnPickLogo.Content = "Logo PNG..."; BtnClearLogo.Content = "Valyti logo"; BtnSearch.Content = "Ieškoti";
                LblSearchHint.Text = "Dukart spustelėkite. Ctrl+V įklijuoja paveikslėlį.";
                BtnShuffle.Content = "Sumaišyti"; BtnClearAll.Content = "Išvalyti"; BtnFitZoom.Content = "Pritaikyti";
            }
            else
            {
                Title = "OKŁADZINA 3.0.0 — Kreator plansz okładek";
                TabLayout.Header = "Układ"; TabStyle.Header = "Wygląd"; TabSearch.Header = "Szukaj";
                BtnAddFiles.Content = "+ Pliki"; BtnAddFolder.Content = "+ Folder"; BtnScanAlbums.Content = "+ Skanuj albumy";
                BtnUndo.Content = "Cofnij"; BtnRedo.Content = "Ponów"; BtnSave.Content = "Zapisz"; BtnLoad.Content = "Wczytaj";
                BtnCopyText.Content = "Lista"; BtnCopyImg.Content = "Kopiuj"; BtnExport.Content = "Eksportuj";
                ThemeBtn.Content = _isDarkTheme ? "Ciemny" : "Jasny";
                BtnPresetPodium.Content = "Podium TOP 3"; BtnPresetYear.Content = "Rok (12 m.)";
                SecLayoutHdr.Text = "SIATKA I TRYB PLANSZY"; SecTextsHdr.Text = "TYTUŁ, OPISY I OZNACZENIA"; SecFooterHdr.Text = "STOPKA I LOGO NA EKSPORCIE";
                SecStyleHdr.Text = "STYL I EFEKTY KAFELKÓW"; SecBgHdr.Text = "TŁO, GRADIENT I KOLORY"; SecSearchHdr.Text = "SZUKAJ OKŁADEK ONLINE";
                SecLastFmHdr.Text = "IMPORT Z LAST.FM"; SecFavHdr.Text = "PÓŁKA ULUBIONYCH (PPM -> ULUBIONE)"; BtnRemoveFav.Content = "Usuń";
                LblStylePreset.Text = "Gotowy styl planszy (1-klik)"; LblChartTitle.Text = "Tytuł planszy"; LblFooter.Text = "Podpis w stopce";
                LblAspect.Text = "Proporcje"; LblFont.Text = "Czcionka"; LblLabels.Text = "Opisy"; LblOverlay.Text = "Nakładka";
                OptAspectSquare.Content = "1:1 (Płyty)"; OptAspectPoster.Content = "2:3 (Plakat / Gra)";
                OptLabelSide.Content = "Lista z boku"; OptLabelUnder.Content = "Pod okładką"; OptLabelNone.Content = "Brak";
                OptOvNone.Content = "Brak"; OptOvCd.Content = "Pudełko CD"; OptOvVinyl.Content = "Winyl";
                ShowNumbersCheck.Content = "Pokaż numerki (#1, #2...) na okładkach";
                ShowShelfCheck.Content = "Efekt półki na płyty pod każdym rzędem";
                UseGradientCheck.Content = "Włącz tło gradientowe";
                LblBgColor.Text = "Kolor tła 1"; LblBgColor2.Text = "Kolor tła 2"; LblFgColor.Text = "Kolor tekstu";
                BtnAutoBg.Content = "Dobierz tło z okładek (Auto)"; BtnBgImg.Content = "Obraz tła..."; BtnClearBgImg.Content = "Usuń obraz tła";
                BtnPickLogo.Content = "Logo PNG..."; BtnClearLogo.Content = "Usuń logo"; BtnSearch.Content = "Szukaj";
                LblSearchHint.Text = "Dwuklik dodaje okładkę. Ctrl+V wkleja obraz ze schowka.";
                BtnShuffle.Content = "Wymieszaj"; BtnClearAll.Content = "Wyczyść planszę"; BtnFitZoom.Content = "Dopasuj";
            }
            StatusText.Text = T("st_ready");
            RenderBoard();
        }

        private void StylePreset_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_uiReady) return;
            _uiReady = false;
            switch (StylePresetCombo.SelectedIndex)
            {
                case 0:
                    BgColorBox.Text = "#0E0E12"; BgColor2Box.Text = "#1B1B26"; UseGradientCheck.IsChecked = false;
                    FgColorBox.Text = "#F2F2F7"; FontCombo.SelectedIndex = 0; OverlayCombo.SelectedIndex = 0;
                    GapSlider.Value = 8; RadiusSlider.Value = 4; ShadowSlider.Value = 35; break;
                case 1:
                    BgColorBox.Text = "#F4F5F8"; BgColor2Box.Text = "#DCE2EC"; UseGradientCheck.IsChecked = true;
                    FgColorBox.Text = "#181A20"; FontCombo.SelectedIndex = 1; OverlayCombo.SelectedIndex = 0;
                    GapSlider.Value = 10; RadiusSlider.Value = 6; ShadowSlider.Value = 20; break;
                case 2:
                    BgColorBox.Text = "#1D1814"; BgColor2Box.Text = "#33261C"; UseGradientCheck.IsChecked = true;
                    FgColorBox.Text = "#F3E5C8"; FontCombo.SelectedIndex = 2; OverlayCombo.SelectedIndex = 2;
                    GapSlider.Value = 10; RadiusSlider.Value = 2; ShadowSlider.Value = 50; break;
                case 3:
                    BgColorBox.Text = "#0B0818"; BgColor2Box.Text = "#24113B"; UseGradientCheck.IsChecked = true;
                    FgColorBox.Text = "#5CE1E6"; FontCombo.SelectedIndex = 3; OverlayCombo.SelectedIndex = 1;
                    GapSlider.Value = 8; RadiusSlider.Value = 8; ShadowSlider.Value = 60; break;
                case 4:
                    BgColorBox.Text = "#0A0A0C"; BgColor2Box.Text = "#241E0D"; UseGradientCheck.IsChecked = true;
                    FgColorBox.Text = "#F5C518"; FontCombo.SelectedIndex = 5; OverlayCombo.SelectedIndex = 0;
                    GapSlider.Value = 12; RadiusSlider.Value = 0; ShadowSlider.Value = 55; break;
            }
            _uiReady = true;
            RenderBoard();
        }

        private string? GetOrAskSavedKey(string filePath, string promptTitle, bool askIfMissing)
        {
            if (File.Exists(filePath))
            {
                string saved = File.ReadAllText(filePath).Trim();
                if (!string.IsNullOrEmpty(saved)) return saved;
            }
            if (!askIfMissing) return null;
            string? key = PromptText(promptTitle, "");
            if (!string.IsNullOrWhiteSpace(key))
            {
                Directory.CreateDirectory(AppDataDir);
                File.WriteAllText(filePath, key.Trim());
                return key.Trim();
            }
            return null;
        }

        private void PushUndo()
        {
            _undoStack.Push(_tiles.Select(t => t.Clone()).ToList());
            if (_undoStack.Count > 30)
            {
                var arr = _undoStack.ToArray().Take(30).Reverse().ToList();
                _undoStack.Clear();
                foreach (var snap in arr) _undoStack.Push(snap);
            }
            _redoStack.Clear();
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            if (_undoStack.Count == 0) return;
            _redoStack.Push(_tiles.Select(t => t.Clone()).ToList());
            _tiles = _undoStack.Pop();
            RenderBoard(); StatusText.Text = T("st_undo");
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            if (_redoStack.Count == 0) return;
            _undoStack.Push(_tiles.Select(t => t.Clone()).ToList());
            _tiles = _redoStack.Pop();
            RenderBoard(); StatusText.Text = T("st_redo");
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.Z) { Undo_Click(sender, e); e.Handled = true; }
                else if (e.Key == Key.Y) { Redo_Click(sender, e); e.Handled = true; }
                else if (e.Key == Key.C) { CopyClipboard_Click(sender, e); e.Handled = true; }
                else if (e.Key == Key.V) { PasteTileFromClipboard(); e.Handled = true; }
            }
        }

        private void PasteTileFromClipboard()
        {
            if (!Clipboard.ContainsImage()) return;
            try
            {
                var src = Clipboard.GetImage();
                if (src == null) return;
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(src));
                using var ms = new MemoryStream();
                enc.Save(ms);
                var bytes = ms.ToArray();
                var bmp = LoadBitmapFromBytes(bytes);
                if (bmp == null) return;

                PushUndo();
                int target = _selectedIndex;
                _tiles[target] = new TileItem { Title = $"Cover {target + 1}", ImageBase64 = Convert.ToBase64String(bytes), Image = bmp };
                _selectedIndex = Math.Min(GetRowStructure().Sum() - 1, target + 1);
                RenderBoard();
            }
            catch { }
        }

        private int[] GetRowStructure()
        {
            if (_isTop42) return new[] { 5, 5, 6, 6, 10, 10 };
            if (_isPodium) return new[] { 3, 5, 5 };
            if (_isYear12) return new[] { 4, 4, 4 };
            if (_isTierList) return new[] { _cols, _cols, _cols, _cols, _cols };
            var arr = new int[_rows];
            for (int i = 0; i < _rows; i++) arr[i] = _cols;
            return arr;
        }

        private void EnsureTileCount(int count) { while (_tiles.Count < count) _tiles.Add(new TileItem()); }

        private BitmapImage? LoadBitmapFromFile(string path)
        {
            if (!SecurityShield.ValidateImageFile(path, out _)) { UpdateShieldBadge(); return null; }
            UpdateShieldBadge();
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute); bmp.DecodePixelWidth = 600;
                bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private static BitmapImage? LoadBitmapFromBytes(byte[] bytes)
        {
            try
            {
                using var ms = new MemoryStream(bytes);
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms; bmp.DecodePixelWidth = 600;
                bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private TileItem? LoadFromAudioFile(string audioPath)
        {
            if (!SecurityShield.ValidateAudioFile(audioPath, out _)) { UpdateShieldBadge(); return null; }
            UpdateShieldBadge();
            try
            {
                using var tf = TagLib.File.Create(audioPath);
                var pic = tf.Tag.Pictures?.FirstOrDefault(p => p.Data != null && p.Data.Count > 0);
                if (pic == null) return null;
                var bytes = pic.Data.Data;
                var bmp = LoadBitmapFromBytes(bytes);
                if (bmp == null) return null;

                string artist = tf.Tag.FirstAlbumArtist ?? tf.Tag.FirstPerformer ?? "";
                string album = tf.Tag.Album ?? tf.Tag.Title ?? "";
                string title = !string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(album)
                    ? $"{artist} — {album}"
                    : (!string.IsNullOrWhiteSpace(album) ? album : IOPath.GetFileNameWithoutExtension(audioPath));

                return new TileItem { Title = title, ImageBase64 = Convert.ToBase64String(bytes), Image = bmp };
            }
            catch { return null; }
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            try { if (ColorConverter.ConvertFromString(hex.Trim()) is Color c) return c; }
            catch { }
            return fallback;
        }

        private static Brush ParseBrush(string hex, Brush fallback) => new SolidColorBrush(ParseColor(hex, ((SolidColorBrush)fallback).Color));

        private Brush GetBoardBackgroundBrush()
        {
            var c1 = ParseColor(BgColorBox.Text, Color.FromRgb(14, 14, 18));
            if (UseGradientCheck.IsChecked == true)
            {
                var c2 = ParseColor(BgColor2Box.Text, Color.FromRgb(30, 27, 46));
                return new LinearGradientBrush(c1, c2, GradAngleSlider.Value);
            }
            return new SolidColorBrush(c1);
        }

        private FontFamily GetSelectedFont() => new((FontCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Segoe UI");

        private void RenderBoard()
        {
            if (!_uiReady) return;

            var rows = GetRowStructure();
            int totalSlots = rows.Sum();
            EnsureTileCount(totalSlots);
            if (_selectedIndex >= totalSlots) _selectedIndex = Math.Max(0, totalSlots - 1);

            double gap = GapSlider.Value;
            double radius = RadiusSlider.Value;
            double shadowPct = ShadowSlider.Value;
            bool isPoster = AspectCombo.SelectedIndex == 1;
            int labelMode = LabelsCombo.SelectedIndex;
            int overlayMode = OverlayCombo.SelectedIndex;
            bool showNumbers = ShowNumbersCheck.IsChecked == true;
            bool showShelf = ShowShelfCheck.IsChecked == true;
            var font = GetSelectedFont();
            var months = MonthNames.TryGetValue(_lang, out var mArr) ? mArr : MonthNames["PL"];

            GapLabel.Text = $"{T("lbl_gap")}: {(int)gap} px";
            RadiusLabel.Text = $"{T("lbl_rad")}: {(int)radius} px";
            ShadowLabel.Text = $"{T("lbl_shd")}: {(int)shadowPct}%";
            GradAngleLabel.Text = $"{T("lbl_ang")}: {(int)GradAngleSlider.Value}°";
            ColsLabel.Text = $"{T("lbl_cols")}: {_cols}";
            RowsLabel.Text = $"{T("lbl_rows")}: {(_isTierList ? 5 : _rows)}";

            var bgBrush = GetBoardBackgroundBrush();
            var fgBrush = ParseBrush(FgColorBox.Text, Brushes.White);
            BgSwatchBtn.Background = ParseBrush(BgColorBox.Text, Brushes.Black);
            Bg2SwatchBtn.Background = ParseBrush(BgColor2Box.Text, Brushes.Black);
            FgSwatchBtn.Background = fgBrush;

            ExportBoard.Background = bgBrush;
            BoardTitleText.Text = ChartTitleBox.Text;
            BoardTitleText.Foreground = fgBrush;
            BoardTitleText.FontFamily = font;
            BoardTitleText.Visibility = string.IsNullOrWhiteSpace(ChartTitleBox.Text) ? Visibility.Collapsed : Visibility.Visible;

            BoardFooterText.Text = FooterBox.Text;
            BoardFooterText.Foreground = fgBrush;
            BoardFooterText.FontFamily = font;
            bool hasFooter = !string.IsNullOrWhiteSpace(FooterBox.Text) || BoardFooterLogo.Source != null;
            BoardFooterPanel.Visibility = hasFooter ? Visibility.Visible : Visibility.Collapsed;

            BoardRowsPanel.Children.Clear();
            SideListPanel.Children.Clear();
            SideListPanel.Visibility = labelMode == 0 ? Visibility.Visible : Visibility.Collapsed;

            double boardWidth = _isTierList ? 690.0 : 760.0;
            int idx = 0;

            for (int r = 0; r < rows.Length; r++)
            {
                int countInRow = rows[r];
                double tileW = (boardWidth - (countInRow - 1) * gap) / countInRow;
                double tileH = isPoster ? tileW * 1.5 : tileW;

                var rowPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 0, showShelf ? 0 : (r < rows.Length - 1 ? gap : 0))
                };
                var rowSideGroup = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };

                if (_isTierList && r < _tierNames.Length)
                {
                    int tierIdx = r;
                    var tierBadge = new Border
                    {
                        Width = 72, Height = tileH, CornerRadius = new CornerRadius(radius),
                        Background = ParseBrush(TierColors[tierIdx % TierColors.Length], Brushes.Gray),
                        Margin = new Thickness(0, 0, gap, 0), Cursor = Cursors.Hand
                    };
                    tierBadge.Child = new TextBlock
                    {
                        Text = _tierNames[tierIdx], Foreground = new SolidColorBrush(Color.FromRgb(18, 18, 22)),
                        FontWeight = FontWeights.ExtraBold, FontFamily = font,
                        FontSize = _tierNames[tierIdx].Length <= 2 ? 26 : 13,
                        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4)
                    };
                    tierBadge.MouseLeftButtonDown += (_, _) =>
                    {
                        string? name = PromptText($"Tier {tierIdx + 1}", _tierNames[tierIdx]);
                        if (!string.IsNullOrWhiteSpace(name)) { _tierNames[tierIdx] = name.Trim(); RenderBoard(); }
                    };
                    rowPanel.Children.Add(tierBadge);
                    if (labelMode == 0)
                    {
                        rowSideGroup.Children.Add(new TextBlock
                        {
                            Text = $"[{_tierNames[tierIdx]}]", Foreground = ParseBrush(TierColors[tierIdx % TierColors.Length], fgBrush),
                            FontWeight = FontWeights.Bold, FontFamily = font, FontSize = 12, Margin = new Thickness(0, 0, 0, 2)
                        });
                    }
                }

                for (int c = 0; c < countInRow; c++)
                {
                    int currentIndex = idx++;
                    var item = _tiles[currentIndex];
                    bool isSelected = !_suppressSelectionVisual && currentIndex == _selectedIndex;
                    bool isPodiumTop = _isPodium && currentIndex < 3;

                    var cellStack = new StackPanel { Width = tileW, Margin = new Thickness(0, 0, c < countInRow - 1 ? gap : 0, 0) };

                    Brush borderBrush = isSelected
                        ? (Brush)FindResource("AccentCol")
                        : (isPodiumTop ? ParseBrush(PodiumColors[currentIndex], Brushes.Gold) : new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)));

                    var tileBorder = new Border
                    {
                        Width = tileW, Height = tileH, CornerRadius = new CornerRadius(radius),
                        Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                        BorderBrush = borderBrush,
                        BorderThickness = new Thickness(isSelected ? 2.5 : (isPodiumTop ? 2.0 : 1)),
                        AllowDrop = true, Cursor = Cursors.Hand, Tag = currentIndex, ClipToBounds = true
                    };

                    if (shadowPct > 0 && item.Image != null)
                        tileBorder.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 14, ShadowDepth = 4, Opacity = shadowPct / 100.0 };

                    var tileGrid = new Grid();
                    if (item.Image != null)
                    {
                        var brush = new ImageBrush(item.Image)
                        {
                            Stretch = Stretch.UniformToFill,
                            AlignmentY = item.CropAlignY == 0 ? AlignmentY.Top : (item.CropAlignY == 2 ? AlignmentY.Bottom : AlignmentY.Center)
                        };
                        if (item.CropZoom > 1.01)
                            brush.RelativeTransform = new ScaleTransform(item.CropZoom, item.CropZoom, 0.5, 0.5);
                        tileGrid.Children.Add(new Rectangle { Fill = brush });

                        if (overlayMode == 1)
                        {
                            tileGrid.Children.Add(new Rectangle
                            {
                                Width = Math.Max(6, tileW * 0.065), HorizontalAlignment = HorizontalAlignment.Left,
                                Fill = new LinearGradientBrush(Color.FromArgb(140, 0, 0, 0), Color.FromArgb(60, 255, 255, 255), 0), IsHitTestVisible = false
                            });
                            tileGrid.Children.Add(new Rectangle
                            {
                                Fill = new LinearGradientBrush(Color.FromArgb(55, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 45), IsHitTestVisible = false
                            });
                        }
                        else if (overlayMode == 2)
                        {
                            tileGrid.Children.Add(new Rectangle
                            {
                                Fill = new RadialGradientBrush(Color.FromArgb(35, 255, 255, 255), Color.FromArgb(25, 0, 0, 0)), IsHitTestVisible = false
                            });
                        }
                    }
                    else
                    {
                        tileGrid.Children.Add(new TextBlock
                        {
                            Text = _isYear12 && currentIndex < 12 ? months[currentIndex] : $"{currentIndex + 1}",
                            Foreground = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
                            FontSize = _isYear12 ? 14 : Math.Max(11, tileW * 0.14), FontFamily = font,
                            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                        });
                    }

                    // Etykieta miesiąca w trybie Rok (12 m.)
                    if (_isYear12 && currentIndex < 12 && item.Image != null)
                    {
                        tileGrid.Children.Add(new Border
                        {
                            Background = new SolidColorBrush(Color.FromArgb(185, 10, 10, 16)),
                            CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2),
                            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                            Margin = new Thickness(5), IsHitTestVisible = false,
                            Child = new TextBlock
                            {
                                Text = months[currentIndex], Foreground = Brushes.White,
                                FontSize = 10.5, FontWeight = FontWeights.SemiBold, FontFamily = font
                            }
                        });
                    }

                    // Odznaka Podium (#1/#2/#3) lub numerki
                    if (isPodiumTop || (showNumbers && item.Image != null))
                    {
                        var badgeBg = isPodiumTop
                            ? ParseBrush(PodiumColors[currentIndex], Brushes.Gold)
                            : new SolidColorBrush(Color.FromArgb(175, 10, 10, 14));
                        var badgeFg = isPodiumTop ? Brushes.Black : Brushes.White;
                        tileGrid.Children.Add(new Border
                        {
                            Background = badgeBg, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2),
                            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                            Margin = new Thickness(5), IsHitTestVisible = false,
                            Child = new TextBlock
                            {
                                Text = $"#{currentIndex + 1}", Foreground = badgeFg,
                                FontSize = isPodiumTop ? 13 : Math.Max(9, Math.Min(12, tileW * 0.095)),
                                FontWeight = FontWeights.ExtraBold, FontFamily = font
                            }
                        });
                    }

                    if (item.Rating > 0 && item.Image != null)
                    {
                        tileGrid.Children.Add(new Border
                        {
                            Background = new SolidColorBrush(Color.FromArgb(175, 10, 10, 14)),
                            CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 2),
                            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                            Margin = new Thickness(5), IsHitTestVisible = false,
                            Child = new TextBlock
                            {
                                Text = new string('★', item.Rating),
                                Foreground = new SolidColorBrush(Color.FromRgb(255, 204, 51)),
                                FontSize = Math.Max(10, Math.Min(13, tileW * 0.1))
                            }
                        });
                    }

                    tileBorder.Child = tileGrid;

                    tileBorder.MouseLeftButtonDown += Tile_MouseLeftButtonDown;
                    tileBorder.MouseMove += Tile_MouseMove;
                    tileBorder.Drop += Tile_Drop;
                    tileBorder.DragOver += Tile_DragOver;

                    // Menu kontekstowe
                    var ctx = new ContextMenu();
                    var mPick = new MenuItem { Header = T("ctx_pick") }; mPick.Click += (_, _) => PickSingleFileForTile(currentIndex);
                    var mPaste = new MenuItem { Header = T("ctx_paste") }; mPaste.Click += (_, _) => { _selectedIndex = currentIndex; PasteTileFromClipboard(); };
                    var mEdit = new MenuItem { Header = T("ctx_edit") }; mEdit.Click += (_, _) => EditTileTitle(currentIndex);
                    var mFav = new MenuItem { Header = T("ctx_fav") }; mFav.Click += (_, _) => AddTileToFavorites(currentIndex);

                    var mRate = new MenuItem { Header = T("ctx_rate") };
                    var mRate0 = new MenuItem { Header = T("ctx_rate_none") }; mRate0.Click += (_, _) => { _tiles[currentIndex].Rating = 0; RenderBoard(); };
                    mRate.Items.Add(mRate0);
                    for (int st = 1; st <= 5; st++)
                    {
                        int stars = st;
                        var ms = new MenuItem { Header = new string('★', stars) };
                        ms.Click += (_, _) => { _tiles[currentIndex].Rating = stars; RenderBoard(); };
                        mRate.Items.Add(ms);
                    }

                    var mCrop = new MenuItem { Header = T("ctx_crop") };
                    var cTop = new MenuItem { Header = T("ctx_top") }; cTop.Click += (_, _) => { _tiles[currentIndex].CropAlignY = 0; RenderBoard(); };
                    var cMid = new MenuItem { Header = T("ctx_mid") }; cMid.Click += (_, _) => { _tiles[currentIndex].CropAlignY = 1; RenderBoard(); };
                    var cBot = new MenuItem { Header = T("ctx_bot") }; cBot.Click += (_, _) => { _tiles[currentIndex].CropAlignY = 2; RenderBoard(); };
                    var z100 = new MenuItem { Header = "Zoom 100%" }; z100.Click += (_, _) => { _tiles[currentIndex].CropZoom = 1.0; RenderBoard(); };
                    var z120 = new MenuItem { Header = "Zoom 120%" }; z120.Click += (_, _) => { _tiles[currentIndex].CropZoom = 1.2; RenderBoard(); };
                    var z145 = new MenuItem { Header = "Zoom 145%" }; z145.Click += (_, _) => { _tiles[currentIndex].CropZoom = 1.45; RenderBoard(); };
                    mCrop.Items.Add(cTop); mCrop.Items.Add(cMid); mCrop.Items.Add(cBot);
                    mCrop.Items.Add(new Separator()); mCrop.Items.Add(z100); mCrop.Items.Add(z120); mCrop.Items.Add(z145);

                    var mClear = new MenuItem { Header = T("ctx_clear") }; mClear.Click += (_, _) => { PushUndo(); _tiles[currentIndex] = new TileItem(); RenderBoard(); };

                    ctx.Items.Add(mPick); ctx.Items.Add(mPaste); ctx.Items.Add(mEdit); ctx.Items.Add(mFav);
                    ctx.Items.Add(new Separator()); ctx.Items.Add(mRate); ctx.Items.Add(mCrop);
                    ctx.Items.Add(new Separator()); ctx.Items.Add(mClear);
                    tileBorder.ContextMenu = ctx;

                    cellStack.Children.Add(tileBorder);

                    if (labelMode == 1 && !string.IsNullOrWhiteSpace(item.Title))
                    {
                        cellStack.Children.Add(new TextBlock
                        {
                            Text = item.Title, Foreground = fgBrush, FontFamily = font,
                            FontSize = Math.Max(9.5, Math.Min(12, tileW * 0.095)),
                            TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 0)
                        });
                    }

                    rowPanel.Children.Add(cellStack);

                    if (labelMode == 0 && (!_isTierList || !string.IsNullOrWhiteSpace(item.Title)))
                    {
                        string starsSuffix = item.Rating > 0 ? $"  {new string('★', item.Rating)}" : "";
                        string prefix = _isYear12 && currentIndex < 12 ? $"{months[currentIndex]}: " : (_isTierList ? "• " : $"{currentIndex + 1,2}. ");
                        string text = string.IsNullOrWhiteSpace(item.Title) ? "—" : item.Title + starsSuffix;
                        rowSideGroup.Children.Add(new TextBlock
                        {
                            Text = prefix + text,
                            Foreground = string.IsNullOrWhiteSpace(item.Title) ? new SolidColorBrush(Color.FromArgb(90, 200, 200, 210)) : fgBrush,
                            FontFamily = font, FontSize = _isTop42 ? 11.5 : 13,
                            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2)
                        });
                    }
                }

                BoardRowsPanel.Children.Add(rowPanel);

                // Efekt półki na płyty pod każdym rzędem
                if (showShelf)
                {
                    var shelf = new Border
                    {
                        Height = 10,
                        CornerRadius = new CornerRadius(2),
                        Margin = new Thickness(-6, 3, -6, r < rows.Length - 1 ? Math.Max(10, gap + 4) : 4),
                        Background = new LinearGradientBrush(
                            Color.FromRgb(95, 74, 58),
                            Color.FromRgb(42, 32, 24), 90),
                        Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 10, ShadowDepth = 4, Opacity = 0.65 }
                    };
                    BoardRowsPanel.Children.Add(shelf);
                }

                if (labelMode == 0) SideListPanel.Children.Add(rowSideGroup);
            }
        }

        private string BuildTextListString()
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(ChartTitleBox.Text)) sb.AppendLine(ChartTitleBox.Text.Trim()).AppendLine();
            var months = MonthNames.TryGetValue(_lang, out var mArr) ? mArr : MonthNames["PL"];
            var rows = GetRowStructure();
            int idx = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                if (_isTierList && r < _tierNames.Length) sb.AppendLine($"=== {_tierNames[r]} ===");
                for (int c = 0; c < rows[r]; c++)
                {
                    int cur = idx++;
                    if (cur < _tiles.Count && !string.IsNullOrWhiteSpace(_tiles[cur].Title))
                    {
                        string st = _tiles[cur].Rating > 0 ? $" [{new string('★', _tiles[cur].Rating)}]" : "";
                        string prefix = _isYear12 && cur < 12 ? $"{months[cur]}: " : (_isTierList ? "- " : $"{cur + 1}. ");
                        sb.AppendLine($"{prefix}{_tiles[cur].Title}{st}");
                    }
                }
                if (_isTierList) sb.AppendLine();
            }
            return sb.ToString().Trim();
        }

        private void CopyTextList_Click(object sender, RoutedEventArgs e)
        {
            Clipboard.SetText(BuildTextListString());
            StatusText.Text = T("st_copied_list");
        }

        private void Tile_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border b || b.Tag is not int idx) return;
            _dragStartPoint = e.GetPosition(null); _selectedIndex = idx;
            if (e.ClickCount == 2) { PickSingleFileForTile(idx); return; }
            RenderBoard();
        }

        private void Tile_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || sender is not Border b || b.Tag is not int idx) return;
            Vector diff = _dragStartPoint - e.GetPosition(null);
            if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                DragDrop.DoDragDrop(b, new DataObject("OkladzinaTileIndex", idx), DragDropEffects.Move);
        }

        private void Tile_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = (e.Data.GetDataPresent("OkladzinaTileIndex") || e.Data.GetDataPresent(DataFormats.FileDrop)) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Tile_Drop(object sender, DragEventArgs e)
        {
            if (sender is not Border b || b.Tag is not int targetIdx) return;
            if (e.Data.GetDataPresent("OkladzinaTileIndex"))
            {
                int sourceIdx = (int)e.Data.GetData("OkladzinaTileIndex");
                if (sourceIdx != targetIdx)
                {
                    PushUndo(); (_tiles[sourceIdx], _tiles[targetIdx]) = (_tiles[targetIdx], _tiles[sourceIdx]);
                    _selectedIndex = targetIdx; RenderBoard();
                }
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
                LoadAnyFilesStartingAt(((string[])e.Data.GetData(DataFormats.FileDrop)).OrderBy(f => f).ToArray(), targetIdx);
        }

        private void LoadAnyFilesStartingAt(string[] files, int startIdx)
        {
            var items = new List<TileItem>();
            foreach (var f in files)
            {
                string ext = IOPath.GetExtension(f).ToLowerInvariant();
                if (ImageExts.Contains(ext))
                {
                    var bmp = LoadBitmapFromFile(f);
                    if (bmp != null) items.Add(new TileItem { Title = IOPath.GetFileNameWithoutExtension(f), LocalPath = f, Image = bmp });
                }
                else if (AudioExts.Contains(ext))
                {
                    var tile = LoadFromAudioFile(f);
                    if (tile != null) items.Add(tile);
                }
            }
            LoadTilesStartingAt(items, startIdx);
        }

        private void LoadTilesStartingAt(List<TileItem> items, int startIdx)
        {
            if (items.Count == 0) return;
            PushUndo();
            int totalSlots = GetRowStructure().Sum();
            int loaded = 0;
            for (int i = 0; i < items.Count && (startIdx + i) < totalSlots; i++) { _tiles[startIdx + i] = items[i]; loaded++; }
            _selectedIndex = Math.Min(totalSlots - 1, startIdx + loaded);
            RenderBoard();
        }

        private void PickSingleFileForTile(int idx)
        {
            var dlg = new OpenFileDialog { Filter = "Obrazy i Audio|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.mp3;*.flac;*.m4a;*.ogg|All|*.*" };
            if (dlg.ShowDialog() == true) LoadAnyFilesStartingAt(new[] { dlg.FileName }, idx);
        }

        private void AddFiles_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Obrazy i Audio|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.mp3;*.flac;*.m4a;*.ogg|All|*.*", Multiselect = true };
            if (dlg.ShowDialog() == true) LoadAnyFilesStartingAt(dlg.FileNames, FindFirstEmptyOrSelected());
        }

        private void AddFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog();
            if (dlg.ShowDialog() == true) LoadAnyFilesStartingAt(Directory.GetFiles(dlg.FolderName).OrderBy(f => f).ToArray(), FindFirstEmptyOrSelected());
        }

        private void ScanSubfolders_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog();
            if (dlg.ShowDialog() != true) return;
            var found = new List<TileItem>();
            try
            {
                var dirs = new List<string> { dlg.FolderName };
                dirs.AddRange(Directory.EnumerateDirectories(dlg.FolderName, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }));
                foreach (var dir in dirs.OrderBy(d => d))
                {
                    string[] files; try { files = Directory.GetFiles(dir); } catch { continue; }
                    var audioFiles = files.Where(f => AudioExts.Contains(IOPath.GetExtension(f).ToLowerInvariant())).OrderBy(f => f).ToList();
                    var images = files.Where(f => ImageExts.Contains(IOPath.GetExtension(f).ToLowerInvariant())).OrderBy(f => f).ToList();
                    TileItem? foundTile = null;
                    string? bestImg = CoverNames.Select(p => images.FirstOrDefault(i => IOPath.GetFileNameWithoutExtension(i).Equals(p, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x != null);
                    if (bestImg != null) { var bmp = LoadBitmapFromFile(bestImg); if (bmp != null) foundTile = new TileItem { Title = new DirectoryInfo(dir).Name, LocalPath = bestImg, Image = bmp }; }
                    if (foundTile == null && audioFiles.Count > 0) foreach (var af in audioFiles.Take(3)) { foundTile = LoadFromAudioFile(af); if (foundTile != null) break; }
                    if (foundTile == null && audioFiles.Count > 0 && images.Count > 0) { var bmp = LoadBitmapFromFile(images[0]); if (bmp != null) foundTile = new TileItem { Title = new DirectoryInfo(dir).Name, LocalPath = images[0], Image = bmp }; }
                    if (foundTile != null) found.Add(foundTile);
                }
                LoadTilesStartingAt(found, FindFirstEmptyOrSelected());
                StatusText.Text = $"{T("st_found")}: {found.Count}";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private async void ImportLastFm_Click(object sender, RoutedEventArgs e)
        {
            string user = LastFmUserBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(user)) return;

            string? apiKey = GetOrAskSavedKey(LastFmKeyFile, "Last.fm API Key (last.fm/api/account/create)", true);
            if (string.IsNullOrWhiteSpace(apiKey)) return;

            string period = (LastFmPeriodCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "1month";
            int limit = GetRowStructure().Sum();
            StatusText.Text = $"Last.fm: {user} ({period})...";

            try
            {
                string url = $"https://ws.audioscrobbler.com/2.0/?method=user.gettopalbums&user={Uri.EscapeDataString(user)}&period={period}&api_key={Uri.EscapeDataString(apiKey)}&format=json&limit={limit}";
                string json = await Http.GetStringAsync(url);
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("topalbums", out var ta) || !ta.TryGetProperty("album", out var albums))
                {
                    StatusText.Text = "Last.fm: brak danych.";
                    return;
                }

                var rawList = new List<(string Title, string ImgUrl)>();
                foreach (var al in albums.EnumerateArray())
                {
                    string albumName = al.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string artistName = al.TryGetProperty("artist", out var a) && a.TryGetProperty("name", out var an) ? an.GetString() ?? "" : "";
                    string imgUrl = "";
                    if (al.TryGetProperty("image", out var imgs) && imgs.ValueKind == JsonValueKind.Array)
                        foreach (var im in imgs.EnumerateArray())
                        {
                            string u = im.TryGetProperty("#text", out var txt) ? txt.GetString() ?? "" : "";
                            if (!string.IsNullOrWhiteSpace(u)) imgUrl = u;
                        }
                    rawList.Add(($"{artistName} — {albumName}", imgUrl));
                }

                var imported = new TileItem?[rawList.Count];
                await Task.WhenAll(rawList.Select(async (item, i) =>
                {
                    string imgUrl = item.ImgUrl;
                    if (string.IsNullOrWhiteSpace(imgUrl))
                    {
                        var fallback = await SearchDeezerAsync(item.Title.Replace(" — ", " "), 1);
                        if (fallback.Count > 0) imgUrl = fallback[0].ImageUrl;
                    }
                    if (string.IsNullOrWhiteSpace(imgUrl)) return;
                    try
                    {
                        var bytes = await Http.GetByteArrayAsync(imgUrl);
                        var bmp = LoadBitmapFromBytes(bytes);
                        if (bmp != null) imported[i] = new TileItem { Title = item.Title, ImageBase64 = Convert.ToBase64String(bytes), Image = bmp };
                    }
                    catch { }
                }));

                var valid = imported.Where(x => x != null).Cast<TileItem>().ToList();
                LoadTilesStartingAt(valid, 0);
                StatusText.Text = $"Last.fm: {valid.Count}";
            }
            catch (Exception ex) { StatusText.Text = $"Last.fm error: {ex.Message}"; }
        }

        private int FindFirstEmptyOrSelected()
        {
            int total = GetRowStructure().Sum();
            for (int i = 0; i < total; i++) if (_tiles[i].Image == null) return i;
            return _selectedIndex;
        }

        private void EditTileTitle(int idx)
        {
            string? result = PromptText(T("ctx_edit"), _tiles[idx].Title);
            if (result != null) { PushUndo(); _tiles[idx].Title = result; RenderBoard(); }
        }

        private string? PromptText(string title, string initial)
        {
            var win = new Window
            {
                Title = title, Width = 390, Height = 145, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
                ResizeMode = ResizeMode.NoResize, Background = (Brush)FindResource("PanelBg"), Foreground = (Brush)FindResource("TextMain")
            };
            var sp = new StackPanel { Margin = new Thickness(14) };
            var tb = new TextBox { Text = initial, Margin = new Thickness(0, 0, 0, 12) };
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var okBtn = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancelBtn = new Button { Content = "Cancel", Width = 80, IsCancel = true };
            okBtn.Click += (_, _) => { win.DialogResult = true; win.Close(); };
            btnPanel.Children.Add(okBtn); btnPanel.Children.Add(cancelBtn);
            sp.Children.Add(tb); sp.Children.Add(btnPanel);
            win.Content = sp; tb.Focus(); tb.SelectAll();
            return win.ShowDialog() == true ? tb.Text : null;
        }

        private void PickBgColor_Click(object sender, RoutedEventArgs e) { string? h = ShowColorPaletteDialog(); if (h != null) BgColorBox.Text = h; }
        private void PickBgColor2_Click(object sender, RoutedEventArgs e) { string? h = ShowColorPaletteDialog(); if (h != null) BgColor2Box.Text = h; }
        private void PickFgColor_Click(object sender, RoutedEventArgs e) { string? h = ShowColorPaletteDialog(); if (h != null) FgColorBox.Text = h; }

        private string? ShowColorPaletteDialog()
        {
            string[] palette = {
                "#0E0E12", "#181820", "#1E1B2E", "#101E26", "#1A221A", "#261418",
                "#FFFFFF", "#F2F2F7", "#E2E8F0", "#FEF3C7", "#DBEAFE", "#FCE7F3",
                "#4F8CFF", "#EF4444", "#F59E0B", "#10B981", "#8B5CF6", "#EC4899"
            };
            string? picked = null;
            var win = new Window
            {
                Title = "Color", Width = 290, Height = 210, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
                ResizeMode = ResizeMode.NoResize, Background = (Brush)FindResource("PanelBg"), Foreground = (Brush)FindResource("TextMain")
            };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Margin = new Thickness(12) };
            foreach (var hex in palette)
            {
                var b = new Button { Background = ParseBrush(hex, Brushes.Black), Margin = new Thickness(4), Height = 36, ToolTip = hex };
                b.Click += (_, _) => { picked = hex; win.DialogResult = true; win.Close(); };
                grid.Children.Add(b);
            }
            win.Content = grid;
            return win.ShowDialog() == true ? picked : null;
        }

        private void AutoBgFromCovers_Click(object sender, RoutedEventArgs e)
        {
            long sumR = 0, sumG = 0, sumB = 0, count = 0;
            int total = GetRowStructure().Sum();
            for (int i = 0; i < total; i++)
            {
                var img = _tiles[i].Image; if (img == null) continue;
                try
                {
                    var scaled = new TransformedBitmap(img, new ScaleTransform(16.0 / img.PixelWidth, 16.0 / img.PixelHeight));
                    var conv = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
                    byte[] px = new byte[conv.PixelWidth * conv.PixelHeight * 4];
                    conv.CopyPixels(px, conv.PixelWidth * 4, 0);
                    for (int p = 0; p < px.Length; p += 4) { sumB += px[p]; sumG += px[p + 1]; sumR += px[p + 2]; count++; }
                }
                catch { }
            }
            if (count == 0) return;
            byte r = (byte)(sumR / count * 0.30), g = (byte)(sumG / count * 0.30), b = (byte)(sumB / count * 0.30);
            BgColorBox.Text = $"#{r:X2}{g:X2}{b:X2}";
            BgColor2Box.Text = $"#{(byte)(r * 0.45):X2}{(byte)(g * 0.45):X2}{(byte)(b * 0.45):X2}";
        }

        private void PickFooterLogo_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Logo PNG/JPG|*.png;*.jpg;*.webp" };
            if (dlg.ShowDialog() == true)
            {
                var bmp = LoadBitmapFromFile(dlg.FileName);
                if (bmp == null) return;
                _footerLogoPath = dlg.FileName;
                BoardFooterLogo.Source = bmp;
                BoardFooterLogo.Visibility = Visibility.Visible;
                RenderBoard();
            }
        }

        private void ClearFooterLogo_Click(object sender, RoutedEventArgs e)
        {
            _footerLogoPath = null; BoardFooterLogo.Source = null; BoardFooterLogo.Visibility = Visibility.Collapsed; RenderBoard();
        }

        private void ZoomSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_uiReady) return;
            double z = ZoomSlider.Value / 100.0;
            BoardScale.ScaleX = z; BoardScale.ScaleY = z;
            ZoomLabel.Text = $"Zoom: {(int)ZoomSlider.Value}%";
        }

        private void FitZoom_Click(object sender, RoutedEventArgs e)
        {
            ExportBoard.UpdateLayout();
            double bw = ExportBoard.ActualWidth, bh = ExportBoard.ActualHeight;
            if (bw <= 0 || bh <= 0) return;
            double fit = Math.Min(Math.Max(200, BoardScroll.ViewportWidth - 48) / bw, Math.Max(200, BoardScroll.ViewportHeight - 48) / bh) * 100.0;
            ZoomSlider.Value = Math.Max(30, Math.Min(180, Math.Floor(fit)));
        }

        private void Preset3x3_Click(object sender, RoutedEventArgs e) => SetGrid(3, 3, false, false, false, false);
        private void Preset4x4_Click(object sender, RoutedEventArgs e) => SetGrid(4, 4, false, false, false, false);
        private void Preset5x5_Click(object sender, RoutedEventArgs e) => SetGrid(5, 5, false, false, false, false);
        private void PresetTop42_Click(object sender, RoutedEventArgs e) => SetGrid(10, 6, true, false, false, false);
        private void PresetTierList_Click(object sender, RoutedEventArgs e) => SetGrid(6, 5, false, true, false, false);
        private void PresetPodium_Click(object sender, RoutedEventArgs e) => SetGrid(5, 3, false, false, true, false);
        private void PresetYear12_Click(object sender, RoutedEventArgs e) => SetGrid(4, 3, false, false, false, true);

        private void SetGrid(int c, int r, bool top42, bool tierList, bool podium, bool year12)
        {
            _uiReady = false;
            _isTop42 = top42; _isTierList = tierList; _isPodium = podium; _isYear12 = year12;
            _cols = c; _rows = r; ColsSlider.Value = c; RowsSlider.Value = r;
            _uiReady = true; RenderBoard();
        }

        private void CustomGrid_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_uiReady) return;
            _isTop42 = false; _isPodium = false; _isYear12 = false;
            _cols = (int)ColsSlider.Value;
            if (!_isTierList) _rows = (int)RowsSlider.Value;
            RenderBoard();
        }

        private void StyleControl_Changed(object sender, EventArgs e) => RenderBoard();
        private void PickBgImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp" };
            if (dlg.ShowDialog() == true)
            {
                var bmp = LoadBitmapFromFile(dlg.FileName);
                if (bmp != null) { _bgImagePath = dlg.FileName; BoardBgImage.Source = bmp; }
            }
        }
        private void ClearBgImage_Click(object sender, RoutedEventArgs e) { _bgImagePath = null; BoardBgImage.Source = null; }

        // Wyszukiwarka online (Muzyka, Gry Steam HD, Filmy/Seriale, Książki)
        private void SearchBox_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) SearchOnline_Click(sender, e); }

        private async Task<List<SearchResultItem>> SearchDeezerAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://api.deezer.com/search/album?q={Uri.EscapeDataString(q)}&limit={limit}"));
                if (!doc.RootElement.TryGetProperty("data", out var data)) return list;
                foreach (var el in data.EnumerateArray())
                {
                    string album = el.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string artist = el.TryGetProperty("artist", out var a) && a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string art = el.TryGetProperty("cover_xl", out var xl) ? xl.GetString() ?? "" : (el.TryGetProperty("cover_big", out var big) ? big.GetString() ?? "" : "");
                    if (!string.IsNullOrEmpty(art)) list.Add(new SearchResultItem { DisplayTitle = $"{artist} — {album} [Deezer]", ImageUrl = art });
                }
            }
            catch { }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchItunesAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://itunes.apple.com/search?term={Uri.EscapeDataString(q)}&entity=album&limit={limit}"));
                if (!doc.RootElement.TryGetProperty("results", out var res)) return list;
                foreach (var el in res.EnumerateArray())
                {
                    string artist = el.TryGetProperty("artistName", out var a) ? a.GetString() ?? "" : "";
                    string album = el.TryGetProperty("collectionName", out var c) ? c.GetString() ?? "" : "";
                    string art = el.TryGetProperty("artworkUrl100", out var u) ? (u.GetString() ?? "").Replace("100x100bb", "600x600bb") : "";
                    if (!string.IsNullOrEmpty(art)) list.Add(new SearchResultItem { DisplayTitle = $"{artist} — {album} [iTunes]", ImageUrl = art });
                }
            }
            catch { }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchMusicBrainzAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://musicbrainz.org/ws/2/release-group/?query={Uri.EscapeDataString(q)}&fmt=json&limit={limit}"));
                if (!doc.RootElement.TryGetProperty("release-groups", out var groups)) return list;
                foreach (var el in groups.EnumerateArray())
                {
                    string id = el.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                    string title = el.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string artist = el.TryGetProperty("artist-credit", out var ac) && ac.GetArrayLength() > 0 && ac[0].TryGetProperty("name", out var an) ? an.GetString() ?? "" : "";
                    if (!string.IsNullOrEmpty(id))
                        list.Add(new SearchResultItem { DisplayTitle = string.IsNullOrEmpty(artist) ? $"{title} [MB]" : $"{artist} — {title} [MB]", ImageUrl = $"https://coverartarchive.org/release-group/{id}/front-500" });
                }
            }
            catch { }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchAudioDbAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            var seen = new HashSet<string>();
            foreach (var url in new[] { $"https://www.theaudiodb.com/api/v1/json/2/searchalbum.php?s={Uri.EscapeDataString(q)}", $"https://www.theaudiodb.com/api/v1/json/2/searchalbum.php?a={Uri.EscapeDataString(q)}" })
            {
                try
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
                    if (!doc.RootElement.TryGetProperty("album", out var albums) || albums.ValueKind != JsonValueKind.Array) continue;
                    foreach (var el in albums.EnumerateArray())
                    {
                        string art = el.TryGetProperty("strAlbumThumb", out var th) && th.ValueKind == JsonValueKind.String ? th.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(art) || !seen.Add(art)) continue;
                        string artist = el.TryGetProperty("strArtist", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() ?? "" : "";
                        string album = el.TryGetProperty("strAlbum", out var al) && al.ValueKind == JsonValueKind.String ? al.GetString() ?? "" : "";
                        list.Add(new SearchResultItem { DisplayTitle = $"{artist} — {album} [AudioDB]", ImageUrl = art });
                        if (list.Count >= limit) return list;
                    }
                }
                catch { }
            }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchDiscogsAsync(string q, int limit, string? token)
        {
            var list = new List<SearchResultItem>();
            if (string.IsNullOrWhiteSpace(token)) return list;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.discogs.com/database/search?q={Uri.EscapeDataString(q)}&type=release&per_page={limit}");
                req.Headers.Add("Authorization", $"Discogs token={token}");
                using var resp = await Http.SendAsync(req);
                if (!resp.IsSuccessStatusCode) return list;
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                if (!doc.RootElement.TryGetProperty("results", out var res)) return list;
                foreach (var el in res.EnumerateArray())
                {
                    string title = el.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string art = el.TryGetProperty("cover_image", out var c) ? c.GetString() ?? "" : "";
                    if (!string.IsNullOrEmpty(art) && !art.EndsWith("spacer.gif")) list.Add(new SearchResultItem { DisplayTitle = $"{title} [Discogs]", ImageUrl = art });
                }
            }
            catch { }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchSteamGamesAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            try
            {
                string json = await Http.GetStringAsync($"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(q)}&l=english&cc=us");
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("items", out var items)) return list;
                foreach (var el in items.EnumerateArray().Take(limit))
                {
                    if (!el.TryGetProperty("id", out var idEl)) continue;
                    long appId = idEl.GetInt64();
                    string name = el.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string art = $"https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900_2x.jpg";
                    list.Add(new SearchResultItem { DisplayTitle = $"{name} [Steam]", ImageUrl = art });
                }
            }
            catch { }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchMoviesTvAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            var urls = new[]
            {
                $"https://itunes.apple.com/search?term={Uri.EscapeDataString(q)}&entity=movie&limit={limit / 2}",
                $"https://itunes.apple.com/search?term={Uri.EscapeDataString(q)}&entity=tvSeason&limit={limit / 2}"
            };
            foreach (var url in urls)
            {
                try
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
                    if (!doc.RootElement.TryGetProperty("results", out var res)) continue;
                    foreach (var el in res.EnumerateArray())
                    {
                        string title = el.TryGetProperty("trackName", out var tn) ? tn.GetString() ?? "" :
                                       (el.TryGetProperty("collectionName", out var cn) ? cn.GetString() ?? "" : "");
                        string art = el.TryGetProperty("artworkUrl100", out var u) ? (u.GetString() ?? "").Replace("100x100bb", "600x600bb") : "";
                        if (!string.IsNullOrEmpty(art) && !string.IsNullOrEmpty(title))
                            list.Add(new SearchResultItem { DisplayTitle = $"{title} [Film/TV]", ImageUrl = art });
                    }
                }
                catch { }
            }
            return list;
        }

        private async Task<List<SearchResultItem>> SearchOpenLibraryAsync(string q, int limit)
        {
            var list = new List<SearchResultItem>();
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://openlibrary.org/search.json?q={Uri.EscapeDataString(q)}&limit={limit}"));
                if (!doc.RootElement.TryGetProperty("docs", out var docs)) return list;
                foreach (var el in docs.EnumerateArray())
                {
                    if (!el.TryGetProperty("cover_i", out var coverId)) continue;
                    string title = el.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string author = el.TryGetProperty("author_name", out var au) && au.GetArrayLength() > 0 ? au[0].GetString() ?? "" : "";
                    list.Add(new SearchResultItem { DisplayTitle = string.IsNullOrEmpty(author) ? title : $"{author} — {title}", ImageUrl = $"https://covers.openlibrary.org/b/id/{coverId.GetInt64()}-L.jpg" });
                }
            }
            catch { }
            return list;
        }

        private async void SearchOnline_Click(object sender, RoutedEventArgs e)
        {
            string q = SearchBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(q)) return;

            StatusText.Text = T("st_searching");
            SearchResultsList.ItemsSource = null;
            var results = new List<SearchResultItem>();
            try
            {
                int mode = SearchSourceCombo.SelectedIndex;
                if (mode == 0)
                {
                    string? token = GetOrAskSavedKey(DiscogsTokenFile, "", false);
                    var t1 = SearchDeezerAsync(q, 6); var t2 = SearchItunesAsync(q, 6);
                    var t3 = SearchAudioDbAsync(q, 5); var t4 = SearchDiscogsAsync(q, 5, token);
                    await Task.WhenAll(t1, t2, t3, t4);
                    results.AddRange(t1.Result); results.AddRange(t2.Result); results.AddRange(t3.Result); results.AddRange(t4.Result);
                }
                else if (mode == 1) results = await SearchDeezerAsync(q, 14);
                else if (mode == 2) results = await SearchItunesAsync(q, 14);
                else if (mode == 3) results = await SearchMusicBrainzAsync(q, 14);
                else if (mode == 4) results = await SearchAudioDbAsync(q, 14);
                else if (mode == 5)
                {
                    string? token = GetOrAskSavedKey(DiscogsTokenFile, "Token Discogs (discogs.com/settings/developers)", true);
                    if (string.IsNullOrWhiteSpace(token)) return;
                    results = await SearchDiscogsAsync(q, 14, token);
                }
                else if (mode == 6) results = await SearchSteamGamesAsync(q, 14);
                else if (mode == 7) results = await SearchMoviesTvAsync(q, 14);
                else results = await SearchOpenLibraryAsync(q, 14);

                await Task.WhenAll(results.Select(async item =>
                {
                    try { item.Thumbnail = LoadBitmapFromBytes(await Http.GetByteArrayAsync(item.ImageUrl)); }
                    catch
                    {
                        // Steam fallback na header.jpg jeśli gra nie ma pionowej okładki 600x900
                        if (item.ImageUrl.Contains("library_600x900_2x.jpg"))
                        {
                            try
                            {
                                item.ImageUrl = item.ImageUrl.Replace("library_600x900_2x.jpg", "header.jpg");
                                item.Thumbnail = LoadBitmapFromBytes(await Http.GetByteArrayAsync(item.ImageUrl));
                            }
                            catch { }
                        }
                    }
                }));

                var valid = results.Where(r => r.Thumbnail != null).ToList();
                SearchResultsList.ItemsSource = valid;
                StatusText.Text = $"{T("st_found")}: {valid.Count}";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private async void SearchResult_Add(object sender, MouseButtonEventArgs e)
        {
            if (SearchResultsList.SelectedItem is not SearchResultItem sel) return;
            try
            {
                var bytes = await Http.GetByteArrayAsync(sel.ImageUrl);
                var bmp = LoadBitmapFromBytes(bytes);
                if (bmp == null) return;
                PushUndo();
                int target = _tiles[_selectedIndex].Image == null ? _selectedIndex : FindFirstEmptyOrSelected();
                string cleanTitle = Regex.Replace(sel.DisplayTitle, @" \[(Deezer|iTunes|MB|AudioDB|Discogs|Steam|Film/TV)\]$", "");
                _tiles[target] = new TileItem { Title = cleanTitle, ImageBase64 = Convert.ToBase64String(bytes), Image = bmp };
                _selectedIndex = Math.Min(GetRowStructure().Sum() - 1, target + 1);
                RenderBoard();
            }
            catch { }
        }

        private void SaveProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "OKŁADZINA|*.okladzina|JSON|*.json", FileName = "moja_plansza.okladzina" };
            if (dlg.ShowDialog() != true) return;
            var data = new ProjectData
            {
                IsTop42 = _isTop42, IsTierList = _isTierList, IsPodium = _isPodium, IsYear12 = _isYear12, TierNames = _tierNames,
                Cols = _cols, Rows = _rows, ChartTitle = ChartTitleBox.Text, FooterText = FooterBox.Text,
                FooterLogoPath = _footerLogoPath, ShowNumbers = ShowNumbersCheck.IsChecked == true, ShowShelf = ShowShelfCheck.IsChecked == true,
                UseGradient = UseGradientCheck.IsChecked == true, BgHex = BgColorBox.Text, BgHex2 = BgColor2Box.Text,
                GradAngle = GradAngleSlider.Value, FgHex = FgColorBox.Text,
                AspectIndex = AspectCombo.SelectedIndex, FontIndex = FontCombo.SelectedIndex,
                LabelsIndex = LabelsCombo.SelectedIndex, OverlayIndex = OverlayCombo.SelectedIndex,
                Gap = GapSlider.Value, Radius = RadiusSlider.Value, Shadow = ShadowSlider.Value, BgImagePath = _bgImagePath,
                Tiles = _tiles.Select(t => new TileSaveData { Title = t.Title, LocalPath = t.LocalPath, ImageBase64 = t.ImageBase64, Rating = t.Rating, CropAlignY = t.CropAlignY, CropZoom = t.CropZoom }).ToList()
            };
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            StatusText.Text = $"{T("st_saved")}: {IOPath.GetFileName(dlg.FileName)}";
        }

        private void LoadProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "OKŁADZINA|*.okladzina;*.json" };
            if (dlg.ShowDialog() != true) return;
            if (!SecurityShield.ValidateProjectFile(dlg.FileName, out string reason))
            {
                UpdateShieldBadge();
                MessageBox.Show($"Tarcza OGŚ zablokowała plik:\n{reason}", "OKŁADZINA 3.0", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            UpdateShieldBadge();

            try
            {
                var data = JsonSerializer.Deserialize<ProjectData>(File.ReadAllText(dlg.FileName));
                if (data == null) return;
                _uiReady = false;
                _isTop42 = data.IsTop42; _isTierList = data.IsTierList; _isPodium = data.IsPodium; _isYear12 = data.IsYear12;
                if (data.TierNames != null && data.TierNames.Length == 5) _tierNames = data.TierNames;
                _cols = data.Cols; _rows = data.Rows; ColsSlider.Value = data.Cols; RowsSlider.Value = data.Rows;
                ChartTitleBox.Text = data.ChartTitle; FooterBox.Text = data.FooterText ?? "";
                ShowNumbersCheck.IsChecked = data.ShowNumbers; ShowShelfCheck.IsChecked = data.ShowShelf;
                UseGradientCheck.IsChecked = data.UseGradient;
                BgColorBox.Text = data.BgHex; BgColor2Box.Text = data.BgHex2 ?? "#1E1B2E"; GradAngleSlider.Value = data.GradAngle;
                FgColorBox.Text = data.FgHex; AspectCombo.SelectedIndex = data.AspectIndex; FontCombo.SelectedIndex = data.FontIndex;
                LabelsCombo.SelectedIndex = data.LabelsIndex; OverlayCombo.SelectedIndex = data.OverlayIndex;
                GapSlider.Value = data.Gap; RadiusSlider.Value = data.Radius; ShadowSlider.Value = data.Shadow;
                _bgImagePath = data.BgImagePath;
                BoardBgImage.Source = !string.IsNullOrEmpty(_bgImagePath) ? LoadBitmapFromFile(_bgImagePath) : null;
                _footerLogoPath = data.FooterLogoPath;
                BoardFooterLogo.Source = !string.IsNullOrEmpty(_footerLogoPath) ? LoadBitmapFromFile(_footerLogoPath) : null;
                BoardFooterLogo.Visibility = BoardFooterLogo.Source != null ? Visibility.Visible : Visibility.Collapsed;

                _tiles.Clear();
                foreach (var t in data.Tiles)
                {
                    BitmapImage? bmp = !string.IsNullOrEmpty(t.LocalPath) && File.Exists(t.LocalPath) ? LoadBitmapFromFile(t.LocalPath)
                        : (!string.IsNullOrEmpty(t.ImageBase64) ? LoadBitmapFromBytes(Convert.FromBase64String(t.ImageBase64)) : null);
                    _tiles.Add(new TileItem { Title = t.Title, LocalPath = t.LocalPath, ImageBase64 = t.ImageBase64, Rating = t.Rating, CropAlignY = t.CropAlignY, CropZoom = t.CropZoom <= 0 ? 1.0 : t.CropZoom, Image = bmp });
                }
                _uiReady = true; RenderBoard();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "OKŁADZINA", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private RenderTargetBitmap? RenderBoardBitmapCustom(int? fixedW, int? fixedH, double autoScale = 2.0)
        {
            _suppressSelectionVisual = true;
            double oldScaleX = BoardScale.ScaleX, oldScaleY = BoardScale.ScaleY;
            BoardScale.ScaleX = 1; BoardScale.ScaleY = 1;
            RenderBoard();
            ExportBoard.UpdateLayout();

            try
            {
                double srcW = ExportBoard.ActualWidth, srcH = ExportBoard.ActualHeight;
                if (srcW <= 0 || srcH <= 0) return null;

                int targetW = fixedW ?? (int)Math.Ceiling(srcW * autoScale);
                int targetH = fixedH ?? (int)Math.Ceiling(srcH * autoScale);

                var rtb = new RenderTargetBitmap(targetW, targetH, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(GetBoardBackgroundBrush(), null, new Rect(0, 0, targetW, targetH));
                    double pad = fixedW.HasValue ? 0.92 : 1.0;
                    double scale = Math.Min((targetW * pad) / srcW, (targetH * pad) / srcH);
                    double drawW = srcW * scale, drawH = srcH * scale;
                    dc.DrawRectangle(new VisualBrush(ExportBoard) { Stretch = Stretch.Uniform }, null,
                        new Rect((targetW - drawW) / 2.0, (targetH - drawH) / 2.0, drawW, drawH));
                }
                rtb.Render(dv);
                return rtb;
            }
            finally
            {
                BoardScale.ScaleX = oldScaleX; BoardScale.ScaleY = oldScaleY;
                _suppressSelectionVisual = false;
                RenderBoard();
            }
        }

        private RenderTargetBitmap? RenderBoardBitmap(double autoScale = 2.0)
        {
            return ExportSizeCombo.SelectedIndex switch
            {
                1 => RenderBoardBitmapCustom(1920, 1080),
                2 => RenderBoardBitmapCustom(3840, 2160),
                3 => RenderBoardBitmapCustom(1080, 1080),
                4 => RenderBoardBitmapCustom(1080, 1920),
                _ => RenderBoardBitmapCustom(null, null, autoScale)
            };
        }

        private static void SavePng(RenderTargetBitmap rtb, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }

        // Eksport Social Pack (1-klik: Kwadrat + Story + Full HD + lista TXT)
        private void ExportSocialPack_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog { Title = "Wybierz folder docelowy dla Social Pack" };
            if (dlg.ShowDialog() != true) return;

            var rtbSq = RenderBoardBitmapCustom(1080, 1080);
            var rtbSt = RenderBoardBitmapCustom(1080, 1920);
            var rtbHd = RenderBoardBitmapCustom(1920, 1080);
            if (rtbSq != null) SavePng(rtbSq, IOPath.Combine(dlg.FolderName, "okladzina_kwadrat_1080x1080.png"));
            if (rtbSt != null) SavePng(rtbSt, IOPath.Combine(dlg.FolderName, "okladzina_story_1080x1920.png"));
            if (rtbHd != null) SavePng(rtbHd, IOPath.Combine(dlg.FolderName, "okladzina_fullhd_1920x1080.png"));
            File.WriteAllText(IOPath.Combine(dlg.FolderName, "okladzina_lista.txt"), BuildTextListString(), Encoding.UTF8);

            StatusText.Text = T("st_social");
        }

        private void CopyClipboard_Click(object sender, RoutedEventArgs e)
        {
            var rtb = RenderBoardBitmap();
            if (rtb == null) return;
            Clipboard.SetImage(rtb);
            StatusText.Text = $"{T("st_copied_img")} ({rtb.PixelWidth}×{rtb.PixelHeight} px).";
        }

        private void ExportImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "PNG (bezstratny)|*.png|JPG (lekki)|*.jpg|WebP (nowoczesny)|*.webp|PDF (300 DPI do druku)|*.pdf",
                FileName = "okladzina_plansza.png"
            };
            if (dlg.ShowDialog() != true) return;

            string ext = IOPath.GetExtension(dlg.FileName).ToLowerInvariant();
            var rtb = RenderBoardBitmap(ext == ".pdf" ? 3.0 : 2.0);
            if (rtb == null) return;

            if (ext == ".webp")
            {
                var pngEnc = new PngBitmapEncoder();
                pngEnc.Frames.Add(BitmapFrame.Create(rtb));
                using var ms = new MemoryStream();
                pngEnc.Save(ms);
                ms.Position = 0;
                using var img = SixLabors.ImageSharp.Image.Load(ms);
                SixLabors.ImageSharp.ImageExtensions.SaveAsWebp(img, dlg.FileName, new SixLabors.ImageSharp.Formats.Webp.WebpEncoder { Quality = 90 });
            }
            else if (ext == ".pdf")
            {
                SaveBitmapAsPdf300Dpi(rtb, dlg.FileName);
            }
            else
            {
                BitmapEncoder encoder = ext == ".jpg" ? new JpegBitmapEncoder { QualityLevel = 95 } : new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(dlg.FileName);
                encoder.Save(fs);
            }

            StatusText.Text = $"{T("st_saved")} ({rtb.PixelWidth}×{rtb.PixelHeight} px): {IOPath.GetFileName(dlg.FileName)}";
        }

        private static void SaveBitmapAsPdf300Dpi(RenderTargetBitmap rtb, string path)
        {
            var jpgEnc = new JpegBitmapEncoder { QualityLevel = 95 };
            jpgEnc.Frames.Add(BitmapFrame.Create(rtb));
            using var jpgMs = new MemoryStream();
            jpgEnc.Save(jpgMs);
            byte[] jpgBytes = jpgMs.ToArray();

            double ptW = rtb.PixelWidth * 72.0 / 300.0;
            double ptH = rtb.PixelHeight * 72.0 / 300.0;
            string sW = ptW.ToString("0.##", CultureInfo.InvariantCulture);
            string sH = ptH.ToString("0.##", CultureInfo.InvariantCulture);

            using var ms = new MemoryStream();
            void WriteStr(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); }

            var offsets = new List<long>();
            WriteStr("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
            offsets.Add(ms.Position); WriteStr("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            offsets.Add(ms.Position); WriteStr("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
            offsets.Add(ms.Position); WriteStr($"3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {sW} {sH}] /Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>\nendobj\n");
            offsets.Add(ms.Position);
            WriteStr($"4 0 obj\n<< /Type /XObject /Subtype /Image /Width {rtb.PixelWidth} /Height {rtb.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpgBytes.Length} >>\nstream\n");
            ms.Write(jpgBytes, 0, jpgBytes.Length);
            WriteStr("\nendstream\nendobj\n");

            string content = $"q\n{sW} 0 0 {sH} 0 0 cm\n/Im0 Do\nQ\n";
            offsets.Add(ms.Position); WriteStr($"5 0 obj\n<< /Length {content.Length} >>\nstream\n{content}endstream\nendobj\n");

            long xrefPos = ms.Position;
            WriteStr($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
            foreach (long off in offsets) WriteStr($"{off:D10} 00000 n \n");
            WriteStr($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
            File.WriteAllBytes(path, ms.ToArray());
        }

        private void Shuffle_Click(object sender, RoutedEventArgs e)
        {
            PushUndo();
            int count = GetRowStructure().Sum();
            var rng = new Random();
            for (int i = count - 1; i > 0; i--) { int j = rng.Next(i + 1); (_tiles[i], _tiles[j]) = (_tiles[j], _tiles[i]); }
            RenderBoard(); StatusText.Text = T("st_shuffled");
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Wyczyścić wszystkie kafelki?", "OKŁADZINA", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            PushUndo();
            for (int i = 0; i < _tiles.Count; i++) _tiles[i] = new TileItem();
            RenderBoard(); StatusText.Text = T("st_cleared");
        }

        private void ApplyThemeResources()
        {
            var res = Application.Current.Resources;
            if (_isDarkTheme)
            {
                res["AppBg"] = new SolidColorBrush(Color.FromRgb(20, 20, 24));
                res["PanelBg"] = new SolidColorBrush(Color.FromRgb(28, 28, 34));
                res["CardBg"] = new SolidColorBrush(Color.FromRgb(37, 37, 46));
                res["BorderCol"] = new SolidColorBrush(Color.FromRgb(50, 50, 62));
                res["TextMain"] = new SolidColorBrush(Color.FromRgb(242, 242, 247));
                res["TextMuted"] = new SolidColorBrush(Color.FromRgb(154, 154, 168));
            }
            else
            {
                res["AppBg"] = new SolidColorBrush(Color.FromRgb(242, 244, 248));
                res["PanelBg"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                res["CardBg"] = new SolidColorBrush(Color.FromRgb(236, 239, 245));
                res["BorderCol"] = new SolidColorBrush(Color.FromRgb(206, 212, 224));
                res["TextMain"] = new SolidColorBrush(Color.FromRgb(24, 26, 32));
                res["TextMuted"] = new SolidColorBrush(Color.FromRgb(100, 108, 122));
            }
        }

        private void ToggleTheme_Click(object sender, RoutedEventArgs e)
        {
            _isDarkTheme = !_isDarkTheme;
            ApplyThemeResources();
            LangCombo_Changed(sender, null!);
        }
    }
}
