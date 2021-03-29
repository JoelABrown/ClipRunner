using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mooseware.ClipRunner
{
    public class PlaylistItem ////: INotifyPropertyChanged
    {
        public enum WhenDoneAction
        {
            Take1Preview2,
            Take2Preview1,
            TakeMP1Preview1,
            TakeMP2Preview1,
            RunNextClip,
            NoAction
        }

        public int Sequence { get; set; }
        
        public string FullFilespec { get; set; }
        
        public WhenDoneAction WhenDone { get; set; }

        public int LengthInSeconds { get; set; }
        
        public string Name
        {
            get
            {
                // Extract the file name and extension from the full filespec...
                return Path.GetFileName(FullFilespec);
            }
        }

        public PlaylistItem()
        {
            // Apply the default.
            WhenDone = WhenDoneAction.Take1Preview2;
        }
    }
}
