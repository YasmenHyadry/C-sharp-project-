using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Telhai.DotNet.PlayerProject.Data;

namespace Telhai.DotNet.PlayerProject
{
    public partial class MusicPlayer : Window
    {
        private readonly MetadataStore _metadataStore = new MetadataStore();

        private readonly MediaPlayer _player = new MediaPlayer();

        private DispatcherTimer _imageTimer;
        private int _imageIndex = 0;

        private CancellationTokenSource _apiCts;

        public MusicPlayer()
        {
            InitializeComponent();

            _player.MediaFailed += (s, e) => txtStatus.Text = "Media Failed";
            _player.MediaOpened += (s, e) => txtStatus.Text = "Playing";
            _player.Volume = sliderVolume.Value;
        }

        // ===============================
        // PLAY (Double click או כפתור)
        // ===============================
        private async void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem == null)
                return;

            string selectedSongPath = lstLibrary.SelectedItem.ToString();
            txtCurrentSong.Text = Path.GetFileNameWithoutExtension(selectedSongPath);

            // לנגן מיד (הדרישה: הנגינה במקביל ל-API)
            try
            {
                _player.Open(new Uri(selectedSongPath));
                _player.Play();
                txtStatus.Text = "Playing...";
            }
            catch
            {
                txtStatus.Text = "Cannot play this file";
                return;
            }

            // לעצור slideshow קודם (כדי לא להמשיך תמונות של שיר קודם)
            StopSlideshow();

            // לבטל קריאת API קודמת אם קיימת
            _apiCts?.Cancel();
            _apiCts?.Dispose();
            _apiCts = null;

            // 1) אם קיים JSON – מציג ממנו, בלי API
            if (_metadataStore.Exists(selectedSongPath))
            {
                var meta = _metadataStore.Load(selectedSongPath);

                DisplayMetadata(meta);
                StartSlideshow(meta);

                txtStatus.Text = "Loaded from JSON";
                return;
            }

            // 2) אין JSON – מציג בסיסי + קורא ל-API
            txtStatus.Text = "Fetching from API...";

            txtMetaSong.Text = Path.GetFileNameWithoutExtension(selectedSongPath);
            txtMetaArtist.Text = "-";
            txtMetaAlbum.Text = "-";
            txtMetaPath.Text = selectedSongPath;

            _apiCts = new CancellationTokenSource();
            var ct = _apiCts.Token;

            var service = new ItunesService();
            var query = Path.GetFileNameWithoutExtension(selectedSongPath);

