using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Telhai.DotNet.PlayerProject.Services;

namespace Telhai.DotNet.PlayerProject
{
    public partial class MusicPlayer : Window
    {
        private readonly MediaPlayer mediaPlayer = new MediaPlayer();
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private List<MusicTrack> library = new List<MusicTrack>();
        private bool isDragging = false;

        private const string FILE_NAME = "library.json";

        // iTunes
        private readonly ItunesService _itunesService = new ItunesService();
        private CancellationTokenSource? _cts;

        public MusicPlayer()
        {
            InitializeComponent();

            timer.Interval = TimeSpan.FromMilliseconds(500);
            timer.Tick += Timer_Tick;

            Loaded += MusicPlayer_Loaded;

            SetDefaultCover();
            ResetMetaText();
        }

        private void MusicPlayer_Loaded(object sender, RoutedEventArgs e)
        {
            LoadLibrary();
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (mediaPlayer.Source != null && mediaPlayer.NaturalDuration.HasTimeSpan && !isDragging)
            {
                sliderProgress.Maximum = mediaPlayer.NaturalDuration.TimeSpan.TotalSeconds;
                sliderProgress.Value = mediaPlayer.Position.TotalSeconds;
            }
        }

        // -------------------- BUTTONS --------------------

        private async void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack selected)
            {
                await PlayTrackAsync(selected);
                return;
            }

