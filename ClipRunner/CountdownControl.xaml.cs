using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Mooseware.ClipRunner.AtemApi;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for CountdownControl.xaml
    /// </summary>
    public partial class CountdownControl : Window
    {
        private Switcher _atemSwitcher;

        /// <summary>
        /// The amount of time to wait between starting a video and cutting to the video on the ATEM
        /// </summary>
        private int _spoolUpDelayInMilliseconds;

        public CountdownControl()
        {
            InitializeComponent();
        }


        private void ConnectToAtem()
        {
            LoadSettings();

            // Apply ATEM settings and start the switcher connection.
            _atemSwitcher = new Switcher(
                LocalConfiguration.Settings.AtemIpAddress,
                LocalConfiguration.Settings.Input1Name,
                LocalConfiguration.Settings.Input2Name,
                LocalConfiguration.Settings.InputMP1Name,
                LocalConfiguration.Settings.InputMP2Name,
                LocalConfiguration.Settings.InputClipName);
            if (_atemSwitcher.IsReady)
            {
                ToggleCountdownButton.Content = "READY";
            }
 
        }

        /// <summary>
        /// Load the settings from local storage or apply defaults, if necessary.
        /// </summary>
        private void LoadSettings()
        {
            bool dirty = false;

            LocalConfiguration.Load();
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.AtemIpAddress))
            {
                LocalConfiguration.Settings.AtemIpAddress = Properties.Settings.Default.AtemIpAddress;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.Input1Name))
            {
                LocalConfiguration.Settings.Input1Name = Properties.Settings.Default.Input1Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.Input2Name))
            {
                LocalConfiguration.Settings.Input2Name = Properties.Settings.Default.Input2Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputMP1Name))
            {
                LocalConfiguration.Settings.InputMP1Name = Properties.Settings.Default.InputMP1Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputMP2Name))
            {
                LocalConfiguration.Settings.InputMP2Name = Properties.Settings.Default.InputMP2Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputClipName))
            {
                LocalConfiguration.Settings.InputClipName = Properties.Settings.Default.InputClipName;
                dirty = true;
            }
            if (LocalConfiguration.Settings.SpoolupDelay <= 0)
            {
                LocalConfiguration.Settings.SpoolupDelay = Properties.Settings.Default.SpoolupDelay;
                dirty = true;
            }
            _spoolUpDelayInMilliseconds = (int)(LocalConfiguration.Settings.SpoolupDelay * 1000);
            if (LocalConfiguration.Settings.CountdownWarning <= 0)
            {
                LocalConfiguration.Settings.CountdownWarning = Properties.Settings.Default.CountdownWarning;
                dirty = true;
            }
            if (LocalConfiguration.Settings.CueNextVideo != Properties.Settings.Default.CueNextVideo)
            {
                LocalConfiguration.Settings.CueNextVideo = Properties.Settings.Default.CueNextVideo;
                dirty = true;
            }
            if (LocalConfiguration.Settings.UsePreviewWindow != Properties.Settings.Default.UsePreviewWindow)
            {
                LocalConfiguration.Settings.UsePreviewWindow = Properties.Settings.Default.UsePreviewWindow;
                dirty = true;
            }
            if (LocalConfiguration.Settings.PreviewShowStatus != Properties.Settings.Default.PreviewShowStatus)
            {
                LocalConfiguration.Settings.PreviewShowStatus = Properties.Settings.Default.PreviewShowStatus;
                dirty = true;
            }
            if (LocalConfiguration.Settings.PreviewShowFile != Properties.Settings.Default.PreviewShowFile)
            {
                LocalConfiguration.Settings.PreviewShowFile = Properties.Settings.Default.PreviewShowFile;
                dirty = true;
            }
            if (LocalConfiguration.Settings.PreviewShowDetails != Properties.Settings.Default.PreviewShowDetails)
            {
                LocalConfiguration.Settings.PreviewShowDetails = Properties.Settings.Default.PreviewShowDetails;
                dirty = true;
            }
            if (dirty)
            {
                LocalConfiguration.Save();
            }
        }
        private void ToggleCountdownButton_Click(object sender, RoutedEventArgs e)
        {
            string thingOfInterest = _atemSwitcher.TempGetAuxOut();
            TempResultLabel.Content = thingOfInterest;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ConnectToAtem();
        }
    }
}
