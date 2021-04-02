using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mooseware.ClipRunner
{
    [Serializable]
    public class PlaylistItem 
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

        public string WhenDoneCaption
        {
            get
            {
                string result = string.Empty;
                switch (WhenDone)
                {
                    case WhenDoneAction.Take1Preview2:
                        result = "Take 1 / Preview 2";
                        break;
                    case WhenDoneAction.Take2Preview1:
                        result = "Take 2 / Preview 1";
                        break;
                    case WhenDoneAction.TakeMP1Preview1:
                        result = "Take MP1 / Preview 1";
                        break;
                    case WhenDoneAction.TakeMP2Preview1:
                        result = "Take MP2 / Preview 1";
                        break;
                    case WhenDoneAction.RunNextClip:
                        result = "Run Next Clip";
                        break;
                    case WhenDoneAction.NoAction:
                        result = "No Action";
                        break;
                    default:
                        break;
                }
                return result;
            }
        }
        
        public string Name
        {
            get
            {
                // Extract the file name and extension from the full filespec...
                return Path.GetFileName(FullFilespec);
            }
        }

        ///[System.Xml.Serialization.XmlIgnore]
        public string PreviewFile { get; set; }

        public PlaylistItem()
        {
            // Apply the default.
            WhenDone = WhenDoneAction.Take1Preview2;
            PreviewFile = string.Empty;     // Until it is set explicitly.
        }
    }
}
