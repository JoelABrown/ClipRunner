using Microsoft.WindowsAPICodePack.Shell;
using Microsoft.WindowsAPICodePack.Shell.PropertySystem;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mooseware.ClipRunner
{
    public class Playlist ////: INotifyPropertyChanged
    {
        public string Name { get; set; }
        public List<PlaylistItem> Tracks { get; private set; }

        public event EventHandler<PlaylistCurrentItemChangedEventArgs> CurrentItemChangedEvent;
        
        protected virtual void OnCurrentItemChanged()
        {
            EventHandler<PlaylistCurrentItemChangedEventArgs> eventRaiser = CurrentItemChangedEvent;
            if (eventRaiser != null)
            {
                PlaylistCurrentItemChangedEventArgs e = new(_currentTrackSequence);
                eventRaiser(this, e);
            }
        }

        // Track sequence is 1 based, but the underlying Tracks array is 0-based, of course.
        private int _currentTrackSequence;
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
            Tracks = new List<PlaylistItem>();
        }

        ////public event PropertyChangedEventHandler PropertyChanged;

        ////private void OnPropertyChanged(string property)
        ////{
        ////    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        ////}

        ////private void ThrowOnPropertyChanges()
        ////{
        ////    // Something has changed the current item, refresh bound selected item data fields
        ////    OnPropertyChanged("Sequence");
        ////    OnPropertyChanged("FullFilespec");
        ////    OnPropertyChanged("WhenDone");
        ////    OnPropertyChanged("Name");
        ////}

        /// <summary>
        /// The currently selected track (null if there are no tracks in the playlist)
        /// </summary>
        public PlaylistItem CurrentTrack 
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
        public PlaylistItem SubsequentTrack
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
            PlaylistItem newItem = new();
            newItem.FullFilespec = fullFilespec;
            newItem.Sequence = Tracks.Count + 1;
            // What is the length of the video?
            using (var shell = ShellObject.FromParsingName(fullFilespec))
            {
                IShellProperty prop = shell.Properties.System.Media.Duration;
                var t = (ulong)prop.ValueAsObject;
                newItem.LengthInSeconds = (int)Math.Round(TimeSpan.FromTicks((long)t).TotalSeconds, 0);
            }

            Tracks.Add(newItem);
            // Select the new track right away...
            CurrentTrackSequence = Tracks.Count;

            ////ThrowOnPropertyChanges();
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

                ////ThrowOnPropertyChanges();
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

                ////ThrowOnPropertyChanges();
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

                ////ThrowOnPropertyChanges();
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

            ////ThrowOnPropertyChanges();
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

            ////ThrowOnPropertyChanges();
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

                ////ThrowOnPropertyChanges();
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

                //// ThrowOnPropertyChanges();
            }
        }

        private void ResortTrackList()
        {
            Tracks.Sort((x, y) => x.Sequence.CompareTo(y.Sequence));
        }

    }
}
