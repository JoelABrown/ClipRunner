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
        public enum ViewerMode
        {
            Normal,
            Fullscreen
        }

        public enum Showing
        {
            Video,
            Preview
        }

        public bool ShowPreviewIfAvailable { get; set; }

        private readonly LibVLC _libVLC;
        //private LibVLCSharp.Shared.MediaPlayer _mediaPlayer;
        ////private readonly DispatcherTimer _heartbeat;
        ////// TODO: Is the _playFinished variable needed? Should this be some kind of raise event to the MainWindow instead?
        ////// ALTERNATIVELY: Should _playFinished morph into some kind of sentinel for a public status property that the main window can monitor?
        //private bool _playFinished = false;
        ////private ViewerMode _viewerMode = ViewerMode.Normal;
        private PlaylistItem _videoFile;

        // Info for managing screen display mode...
        private bool _reallyCloseThisTime = false;


        ////private bool _ImCuingHere = false;

        public Viewer()
        {
            InitializeComponent();

            ////_heartbeat = new DispatcherTimer
            ////{
            ////    Interval = TimeSpan.FromMilliseconds(300)
            ////};
            ////_heartbeat.Tick += Heartbeat_Tick;

            // Prep the VLC player components...
            Core.Initialize();

            _libVLC = new LibVLC();
            ////_mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);

            // The main window may override this based on settings changes...
            ShowPreviewIfAvailable = true;

            ////videoView.MediaPlayer = _mediaPlayer;

            ////CountdownMessage.Content = TimeRemaining;

        }

        public void SetViewerMode(ViewerMode mode)
        {
            switch (mode)
            {
                case ViewerMode.Normal:
                    this.ResizeMode = ResizeMode.CanResize;
                    this.WindowStyle = WindowStyle.SingleBorderWindow;
                    this.WindowState = WindowState.Normal;
                    this.Topmost = false;

                    break;
                case ViewerMode.Fullscreen:
                    this.ResizeMode = ResizeMode.NoResize;
                    this.WindowStyle = WindowStyle.None;
                    this.WindowState = WindowState.Maximized;
                    this.Topmost = true;

                    break;
                default:
                    break;
            }

            ////_viewerMode = mode;
        }

        public void ShutDownViewer()
        {
            _reallyCloseThisTime = true;
            this.Close();
        }

        ////public void SetVideoFilespec(string fullVideoFilespec)
        ////{
        ////    //////NOTE: If paused then still .IsPlaying so can't clear out video.
        ////    ////if (!_mediaPlayer.IsPlaying)
        ////    ////{
        ////    _videoFile = fullVideoFilespec;

        ////    if (_videoFile.Length > 0)
        ////    {
        ////        // Clear anything that might have been buffered...
        ////        _mediaPlayer.Media = null;
        ////        ////_mediaPlayer.EndReached += MediaPlayer_EndReached;
        ////        ////_mediaPlayer.Playing += MediaPlayer_Playing;

        ////        // Load the new file...
        ////        _mediaPlayer.Media = new Media(_libVLC, _videoFile);

        ////    }
        ////    else
        ////    {
        ////        _mediaPlayer.Media = null;
        ////    }
        ////    ////}
        ////}

        /// <summary>
        /// Load and immediately play the provided video file.
        /// </summary>
        /// <param name="video">The playlist item that describes the video</param>
        public void PlayVideoFile(PlaylistItem video)
        {
            _videoFile = video;

            if (_videoFile.FullFilespec.Length > 0)
            {
                SetShowingMode(Showing.Video);

                // Clear anything that might have been buffered...
                ///_mediaPlayer.Media = null;
                videoView.MediaPlayer.Media = null;

                ////_mediaPlayer.EndReached += MediaPlayer_EndReached;
                ////_mediaPlayer.Playing += MediaPlayer_Playing;

                // Load the new file...
                ///_mediaPlayer.Media = new Media(_libVLC, _videoFile);
                videoView.MediaPlayer.Media = new Media(_libVLC, _videoFile.FullFilespec);

                // Run the video...
                ///_mediaPlayer.Play();
                videoView.MediaPlayer.Play();
            }
            else
            {
                ///_mediaPlayer.Media = null;
                videoView.MediaPlayer.Media = null;
            }
        }

        private void SetShowingMode(Showing showing)
        {
            if (showing == Showing.Preview && ShowPreviewIfAvailable && _videoFile.PreviewFile.Length > 0)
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

        public void CueVideoFile(PlaylistItem video=null)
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
        /// Press the play button.
        /// </summary>
        ////public void StartVideoPlayback()
        ////{
        ////    // Always go back to the beginning of the video.
        ////    _mediaPlayer.Position = 0.0f;
        ////    _mediaPlayer.Play();

        ////    ////System.Diagnostics.Debug.WriteLine("StartVideoPlayback: "
        ////    ////    + " IsPlaying=" + _mediaPlayer.IsPlaying.ToString()
        ////    ////    + " Time=" + _mediaPlayer.Time.ToString());

        ////}


        public void StopVideoPlayback()
        {
            //// THIS NEEDS TO BE STOP (I THINK)

            ///_mediaPlayer.Stop();
            videoView.MediaPlayer.Stop();
            ////_mediaPlayer.Pause();

            ////System.Diagnostics.Debug.WriteLine("StopVideoPlayback: "
            //// + " IsPlaying=" + _mediaPlayer.IsPlaying.ToString()
            //// + " Time=" + _mediaPlayer.Time.ToString());


        }

        public bool IsVideoPlaying
        {
            get
            {
                ///return _mediaPlayer.IsPlaying;
                return videoView.MediaPlayer.IsPlaying;
            }
        }

        ////public bool PlayFinished
        ////{
        ////    get { return _playFinished; }
        ////}

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_reallyCloseThisTime)
            {
                ///if (_mediaPlayer.Media != null)
                if (videoView.MediaPlayer.Media != null)
                {
                    ///_mediaPlayer.Media.Dispose();
                    videoView.MediaPlayer.Media.Dispose();
                }
                ///_mediaPlayer.Dispose();
                videoView.MediaPlayer.Dispose();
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
            //_mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);

            //_mediaPlayer.EndReached += MediaPlayer_EndReached;
            //_mediaPlayer.Playing += MediaPlayer_Playing;

            videoView.MediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);    //// _mediaPlayer;

        }

        ////private void Heartbeat_Tick(object sender, EventArgs e)
        ////{
        ////    // TODO: Consider getting rid of this timer altogether and just using the main window timer to pull time remaining.
        ////}

        public int SecondsRemaining
        {
            get
            {
                int theAnswer = 0;

                ////if (_playFinished)
                ////{
                ////    _heartbeat.Stop();
                ////}
                ////else
                ////{
                ///if (_mediaPlayer.IsPlaying)
                if (videoView.MediaPlayer.IsPlaying)
                {
                    ///var videoLength = _mediaPlayer.Length;
                    ///var secondsRemaining = (videoLength * (1.0 - _mediaPlayer.Position)) / 1000.0;
                    var videoLength = videoView.MediaPlayer.Length;
                    var secondsRemaining = (videoLength * (1.0 - videoView.MediaPlayer.Position)) / 1000.0; TimeSpan remaining = TimeSpan.FromSeconds((double)secondsRemaining);

                    theAnswer = (int)(Math.Round(remaining.TotalSeconds, 0));
                }
                ////}
                return theAnswer;
            }
        }

        ////public void TempShowImage(string imageFilespec)
        ////{
        ////    if (imageFilespec.Length == 0)
        ////    {
        ////        this.videoView.Visibility = Visibility.Visible;
        ////        this.previewOverlay.Visibility = Visibility.Hidden;
        ////        this.previewOverlay.Source = null;
        ////    }
        ////    else
        ////    {
        ////        this.videoView.Visibility = Visibility.Hidden;
        ////        this.previewOverlay.Visibility = Visibility.Visible;
        ////        this.previewOverlay.Source = new BitmapImage(new Uri(imageFilespec));
        ////    }
        ////}

        ////public int VideoLengthInSeconds
        ////{
        ////    get
        ////    {
        ////        int theAnswer = 0;
        ////        var videoLength = _mediaPlayer.Length;

        ////        if (videoLength >= 0)
        ////        {
        ////            theAnswer = (int)(Math.Round(videoLength / 1000.0, 0));
        ////        }

        ////        return theAnswer;
        ////    }
        ////}

        ////public string StatusMessage
        ////{
        ////    get
        ////    {
        ////        string theAnswer;

        ////        if (_playFinished)
        ////        {
        ////            theAnswer = "Playback has completed.";
        ////        }
        ////        else
        ////        {
        ////            if (_mediaPlayer.IsPlaying)
        ////            {
        ////                var videoLength = _mediaPlayer.Length;
        ////                var secondsRemaining = (videoLength * (1.0 - _mediaPlayer.Position)) / 1000.0;
        ////                TimeSpan remaining = TimeSpan.FromSeconds((double)secondsRemaining);

        ////                theAnswer = "Playing video: " + remaining.ToString(@"m\:ss") + " remaining";
        ////            }
        ////            else
        ////            {
        ////                theAnswer = "Press play to start";
        ////            }
        ////        }
        ////        return theAnswer;
        ////    }
        ////}

        //private void MediaPlayer_Playing(Object sender, EventArgs e)
        //{
        //    ////_heartbeat.start();
        //    _playFinished = false;
        //    ///
        //    ////if (_ImCuingHere)
        //    ////{
        //    ////    // Do the cuing up steps.
        //    ////}
        //}

        //private void MediaPlayer_EndReached(object sender, EventArgs e)
        //{
        //    System.Diagnostics.Debug.WriteLine("...End reached.");

        //    // Sentinel to avoid getting caught in a UI thread trap.
        //    _playFinished = true;
        //}
    }
}
