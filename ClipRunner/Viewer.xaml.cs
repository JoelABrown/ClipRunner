using System;
using System.Windows;
using System.Windows.Media.Imaging;
using LibVLCSharp.Shared;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for Viewer.xaml
    /// </summary>
    public partial class Viewer : Window
    {
        /// <summary>
        /// The window mode of the viewer
        /// </summary>
        public enum ViewerMode
        {
            /// <summary>
            /// Restored to normal size (movable, sizable, has chrome)
            /// </summary>
            Normal,
            /// <summary>
            /// Maximized to full screen with chrome hidden
            /// </summary>
            Fullscreen,
            /// <summary>
            /// Hidden so it is out of the way when not needed
            /// </summary>
            Hidden
        }

        /// <summary>
        /// The viewing mode of the window
        /// </summary>
        public enum Showing
        {
            /// <summary>
            /// Showing a video using VLC
            /// </summary>
            Video,
            /// <summary>
            /// Showing a preview thumbnail picture file
            /// </summary>
            Preview
        }

        /// <summary>
        /// Set this property to tell the viewer whether preview thumbnails should be shown (if the _videoFile has one)
        /// </summary>
        public bool ShowPreviewIfAvailable { get; set; }

        /// <summary>
        /// The LVC library used to play video files.
        /// </summary>
        private readonly LibVLC _libVLC;

        /// <summary>
        /// The PlaylistItem to be played in the viewer window
        /// </summary>
        private PlaylistItem? _videoFile;

        /// <summary>
        /// Sentinel used to override the default behaviour of canceling attempts to close the viewer window
        /// </summary>
        private bool _reallyCloseThisTime = false;

        /// <summary>
        /// Whether the screen should be minimized when there is no video showing or visible all the time.
        /// </summary>
        private bool _hideWhenIdle = false;

        /// <summary>
        /// The ViewerMode whent he window is being shown (i.e. not when it's hidden while idle)
        /// </summary>
        private ViewerMode _nominalViewerMode = ViewerMode.Normal;

        public Viewer()
        {
            InitializeComponent();

            Core.Initialize();

            // Prep the VLC player components...
            _libVLC = new LibVLC();

            // The main window may override this based on settings changes...
            ShowPreviewIfAvailable = true;
        }

        /// <summary>
        /// Change the window to either restored down/movable mode or fullscreen mode
        /// </summary>
        /// <param name="mode">The mode to assume</param>
        public void SetViewerMode(ViewerMode mode)
        {
            switch (mode)
            {
                case ViewerMode.Normal:
                    this.ResizeMode = ResizeMode.CanResize;
                    this.WindowStyle = WindowStyle.SingleBorderWindow;
                    this.WindowState = WindowState.Normal;
                    this.Topmost = false;

                    _nominalViewerMode = mode;

                    break;
                case ViewerMode.Fullscreen:
                    this.ResizeMode = ResizeMode.NoResize;
                    this.WindowStyle = WindowStyle.None;
                    this.WindowState = WindowState.Maximized;
                    this.Topmost = true;

                    _nominalViewerMode = mode;

                    break;
                case ViewerMode.Hidden:
                    this.WindowState = WindowState.Minimized;
                    this.ResizeMode = ResizeMode.NoResize;
                    this.WindowStyle = WindowStyle.SingleBorderWindow;
                    this.Topmost = false;

                    // Don't set the nominal viewer mode.
                    // Hidden is always a special/conditional case.
                    break;
                default:
                    break;
            }
        }

        /// <summary>
        /// Call to explicitly close the viewer window (manual attempts are rejected by default)
        /// </summary>
        public void ShutDownViewer()
        {
            _reallyCloseThisTime = true;
            this.Close();
        }

        /// <summary>
        /// Load and immediately play the provided video file.
        /// </summary>
        /// <param name="video">The playlist item that describes the video</param>
        public void PlayVideoFile(PlaylistItem video)
        {
            _videoFile = video;

            if (_videoFile.FullFilespec.Length > 0)
            {
                if (_hideWhenIdle)
                {
                    SetViewerMode(_nominalViewerMode);
                }

                SetShowingMode(Showing.Video);

                if (videoView is not null && videoView.MediaPlayer is not null)
                {                // Clear anything that might have been buffered...
                    videoView.MediaPlayer.Media = null;

                    // Load the new file...
                    videoView.MediaPlayer.Media = new Media(_libVLC, _videoFile.FullFilespec);

                    // Run the video...
                    videoView.MediaPlayer.Play();
                }
            }
            else
            {
                if (videoView is not null && videoView.MediaPlayer is not null)
                { 
                    videoView.MediaPlayer.Media = null; 
                }
            }
        }

        /// <summary>
        /// Rig for preview or video according to the user preference and availability of a thumbnail file
        /// </summary>
        /// <param name="showing"></param>
        private void SetShowingMode(Showing showing)
        {
            if (showing == Showing.Preview && ShowPreviewIfAvailable && _videoFile?.PreviewFile.Length > 0)
            {
                // Rig for preview...
                this.videoView.Visibility = Visibility.Hidden;
                this.previewOverlay.Visibility = Visibility.Visible;
                this.previewOverlay.Source = new BitmapImage(new Uri(_videoFile.PreviewFile));
            }
            else
            {
                // Rig for video...
                this.videoView.Visibility = Visibility.Visible;
                this.previewOverlay.Visibility = Visibility.Hidden;
                this.previewOverlay.Source = null;
            }
        }

        /// <summary>
        /// Load a video file and/or thumbnail as appropriate to the settings and mode
        /// </summary>
        /// <param name="video">The PlaylistItem to load. Use null to clear the display.</param>
        public void CueVideoFile(PlaylistItem? video=null)
        {
            _videoFile = video;
            if (video != null)
            {
                SetShowingMode(Showing.Preview);
            }
            else
            {
                SetShowingMode(Showing.Video);  // Nothing to preview so show blank viewer
            }
        }

        /// <summary>
        /// Stop any current video playback
        /// </summary>
        public void StopVideoPlayback()
        {
            videoView.MediaPlayer?.Stop();

            if (_hideWhenIdle)
            {
                SetViewerMode(ViewerMode.Hidden);
            }
        }

        /// <summary>
        /// Does the video play have something that it's playing presently?
        /// </summary>
        public bool IsVideoPlaying
        {
            get
            {
                if (videoView.MediaPlayer is not null)
                {
                    return videoView.MediaPlayer.IsPlaying;
                }
                else
                {
                    return false;
                }
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_reallyCloseThisTime)
            {
                if (videoView.MediaPlayer is not null && videoView.MediaPlayer.Media is not null)
                {
                    videoView.MediaPlayer.Media.Dispose();
                }
                videoView.MediaPlayer?.Dispose();
                _libVLC.Dispose();
            }
            else
            {
                // Don't allow the window to close on its own.
                // The parent window (MainWindow) must close it.
                e.Cancel = true;
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Set up the media player UI components...
            videoView.MediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);    //// _mediaPlayer;

        }

        /// <summary>
        /// The number of seconds remaining the the currently playing video
        /// </summary>
        public int SecondsRemaining
        {
            get
            {
                int theAnswer = 0;
                if (videoView.MediaPlayer is not null
                    && videoView.MediaPlayer.IsPlaying)
                {
                    var videoLength = videoView.MediaPlayer.Length;
                    var secondsRemaining = (videoLength * (1.0 - videoView.MediaPlayer.Position)) / 1000.0; TimeSpan remaining = TimeSpan.FromSeconds((double)secondsRemaining);
                    theAnswer = (int)(Math.Round(remaining.TotalSeconds, 0));
                }
                return theAnswer;
            }
        }

        /// <summary>
        /// Whether the screen should be minimized when there is no video showing or visible all the time.
        /// </summary>
        public bool HideWhenIdle
    {
            get { return _hideWhenIdle; }
            set 
            { 
                _hideWhenIdle = value;

                if (_hideWhenIdle && !IsVideoPlaying)
                {
                    SetViewerMode(ViewerMode.Hidden);
                }
                else
                {
                    SetViewerMode(_nominalViewerMode);
                }
            }
        }

    }
}
