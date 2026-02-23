using System;
using System.Windows;

namespace Telhai.DotNet.PlayerProject
{
    public partial class EditSongWindow : Window
    {
        public EditSongWindow()
        {
            try
            {
                InitializeComponent();
                Title = "Edit Song (Loaded OK)";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "EditSongWindow XAML Error");
                throw;
            }
        }
    }
} 