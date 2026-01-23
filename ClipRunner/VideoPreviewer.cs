using System;
using System.IO;
using System.Threading.Tasks;
using LibVLCSharp.Shared;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Utility class for creating a file-based snapshot of a video based on the content at approximately 1 second into the video.
    /// </summary>
    class VideoPreviewer : IDisposable
    {
        public enum SnapshotOutcome
        {
            Undetermined,
            Successful,
            Failed
        }

        private readonly LibVLC _libVLC;
        private readonly LibVLCSharp.Shared.MediaPlayer _mediaPlayer;
        private bool disposedValue;

        /// <summary>
        /// Sentinel to avoid repeating work in the media player's playback started event handler.
        /// </summary>
        private bool _ImSnapshottingHere = false;

        /// <summary>
        /// The full path and file spec of the resulting video snapshot (.png format) SnapshotTaken and SnapshotSuccessful must be true for this to be set to a meaningful value.
        /// </summary>
        public string PreviewFilespec { get; private set; }
 
        /// <summary>
        /// Do we have a snapshot yet, or did it not work?
        /// </summary>
        public SnapshotOutcome SnapshotStatus { get; private set; }

        /// <summary>
        /// Length of the video in milliseconds
        /// </summary>
        public long VideoLengthInTicks { get; private set; }

        /// <summary>
        /// How far into the video to (actually) scan before taking the snapshot
        /// </summary>
        private long _targetTime = 0;

        /// <summary>
        /// How far into the video to scan before taking a snapshot (nominal starting point)
        /// </summary>
        private const long _defaultTargetTime = 3000;

        /// <summary>
        /// The number of ticks to add to the snapshotting time
        /// </summary>
        private long _snapShotIncrement = 0;

        public VideoPreviewer()
        {
            _libVLC = new LibVLC("--no-audio", "--no-spu", "--vout=dummy", "--aout=dummy", "--video-filter=scene");
            _mediaPlayer = new MediaPlayer(_libVLC);
            _mediaPlayer.TimeChanged += MediaPlayer_TimeChanged;
            _mediaPlayer.SnapshotTaken += MediaPlayer_SnapshotTaken;
            _mediaPlayer.Playing += MediaPlayer_Playing;
            SnapshotStatus = SnapshotOutcome.Undetermined;
            PreviewFilespec = string.Empty;
        }

        private async void MediaPlayer_Playing(object? sender, EventArgs e)
        {
            if (_ImSnapshottingHere)
            {
                _ImSnapshottingHere = false;

                await Task.Run(() => _mediaPlayer.Pause());
                VideoLengthInTicks = _mediaPlayer.Length;
                if (VideoLengthInTicks == 0)
                {
                    VideoLengthInTicks = 1000;  // Assume 1 second for the sake of not dividing by zero.
                }
                // Go in some number (usually 3) seconds but no more than half way.
                _targetTime = (long)Math.Min(_defaultTargetTime + _snapShotIncrement, (VideoLengthInTicks * 0.5));

                // Set the target time (and hope it sticks soon)
                await Task.Run(() => _mediaPlayer.Time = _targetTime);
                await Task.Run(() => _mediaPlayer.SetPause(false)); // Resume.
            }
        }

        /// <summary>
        /// Take a file based snapshot of a video at approximately 1 second into the media.
        /// </summary>
        /// <param name="videoFilespec">The full path and file spec of the video file</param>
        public void TakeSnapshot(string videoFilespec, int? increment = 0)
        {
            PreviewFilespec = string.Empty;
            SnapshotStatus = SnapshotOutcome.Undetermined;
            _ImSnapshottingHere = true;
            if (increment > 0)
            {
                _snapShotIncrement += (long)(increment * 1000);
            }
            else
            {
                _snapShotIncrement = 0;     // Reset if we're not upping the ante.
            }
            try
            {
                // If this isn't the first snapshot then we need to clear the decks...
                if (_mediaPlayer.IsPlaying)
                {
                    _mediaPlayer.Stop();
                }

                _mediaPlayer.Media = new Media(_libVLC, videoFilespec);
                _mediaPlayer.Media.AddOption(":input-fast-seek");
                _mediaPlayer.Media.AddOption(":avcodec-hw=none");

                // Media won't load until you play (so length will be undeterminable)
                // When the media starts playing, that's when the snapshot point can be set.
                _mediaPlayer.Play();        
            }
            catch (IOException)
            {
                // Unable to open a temp file for the snapshot.
                System.Diagnostics.Debug.WriteLine("Unable to open temporary file for snapshot.");
            }
        }

        /// <summary>
        /// Force the preview MediaPlayer to release any current media (and therefore memory)
        /// </summary>
        public void ThatWillDoPig()
        {
            if (_mediaPlayer.IsPlaying)
            {
                _mediaPlayer.Stop();
                _mediaPlayer.Media = null;
            }
        }

        private async void MediaPlayer_SnapshotTaken(object? sender, MediaPlayerSnapshotTakenEventArgs e)
        {
            _ImSnapshottingHere = false;
            if (e.Filename.Length > 0)
            {
                PreviewFilespec = e.Filename;
                await Task.Run(() => _mediaPlayer.Stop());
            }
        }

        private async void MediaPlayer_TimeChanged(object? sender, MediaPlayerTimeChangedEventArgs e)
        {
            if (e.Time >= _targetTime && SnapshotStatus == SnapshotOutcome.Undetermined)
            {
                string probablyUniqueFilespec = Path.Combine(Path.GetTempPath(), "ClipRunner-Pvw-" + Guid.NewGuid().ToString() + ".png");

                // Take the snapshot and save it to the temporary file location...
                if(_mediaPlayer.TakeSnapshot(0, probablyUniqueFilespec, 0, 0))
                {
                    SnapshotStatus = SnapshotOutcome.Successful;
                }
                else
                {
                    SnapshotStatus = SnapshotOutcome.Failed;
                }
            }
            else
            {
                // We haven't caught up to the target point. Try to set it now...
                await Task.Run(() => _mediaPlayer.Time = _targetTime);
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    _mediaPlayer.Media?.Dispose();
                    _mediaPlayer.Dispose();
                    _libVLC.Dispose();
                }
                disposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
