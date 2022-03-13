using System;
using System.Collections.Generic;
using System.IO;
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

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for PreviewViewer.xaml
    /// </summary>
    public partial class PreviewViewer : Window
    {
        /// <summary>
        /// Whether the previewer window is shown or hidden (minimized)
        /// </summary>
        public enum PreviewerMode
        {
            /// <summary>
            /// Preview window is restored/maximized
            /// </summary>
            Visible,
            /// <summary>
            /// Preview window is minimized
            /// </summary>
            Hidden
        }

        /// <summary>
        /// The nature of the previewed clip
        /// </summary>
        public enum VideoStatus
        {
            /// <summary>
            /// Clip is the current clip, but is not playing yet
            /// </summary>
            Cued,
            /// <summary>
            /// Clip is the subsequent clip which will play after the current clip
            /// </summary>
            Next,
            /// <summary>
            /// There is no clip to preview
            /// </summary>
            Unavailable
        }

        private static readonly SolidColorBrush _cuedVideoForeground = new(Color.FromRgb(0x00, 0xDD, 0x00));
        private static readonly SolidColorBrush _nextVideoForeground = new (Color.FromRgb(0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush _unavailableForeground = new (Color.FromRgb(0x44, 0x44, 0x44));

        private VideoStatus _clipStatus = VideoStatus.Unavailable;
        public VideoStatus ClipStatus
        {
            get { return _clipStatus; }
            set
            {
                _clipStatus = value;

                // Adjust the window display based on clip status changes
                switch (_clipStatus)
                {
                    case VideoStatus.Cued:
                        VideoClipStateMessage.Text = "CUED";
                        VideoClipStateMessage.Foreground = _cuedVideoForeground;

                        ClipFilespec.Foreground = _nextVideoForeground;
                        ClipDetails.Foreground = _nextVideoForeground;
                        break;
                    case VideoStatus.Next:
                        VideoClipStateMessage.Text = "NEXT";
                        VideoClipStateMessage.Foreground = _nextVideoForeground;

                        ClipFilespec.Foreground = _nextVideoForeground;
                        ClipDetails.Foreground = _nextVideoForeground;
                        break;
                    case VideoStatus.Unavailable:
                        VideoClipStateMessage.Text = "(none)";
                        VideoClipStateMessage.Foreground = _unavailableForeground;

                        ClipFilespec.Foreground = _unavailableForeground;
                        ClipDetails.Foreground = _unavailableForeground;
                        break;
                    default:
                        break;
                }

                RecheckOverlayVisibility();
            }
        }

        /// <summary>
        /// A note for message purposes how long the playlist is.  Set this from the main window every time the PlaylistItem is set.
        /// </summary>
        public int PlaylistLength { get; set; }

        /// <summary>
        /// The PlaylistItem to be played in the viewer window
        /// </summary>
        private PlaylistItem _videoFile;

        /// <summary>
        /// Sentinel used to override the default behaviour of canceling attempts to close the viewer window
        /// </summary>
        private bool _reallyCloseThisTime = false;

        public PreviewViewer()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Load a video file thumbnail with overlays as appropriate to the settings
        /// </summary>
        /// <param name="video">The PlaylistItem to load. Use null to clear the display.</param>
        public void PreviewVideoFile(PlaylistItem video = null)
        {
            _videoFile = video;
            if (_videoFile != null && _videoFile.PreviewFile.Length > 0)
            {
                // TODO: Test to see whether the preview file is available and set the message accordingly...
                if (File.Exists(_videoFile.PreviewFile))
                {
                    // Show the preview file...
                    previewImage.Source = new BitmapImage(new Uri(_videoFile.PreviewFile));
                    ThumbnailWarningMessage.Visibility = Visibility.Collapsed;
                }
                else
                {
                    ThumbnailWarningMessage.Visibility = Visibility.Visible;
                }
                // Set the overlay information...
                ClipFilespec.Text = _videoFile.Name;
                ClipDetails.Text = "Duration: " 
                                    + TimeFromSeconds(_videoFile.LengthInSeconds) 
                                    + " [" + _videoFile.Sequence.ToString() + " of " + PlaylistLength.ToString() + "]"
                                    + " when done: " + _videoFile.WhenDoneCaption;
            }
            else
            {
                // Nothing to show...
                previewImage.Source = null;
                ClipStatus = VideoStatus.Unavailable;
                ClipFilespec.Text = "There is no clip to preview.";
                if (PlaylistLength > 0)
                {
                    ClipDetails.Text = "We've reached the end of the playlist.";
                }
                else
                {
                    ClipDetails.Text = "There are no clips in the playlist.";
                }
            }

        }

        public void RecheckOverlayVisibility()
        {
            if (LocalConfiguration.Settings != null)
            {
                if (LocalConfiguration.Settings.PreviewShowStatus && VideoClipStateMessage.Visibility == Visibility.Hidden)
                {
                    VideoClipStateMessage.Visibility = Visibility.Visible;
                }
                else if (!LocalConfiguration.Settings.PreviewShowStatus && VideoClipStateMessage.Visibility == Visibility.Visible)
                {
                    VideoClipStateMessage.Visibility = Visibility.Hidden;
                }

                if (LocalConfiguration.Settings.PreviewShowFile && ClipFilespec.Visibility == Visibility.Hidden)
                {
                    ClipFilespec.Visibility = Visibility.Visible;
                }
                else if (!LocalConfiguration.Settings.PreviewShowFile && ClipFilespec.Visibility == Visibility.Visible)
                {
                    ClipFilespec.Visibility = Visibility.Hidden;
                }

                if (LocalConfiguration.Settings.PreviewShowDetails && ClipDetails.Visibility == Visibility.Hidden)
                {
                    ClipDetails.Visibility = Visibility.Visible;
                }
                else if (!LocalConfiguration.Settings.PreviewShowDetails && ClipDetails.Visibility == Visibility.Visible)
                {
                    ClipDetails.Visibility = Visibility.Hidden;
                }
            }
        }

        public string CurrentVideoFilespec
        {
            get
            {
                if (_videoFile == null)
                {
                    return string.Empty;
                }
                else
                {
                    return _videoFile.FullFilespec;
                }
            }
        }

        public PreviewerMode Mode
        {
            get
            {
                if (this.WindowState == WindowState.Minimized)
                {
                    return PreviewerMode.Hidden;
                }
                else
                {
                    return PreviewerMode.Visible;
                }
            }
            set
            {
                if (value == PreviewerMode.Visible)
                {
                    this.WindowState = WindowState.Normal;
                }
                else
                {
                    this.WindowState = WindowState.Minimized;
                }
            }
        }

        /// <summary>
        /// Call to explicitly close the preview viewer window (manual attempts are rejected by default)
        /// </summary>
        public void ShutDownPreviewer()
        {
            _reallyCloseThisTime = true;
            this.Close();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_reallyCloseThisTime)
            {
                // Don't allow the window to close on its own.
                // The parent window (MainWindow) must close it.
                e.Cancel = true;
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Set an empty preview window for now.
            ////ClipStatus = VideoStatus.Unavailable;
            PreviewVideoFile(null);
        }


        private static string TimeFromSeconds(int seconds)
        {
            TimeSpan ts = TimeSpan.FromSeconds((double)seconds);
            return ts.ToString(@"m\:ss");
        }
    }
}