            try
            {
                var result = await service.SearchAsync(query, ct);

                if (ct.IsCancellationRequested)
                    return;

                if (result != null)
                {
                    txtMetaSong.Text = result.Title;
                    txtMetaArtist.Text = result.Artist;
                    txtMetaAlbum.Text = result.Album;
                    txtMetaPath.Text = selectedSongPath;

                    if (!string.IsNullOrEmpty(result.ArtworkUrl))
                        imgCover.Source = new BitmapImage(new Uri(result.ArtworkUrl));

                    // 3) שמירה ל-JSON
                    var metadata = new SongMetadata
                    {
                        FilePath = selectedSongPath,
                        Title = result.Title,
                        Artist = result.Artist,
                        Album = result.Album,
                        ApiArtworkUrl = result.ArtworkUrl
                    };

                    _metadataStore.Save(metadata);

                    txtStatus.Text = "Loaded from API & Saved";
                }
                else
                {
                    txtStatus.Text = "No results from API";
                }
            }
            catch (OperationCanceledException)
            {
                txtStatus.Text = "Canceled (song changed)";
            }
            catch
            {
                txtStatus.Text = "API Error";
            }
        }

        // ===============================
        // ListBox: לחיצה רגילה – מציג (בלי לנגן)
        // ===============================
        private void LstLibrary_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstLibrary.SelectedItem == null)
                return;

            string selectedSongPath = lstLibrary.SelectedItem.ToString();
            txtCurrentSong.Text = Path.GetFileNameWithoutExtension(selectedSongPath);

            StopSlideshow();

            if (_metadataStore.Exists(selectedSongPath))
            {
                var meta = _metadataStore.Load(selectedSongPath);
                DisplayMetadata(meta);
                StartSlideshow(meta);
                txtStatus.Text = "Loaded from JSON";
                return;
            }

            txtMetaSong.Text = Path.GetFileNameWithoutExtension(selectedSongPath);
            txtMetaArtist.Text = "-";
            txtMetaAlbum.Text = "-";
            txtMetaPath.Text = selectedSongPath;

            txtStatus.Text = "No metadata yet";
        }

        // ===============================
        // ListBox: Double click – מנגן
        // ===============================
        private void LstLibrary_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            BtnPlay_Click(sender, e);
        }

        // ===============================
        // Edit button
        // ===============================
        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem == null)
            {
                MessageBox.Show("Select a song first.");
                return;
            }

            string selectedSongPath = lstLibrary.SelectedItem.ToString();

            if (!_metadataStore.Exists(selectedSongPath))
            {
                MessageBox.Show("No JSON metadata yet. Click PLAY once to fetch & save, then click Edit.");
                return;
            }

            var metadata = _metadataStore.Load(selectedSongPath);
            if (metadata == null)
            {
                MessageBox.Show("JSON exists but could not be loaded.");
                return;
            }

            var window = new EditSongWindow
            {
                Owner = this,
                DataContext = new EditSongViewModel(metadata)
            };

            window.ShowDialog();

            // אחרי סגירה – טען מחדש והצג
            var updated = _metadataStore.Load(selectedSongPath);
            DisplayMetadata(updated);
            StartSlideshow(updated);
        }

        // ===============================
        // Display + Slideshow
        // ===============================
        private void DisplayMetadata(SongMetadata meta)
        {
            if (meta == null)
                return;

            txtMetaSong.Text = meta.Title;
            txtMetaArtist.Text = meta.Artist;
            txtMetaAlbum.Text = meta.Album;
            txtMetaPath.Text = meta.FilePath;

            // אם אין תמונות משתמש – מציג תמונת API
            if (meta.LocalImages == null || meta.LocalImages.Count == 0)
            {
                if (!string.IsNullOrEmpty(meta.ApiArtworkUrl))
                    imgCover.Source = new BitmapImage(new Uri(meta.ApiArtworkUrl));
            }
        }

        private void StartSlideshow(SongMetadata meta)
        {
            if (meta?.LocalImages == null || meta.LocalImages.Count == 0)
                return;

            StopSlideshow();
            _imageIndex = 0;

            imgCover.Source = new BitmapImage(new Uri(meta.LocalImages[_imageIndex]));
            _imageIndex++;

            _imageTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };

            _imageTimer.Tick += (s, e) =>
            {
                if (meta.LocalImages.Count == 0)
                {
                    StopSlideshow();
                    return;
                }

                if (_imageIndex >= meta.LocalImages.Count)
                    _imageIndex = 0;

                imgCover.Source = new BitmapImage(new Uri(meta.LocalImages[_imageIndex]));
                _imageIndex++;
            };

            _imageTimer.Start();
        }

        private void StopSlideshow()
        {
            if (_imageTimer != null)
            {
                _imageTimer.Stop();
                _imageTimer = null;
            }
            _imageIndex = 0;
        }

        // ===============================
        // Controls: Pause/Stop/Volume
        // ===============================
        private void BtnPause_Click(object sender, RoutedEventArgs e)
        {
            _player.Pause();
            txtStatus.Text = "Paused";
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            _player.Stop();
            txtStatus.Text = "Stopped";
        }

        private void SliderVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            _player.Volume = sliderVolume.Value;
        }

        // ===============================
        // Library: Add/Remove
        // ===============================
        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "MP3 files (*.mp3)|*.mp3",
                Multiselect = true
            };

            if (dialog.ShowDialog() == true)
            {
                foreach (var file in dialog.FileNames)
                    lstLibrary.Items.Add(file);

                txtStatus.Text = "Songs added";
            }
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem == null)
                return;

            lstLibrary.Items.Remove(lstLibrary.SelectedItem);
            txtStatus.Text = "Removed";
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e) { }
    }
}