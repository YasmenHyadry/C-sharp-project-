using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Win32;
using Telhai.DotNet.PlayerProject.Data;

namespace Telhai.DotNet.PlayerProject
{
    public class EditSongViewModel : INotifyPropertyChanged
    {
        private readonly MetadataStore _store = new MetadataStore();
        private readonly SongMetadata _metadata;

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public string Title
        {
            get => _metadata.Title;
            set
            {
                if (_metadata.Title == value) return;
                _metadata.Title = value;
                OnPropertyChanged();
            }
        }

        public string Artist => _metadata.Artist;
        public string Album => _metadata.Album;

        public ObservableCollection<string> Images { get; }

        private string _selectedImage;
        public string SelectedImage
        {
            get => _selectedImage;
            set
            {
                if (_selectedImage == value) return;
                _selectedImage = value;
                OnPropertyChanged();
            }
        }

        public ICommand AddImageCommand { get; }
        public ICommand RemoveSelectedCommand { get; }
        public ICommand SaveCommand { get; }

        public EditSongViewModel(SongMetadata metadata)
        {
            _metadata = metadata;

            Images = new ObservableCollection<string>(_metadata.LocalImages ?? new());

            // ✅ lambdas عشان تتوافق مع RelayCommand اللي بياخد object parameter
            AddImageCommand = new RelayCommand(_ => AddImage());
            RemoveSelectedCommand = new RelayCommand(_ => RemoveSelected());
            SaveCommand = new RelayCommand(_ => Save());
        }

        private void AddImage()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Images|*.jpg;*.jpeg;*.png",
                Multiselect = true
            };

            if (dialog.ShowDialog() == true)
            {
                foreach (var f in dialog.FileNames)
                    Images.Add(f);
            }
        }

        private void RemoveSelected()
        {
            if (SelectedImage == null)
                return;

            Images.Remove(SelectedImage);
            SelectedImage = null;
        }

        private void Save()
        {
            _metadata.LocalImages = Images.ToList();
            _store.Save(_metadata);
        }
    }
}