            if (mediaPlayer.Source != null)
            {
                mediaPlayer.Play();
                timer.Start();
                txtStatus.Text = "Playing";
            }
        }

        private void BtnPause_Click(object sender, RoutedEventArgs e)
        {
            mediaPlayer.Pause();
            txtStatus.Text = "Paused";
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            mediaPlayer.Stop();
            timer.Stop();
            sliderProgress.Value = 0;
            txtStatus.Text = "Stopped";
        }

        private void SliderVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            mediaPlayer.Volume = sliderVolume.Value;
        }

        private void Slider_DragStarted(object sender, MouseButtonEventArgs e)
        {
            isDragging = true;
        }

        private void Slider_DragCompleted(object sender, MouseButtonEventArgs e)
        {
            isDragging = false;
            mediaPlayer.Position = TimeSpan.FromSeconds(sliderProgress.Value);
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "MP3 Files|*.mp3"
            };

            if (ofd.ShowDialog() == true)
            {
                foreach (string file in ofd.FileNames)
                {
                    var track = new MusicTrack
                    {
                        Title = Path.GetFileNameWithoutExtension(file),
                        FilePath = file
                    };

                    if (!library.Any(x => x.FilePath == track.FilePath))
                        library.Add(track);
                }

                UpdateLibraryUI();
                SaveLibrary();
            }
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
            {
                library.Remove(track);
                UpdateLibraryUI();
                SaveLibrary();
            }
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            Settings settingsWin = new Settings();
            settingsWin.OnScanCompleted += SettingsWin_OnScanCompleted;
            settingsWin.ShowDialog();
        }

        private void SettingsWin_OnScanCompleted(List<MusicTrack> newTracksEventData)
        {
            foreach (var track in newTracksEventData)
            {
                if (!library.Any(x => x.FilePath == track.FilePath))
                    library.Add(track);
            }

            UpdateLibraryUI();
            SaveLibrary();
        }

        // -------------------- LIST EVENTS --------------------

        // לחיצה רגילה: מציגה שם + נתיב בלבד (ללא ניגון וללא API)
        private void LstLibrary_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
            {
                txtCurrentSong.Text = track.Title;

                txtMetaSong.Text = track.Title;
                txtMetaArtist.Text = "-";
                txtMetaAlbum.Text = "-";
                txtMetaPath.Text = track.FilePath;

                SetDefaultCover();
                txtStatus.Text = "Ready";
            }
        }

        // דאבל קליק: מנגן + מבצע API במקביל
        private async void LstLibrary_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
                await PlayTrackAsync(track);
        }

        // -------------------- CORE: PLAY + METADATA --------------------

        private async Task PlayTrackAsync(MusicTrack track)
        {
            // ניגון מיד
            mediaPlayer.Open(new Uri(track.FilePath));
            mediaPlayer.Play();
            timer.Start();

            txtCurrentSong.Text = track.Title;
            txtStatus.Text = "Playing";

            // מידע מקומי מיד
            txtMetaSong.Text = track.Title;
            txtMetaArtist.Text = "-";
            txtMetaAlbum.Text = "-";
            txtMetaPath.Text = track.FilePath;
            SetDefaultCover();

            // ביטול קריאה קודמת
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // קריאת API במקביל לניגון
            await LoadMetadataAsync(track, token);
        }

        private async Task LoadMetadataAsync(MusicTrack track, CancellationToken token)
        {
            try
            {
                txtStatus.Text = "Loading metadata...";

                // 1) חיפוש לפי כותרת נקייה
                string term = BuildSearchTermFromTitle(track.Title);

                // 2) בקשה ל-iTunes
                var result = await _itunesService.SearchAsync(term, token);

                if (token.IsCancellationRequested)
                    return;

                if (result != null)
                {
                    txtMetaSong.Text = string.IsNullOrWhiteSpace(result.TrackName) ? track.Title : result.TrackName;
                    txtMetaArtist.Text = string.IsNullOrWhiteSpace(result.ArtistName) ? "-" : result.ArtistName;
                    txtMetaAlbum.Text = string.IsNullOrWhiteSpace(result.AlbumName) ? "-" : result.AlbumName;

                    if (!string.IsNullOrWhiteSpace(result.ArtworkUrl))
                        SetCoverFromUrl(result.ArtworkUrl);
                    else
                        SetDefaultCover();
                }
                else
                {
                    // אין תוצאה
                    txtMetaSong.Text = track.Title;
                    txtMetaArtist.Text = "-";
                    txtMetaAlbum.Text = "-";
                    txtMetaPath.Text = track.FilePath;
                    SetDefaultCover();
                }

                txtStatus.Text = "Playing";
            }
            catch (OperationCanceledException)
            {
                // תקין – עברו שיר
            }
            catch
            {
                // בשגיאה: שם קובץ ללא סיומת + מסלול מלא
                txtMetaSong.Text = track.Title;
                txtMetaArtist.Text = "-";
                txtMetaAlbum.Text = "-";
                txtMetaPath.Text = track.FilePath;
                SetDefaultCover();

                txtStatus.Text = "Playing";
            }
        }

        private static string BuildSearchTermFromTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                return "";

            string s = title.Trim();

            // מקפים/פסיקים -> רווח
            s = s.Replace("-", " ")
                 .Replace(",", " ")
                 .Replace("_", " ");

            // הסרת סוגריים () ו-[]
            s = RemoveBetween(s, '(', ')');
            s = RemoveBetween(s, '[', ']');

            while (s.Contains("  "))
                s = s.Replace("  ", " ");

            return s.Trim();
        }

        private static string RemoveBetween(string s, char open, char close)
        {
            while (true)
            {
                int a = s.IndexOf(open);
                int b = s.IndexOf(close);
                if (a >= 0 && b > a)
                    s = s.Remove(a, (b - a) + 1);
                else
                    break;
            }
            return s;
        }

        // -------------------- IMAGES --------------------

        private void SetDefaultCover()
        {
            try
            {
                imgCover.Source = new BitmapImage(
                    new Uri("pack://application:,,,/Images/default_cover.png", UriKind.Absolute)
                );
            }
            catch
            {
                imgCover.Source = null;
            }
        }

        private void SetCoverFromUrl(string url)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(url, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                imgCover.Source = bmp;
            }
            catch
            {
                SetDefaultCover();
            }
        }

        private void ResetMetaText()
        {
            txtMetaSong.Text = "-";
            txtMetaArtist.Text = "-";
            txtMetaAlbum.Text = "-";
            txtMetaPath.Text = "-";
        }

        // -------------------- LIBRARY JSON --------------------

        private void UpdateLibraryUI()
        {
            lstLibrary.ItemsSource = null;
            lstLibrary.ItemsSource = library;
        }

        private void SaveLibrary()
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(library, options);
            File.WriteAllText(FILE_NAME, json);
        }

        private void LoadLibrary()
        {
            if (File.Exists(FILE_NAME))
            {
                string json = File.ReadAllText(FILE_NAME);
                library = JsonSerializer.Deserialize<List<MusicTrack>>(json) ?? new List<MusicTrack>();
                UpdateLibraryUI();
            }
        }
    }
}