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
using System.Windows.Threading;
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

        private readonly LibVLC _libVLC;
        private LibVLCSharp.Shared.MediaPlayer _mediaPlayer;
        ////private readonly DispatcherTimer _heartbeat;
        ////// TODO: Is the _playFinished variable needed? Should this be some kind of raise event to the MainWindow instead?
        ////// ALTERNATIVELY: Should _playFinished morph into some kind of sentinel for a public status property that the main window can monitor?
        private bool _playFinished = false;
        ////private ViewerMode _viewerMode = ViewerMode.Normal;
        private string _videoFile;

        // Info for managing screen display mode...
        private bool _reallyCloseThisTime = false;


        private bool _ImCuingHere = false;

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

        public void SetVideoFilespec(string fullVideoFilespec)
        {
            //////NOTE: If paused then still .IsPlaying so can't clear out video.
            ////if (!_mediaPlayer.IsPlaying)
            ////{
            _videoFile = fullVideoFilespec;

            if (_videoFile.Length > 0)
            {
                // Clear anything that might have been buffered...
                _mediaPlayer.Media = null;
                ////_mediaPlayer.EndReached += MediaPlayer_EndReached;
                ////_mediaPlayer.Playing += MediaPlayer_Playing;

                // Load the new file...
                _mediaPlayer.Media = new Media(_libVLC, _videoFile);

            }
            else
            {
                _mediaPlayer.Media = null;
            }
            ////}
        }

        /// <summary>
        /// Load and immediately play the provided video file.
        /// </summary>
        /// <param name="fullVideoFilespec">The full path and file name with extension of the video</param>
        public void PlayVideoFile(string fullVideoFilespec)
        {
            _videoFile = fullVideoFilespec;

            if (_videoFile.Length > 0)
            {
                // Clear anything that might have been buffered...
                _mediaPlayer.Media = null;
                ////_mediaPlayer.EndReached += MediaPlayer_EndReached;
                ////_mediaPlayer.Playing += MediaPlayer_Playing;

                // Load the new file...
                _mediaPlayer.Media = new Media(_libVLC, _videoFile);

                // Run the video...
                _mediaPlayer.Play();
            }
            else
            {
                _mediaPlayer.Media = null;
            }
        }

        public void CueVideoFile(string fullVideoFilespec)
        {
            _videoFile = fullVideoFilespec;

            if (_videoFile.Length > 0)
            {
                // Clear anything that might have been buffered...
                _mediaPlayer.Media = null;

                // Load the new file without playing it...
                _mediaPlayer.Media = new Media(_libVLC, _videoFile);

                _ImCuingHere = true;

                ////_mediaPlayer.Media.AddOption()
                //

                ////// Cue up the video...
                ////_mediaPlayer.Play();
                ////_mediaPlayer.Mute = true;
                ////// Position is 2 seconds into the video, but no more than half way in case the video is super short.
                ////////_mediaPlayer.Position = (float)Math.Min((2.0 / this.VideoLengthInSeconds), 0.5);

                ////_mediaPlayer.Pause();
                ////_mediaPlayer.Time = (long)10000;

                ////System.Diagnostics.Debug.WriteLine("CueVideo: "
                ////    + fullVideoFilespec
                ////    + " IsPlaying=" + _mediaPlayer.IsPlaying.ToString()
                ////    + " Time=" + _mediaPlayer.Time.ToString());

                ////_mediaPlayer.Mute = false;
                ///
                _ImCuingHere = false;
            }
            else
            {
                _mediaPlayer.Media = null;
            }
        }

        /// <summary>
        /// Press the play button.
        /// </summary>
        public void StartVideoPlayback()
        {
            // Always go back to the beginning of the video.
            _mediaPlayer.Position = 0.0f;
            _mediaPlayer.Play();

            ////System.Diagnostics.Debug.WriteLine("StartVideoPlayback: "
            ////    + " IsPlaying=" + _mediaPlayer.IsPlaying.ToString()
            ////    + " Time=" + _mediaPlayer.Time.ToString());

        }


        public void StopVideoPlayback()
        {
            //// THIS NEEDS TO BE STOP (I THINK)

            _mediaPlayer.Stop();
            ////_mediaPlayer.Pause();

            ////System.Diagnostics.Debug.WriteLine("StopVideoPlayback: "
            //// + " IsPlaying=" + _mediaPlayer.IsPlaying.ToString()
            //// + " Time=" + _mediaPlayer.Time.ToString());


        }

        public bool IsVideoPlaying
        {
            get
            {
                return _mediaPlayer.IsPlaying;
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
                _mediaPlayer.Dispose();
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
            _mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(_libVLC);

            _mediaPlayer.EndReached += MediaPlayer_EndReached;
            _mediaPlayer.Playing += MediaPlayer_Playing;

            videoView.MediaPlayer = _mediaPlayer;

        }

        private void Heartbeat_Tick(object sender, EventArgs e)
        {
            // TODO: Consider getting rid of this timer altogether and just using the main window timer to pull time remaining.
        }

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
                if (_mediaPlayer.IsPlaying)
                {
                    var videoLength = _mediaPlayer.Length;
                    var secondsRemaining = (videoLength * (1.0 - _mediaPlayer.Position)) / 1000.0;
                    TimeSpan remaining = TimeSpan.FromSeconds((double)secondsRemaining);

                    theAnswer = (int)(Math.Round(remaining.TotalSeconds, 0));
                }
                ////}
                return theAnswer;
            }
        }

        public int VideoLengthInSeconds
        {
            get
            {
                int theAnswer = 0;
                var videoLength = _mediaPlayer.Length;

                if (videoLength >= 0)
                {
                    theAnswer = (int)(Math.Round(videoLength / 1000.0, 0));
                }

                return theAnswer;
            }
        }

        public string StatusMessage
        {
            get
            {
                string theAnswer;

                if (_playFinished)
                {
                    theAnswer = "Playback has completed.";
                }
                else
                {
                    if (_mediaPlayer.IsPlaying)
                    {
                        var videoLength = _mediaPlayer.Length;
                        var secondsRemaining = (videoLength * (1.0 - _mediaPlayer.Position)) / 1000.0;
                        TimeSpan remaining = TimeSpan.FromSeconds((double)secondsRemaining);

                        theAnswer = "Playing video: " + remaining.ToString(@"m\:ss") + " remaining";
                    }
                    else
                    {
                        theAnswer = "Press play to start";
                    }
                }
                return theAnswer;
            }
        }

        private void MediaPlayer_Playing(Object sender, EventArgs e)
        {
            ////_heartbeat.start();
            _playFinished = false;
            ///
            if (_ImCuingHere)
            {
                // Do the cuing up steps.
            }
        }

        private void MediaPlayer_EndReached(object sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("...End reached.");

            // Sentinel to avoid getting caught in a UI thread trap.
            _playFinished = true;
        }
    }
}
