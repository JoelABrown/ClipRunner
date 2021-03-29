using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mooseware.ClipRunner
{
    public class PlaylistCurrentItemChangedEventArgs : EventArgs
    {
        public PlaylistCurrentItemChangedEventArgs(int currentTrackIndex)
        {
            CurrentTrackIndex = currentTrackIndex;
        }

        public int CurrentTrackIndex { get; set; }
    }
}
