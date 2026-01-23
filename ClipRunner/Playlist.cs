using Microsoft.WindowsAPICodePack.Shell;
using Microsoft.WindowsAPICodePack.Shell.PropertySystem;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// A list of video clips to be played in a particular sequence with handling settings for each clip
    /// </summary>
    public class Playlist : IDisposable
    {
        /// <summary>
        /// The descriptive name of the playlist for operator clarity
        /// </summary>
        public string Name { get; set; } = "New playlist";
        /// <summary>
        /// The list of PlaylistItems (video clips with their playback handling)
        /// </summary>
        public List<PlaylistItem> Tracks { get; private set; }
        /// <summary>
        /// Last known full file path, filename and extension for this playlist
        /// </summary>
        public string LastSavedFilespec { get; set; } = string.Empty;
        /// <summary>
        /// Event fired when the current playlist item is modified
        /// </summary>
        public event EventHandler<PlaylistCurrentItemChangedEventArgs>? CurrentItemChangedEvent;

        /// <summary>
        /// Reference to the video preview window used to show thumbnails
        /// </summary>
        private readonly VideoPreviewer _previewer;

        /// <summary>
        /// List of problems encountered while loading the playlist
        /// </summary>
        private readonly List<PlaylistProblem> _playlistLoadProblems = [];

        /// <summary>
        /// Handler for the CurrentItemChangedEvent
        /// </summary>
        protected virtual void OnCurrentItemChanged()
        {
            EventHandler<PlaylistCurrentItemChangedEventArgs>? raiseEvent = CurrentItemChangedEvent;
            if (raiseEvent != null)
            {
                PlaylistCurrentItemChangedEventArgs e = new(_currentTrackSequence);
                raiseEvent(this, e);
            }
        }

        /// <summary>
        /// Index of the current track (1-based, but the underlying Tracks array is 0-based, of course.
        /// </summary>
        private int _currentTrackSequence;

        /// <summary>
        /// Sentinel for properly handling IDisposible
        /// </summary>
        private bool disposedValue;

        /// <summary>
        /// Gets or sets the 1-based index of the current track, ignored if the index used is outside of the legal range.
        /// </summary>
        private int CurrentTrackSequence
        {
            get { return _currentTrackSequence; }
            set
            {
                if (value > 0 || value <= Tracks.Count)
                {
                    _currentTrackSequence = value;
                }
                else 
                {
                    _currentTrackSequence = 0;
                }
                OnCurrentItemChanged();
            }
        }

        public Playlist()
        {
            // Establish a list of playlist items which sort by their sequence number.
            Tracks = [];
            // Establish a previewer to use when adding items to the list.
            _previewer = new();
            // Clear any previous load problems.
            _playlistLoadProblems.Clear();

            ////CurrentItemChangedEvent += OnCurrentItemChanged;
        }

        /// <summary>
        /// The currently selected track (null if there are no tracks in the playlist)
        /// </summary>
        public PlaylistItem? CurrentTrack 
        { 
            get
            {
                if (CurrentTrackSequence > 0 && CurrentTrackSequence <= Tracks.Count)
                {
                    return Tracks[CurrentTrackSequence - 1];
                }
                else
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// The next track, after the currently selected one (null if no tracks or the last track is selected)
        /// </summary>
        public PlaylistItem? SubsequentTrack
        {
            get
            {
                if (CurrentTrackSequence > 0 && CurrentTrackSequence < Tracks.Count)
                {
                    return Tracks[CurrentTrackSequence];
                }
                else
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Appends and selects a new track as the current one
        /// </summary>
        public void AppendTrack(string fullFilespec)
        {
            PlaylistItem newItem = new()
            {
                FullFilespec = fullFilespec,
                Sequence = Tracks.Count + 1
            };
            // What is the length of the video?
            using (var shell = ShellObject.FromParsingName(fullFilespec))
            {
                IShellProperty prop = shell.Properties.System.Media.Duration;
                ulong t;
                if (prop.ValueAsObject is null)
                {
                    t = 0;
                }
                else
                {
                    t = (ulong)prop.ValueAsObject;
                }
                newItem.LengthInSeconds = (int)Math.Round(TimeSpan.FromTicks((long)t).TotalSeconds, 0);
            }

            // Get the preview of the track...
            EnsureTrackIsPreviewed(newItem);

            Tracks.Add(newItem);
            // Select the new track right away...
            CurrentTrackSequence = Tracks.Count;
        }

        /// <summary>
        /// Check an item to see if it has a preview file and if it doesn't create one and note its filespec
        /// </summary>
        /// <param name="item">The video file to be checked/previewed</param>
        private void EnsureTrackIsPreviewed(PlaylistItem item)
        {
            bool previewRequired = true;
            // See if we already think we have a file and that file is actually there...
            if (item.PreviewFile.Length > 0)
            {
                if (File.Exists(item.PreviewFile))
                {
                    previewRequired = false;
                }
            }
            // In the absense of a valid file take the snap now...
            if (previewRequired)
            {
                string previewFilespec = string.Empty;
                _previewer.TakeSnapshot(item.FullFilespec);
                int pauses = 0;
                // Wait for the snapshot to be taken...
                do
                {
                    if (_previewer.SnapshotStatus == VideoPreviewer.SnapshotOutcome.Failed)
                    {
                        // It didn't work. Give up.
                        break;
                    }
                    else
                    {
                        // Keep looking...
                        previewFilespec = _previewer.PreviewFilespec;
                        if (previewFilespec.Length == 0)
                        {
                            pauses++;
                            if (pauses > 300)
                            {
                                // The future is taking too long...
                                break;
                            }
                            // Wait a bit longer.
                            System.Threading.Thread.Sleep(10);
                        }
                        else
                        {
                            // We're done.
                            break;
                        }
                    }
                } while (previewFilespec.Length == 0);
                // Make a note of what we got (or didn't)...
                item.PreviewFile = previewFilespec;

                _previewer.ThatWillDoPig();
            }
        }

        /// <summary>
        /// Refresh the preview thumbnail for the current track (or if it clearly doesn't have one, then take one)
        /// </summary>
        /// <param name="increment">The number of seconds to increase the time delay for snapshotting</param>
        public void RefreshTrackPreview(int increment)
        {
            if (this.CurrentTrack != null)
            {
                string previewFilespec = string.Empty;
                _previewer.TakeSnapshot(this.CurrentTrack.FullFilespec, increment);
                int pauses = 0;
                // Wait for the snapshot to be taken...
                do
                {
                    if (_previewer.SnapshotStatus == VideoPreviewer.SnapshotOutcome.Failed)
                    {
                        // It didn't work. Give up.
                        break;
                    }
                    else
                    {
                        // Keep looking...
                        previewFilespec = _previewer.PreviewFilespec;
                        if (previewFilespec.Length == 0)
                        {
                            pauses++;
                            if (pauses > 300)
                            {
                                // The future is taking too long...
                                break;
                            }
                            // Wait a bit longer.
                            System.Threading.Thread.Sleep(10);
                        }
                        else
                        {
                            // We're done.
                            break;
                        }
                    }
                } while (previewFilespec.Length == 0);
                // Make a note of what we got (or didn't)...
                this.CurrentTrack.PreviewFile = previewFilespec;

                _previewer.ThatWillDoPig();
            }
        }

        /// <summary>
        /// Remove the current track from the playlist
        /// </summary>
        public void RemoveCurrentTrack()
        {
            if (CurrentTrackSequence > 0)
            {
                // Fix the sequence numbers after the item to be removed...
                for (int i = CurrentTrackSequence; i < Tracks.Count; i++)
                {
                    Tracks[i].Sequence--;
                }

                // Remove the current item.
                Tracks.RemoveAt(CurrentTrackSequence - 1);

                // Adjust the current track, if necessary.
                if (CurrentTrackSequence > Tracks.Count)
                {
                    CurrentTrackSequence = Tracks.Count;
                }
            }
        }

        /// <summary>
        /// True if the playlist has no items in it.
        /// </summary>
        public bool IsNotEmpty
        {
            get { return Tracks.Count > 0; }
        }

        /// <summary>
        /// Is there somewhere for the current track to go that is earlier in the playlist?
        /// </summary>
        public bool CurrentTrackCanMoveUp
        {
            get
            {
                return Tracks.Count > 0 && CurrentTrackSequence > 1;
            }
        }

        /// <summary>
        /// Swap the current track with the one that precedes it in the list.
        /// </summary>
        public void MoveCurrentTrackUp()
        {
            if (CurrentTrackCanMoveUp)
            {
                Tracks[CurrentTrackSequence - 2].Sequence++;
                Tracks[CurrentTrackSequence - 1].Sequence--;
                ResortTrackList();
                // Move the current track pointer to keep up...
                CurrentTrackSequence--;
            }
        }

        /// <summary>
        /// Is there somewhere for the current track to go that is later in the playlist?
        /// </summary>
        public bool CurrentTrackCanMoveDown
        {
            get
            {
                return Tracks.Count > 0 && CurrentTrackSequence < Tracks.Count;
            }
        }

        /// <summary>
        /// Swap the current track with the one that follows it in the list.
        /// </summary>
        public void MoveCurrentTrackDown()
        {
            if (CurrentTrackCanMoveDown)
            {
                Tracks[CurrentTrackSequence - 1].Sequence++;
                Tracks[CurrentTrackSequence].Sequence--;
                ResortTrackList();
                // Move the current track pointer to keep up...
                CurrentTrackSequence++;
            }
        }

        /// <summary>
        /// Set the current track index to be the first track in the playlist
        /// </summary>
        public void FromTheTop()
        {
            if (Tracks.Count > 0)
            {
                CurrentTrackSequence = 1;
            }
            else
            {
                CurrentTrackSequence = 0;
            }
        }

        /// <summary>
        /// Directly set the current track by sequence number
        /// </summary>
        /// <param name="sequence">The (1-based) number of the track to make the current track</param>
        public void SetCurrentTrack(int sequence)
        {
            if (Tracks.Count > 0 && Tracks.Count >= sequence)
            {
                CurrentTrackSequence = sequence;
            }
        }

        /// <summary>
        /// Set the current track index to be the next track in the playlist
        /// </summary>
        /// <param name="WrapAround">If true, wrap around from the last track to the first track.</param>
        public void NextTrack(bool WrapAround = false)
        {
            if (Tracks.Count > 0)
            {
                if (CurrentTrackSequence == Tracks.Count)
                {
                    if (WrapAround)
                    {
                        CurrentTrackSequence = 1;
                    }
                }
                else
                {
                    CurrentTrackSequence++;
                }
            }
        }

        /// <summary>
        /// Set the current track index to be the previous track in the playlist
        /// </summary>
        /// <param name="WrapAround">If true, wrap around from the first track to the last track.</param>
        public void PreviousTrack(bool WrapAround = false)
        {
            if (Tracks.Count >0)
            {
                if (CurrentTrackSequence == 1)
                {
                    if (WrapAround)
                    {
                        CurrentTrackSequence = Tracks.Count;
                    }
                }
                else
                {
                    CurrentTrackSequence--;
                }
            }
        }

        private void ResortTrackList()
        {
            Tracks.Sort((x, y) => x.Sequence.CompareTo(y.Sequence));
        }

        /// <summary>
        /// Account for the fact that a playlist may have been created in one place and moved to another. 
        /// NOTE: This only works if (a) the tracks are in the same relative position to the playlist and 
        /// (b) the tracks are in the same folder as the playlist or a subfolder of the playlist.
        /// </summary>
        /// <param name="currentPlaylistFilespec"></param>
        /// <returns>True when everything is OK and false when one or more tracks cannot be found.</returns>
        public bool RebaseTracksOnOpenFromPersistedPlaylist(string currentPlaylistFilespec)
        {
            bool everythingLooksOK = true;  // Until proven otherwise.

            string savedPath = Path.GetDirectoryName(LastSavedFilespec) ?? string.Empty;
            string currentPath = Path.GetDirectoryName(currentPlaylistFilespec) ?? string.Empty;
            // Presumed the saved path is the current path
            // (Not re-basing, but still confirming existence of clips)
            savedPath ??= currentPath;

            _playlistLoadProblems.Clear();

            // Replace the saved path portion of the track full filespecs with the current path
            int sequence = 0;
            foreach (var track in Tracks)
            {
                sequence++;
                track.FullFilespec = currentPath + track.FullFilespec[(savedPath.Length)..];
                if (File.Exists(track.FullFilespec))
                {
                    // Also make sure there is a preview for the track...
                    EnsureTrackIsPreviewed(track);
                }
                else
                {
                    // Make a note of what went wrong in loading playlist items
                    _playlistLoadProblems.Add(new PlaylistProblem(sequence, track.FullFilespec, "not found"));
                    everythingLooksOK = false;
                }
            }

            return everythingLooksOK;
        }

        /// <summary>
        /// Collected list of problems with loading the playlist
        /// </summary>
        public string PlaylistLoadProblems
        {
            get
            {
                string result = string.Empty;

                foreach (var item in _playlistLoadProblems)
                {
                    result += Environment.NewLine + "- #" + item.TrackSequence.ToString() + " " + item.Filename + ": " + item.Problem;
                }
                return result;
            }
        }

        /// <summary>
        /// Returns true if the playlist has any load problems
        /// </summary>
        public bool HasLoadProblems
        {
            get { return _playlistLoadProblems.Count > 0; }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    _previewer.Dispose();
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
